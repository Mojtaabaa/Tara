import crypto from 'node:crypto'
import fs from 'node:fs'
import http from 'node:http'
import type { AddressInfo } from 'node:net'
import path from 'node:path'
import { expect, test, type BrowserContext, type Page } from '@playwright/test'

const apiBase = process.env.TARA_E2E_API || 'http://127.0.0.1:5116'
const artifacts = process.env.E2E_ARTIFACTS || path.resolve(process.cwd(), '../../artifacts/TARA-Link-E2E')
const defaultEnv = '11111111-1111-1111-1111-111111111101'
const host = 'l4.example.test'
const destinationPort = process.env.E2E_DEST_PORT || '5099'
const destinationBase = `http://dest.example.test:${destinationPort}/landing`

interface ReceivedWebhook { path: string; headers: http.IncomingHttpHeaders; body: string }

const consoleErrors: string[] = []
const pageErrors: string[] = []
const failedRequests: string[] = []
const serverErrors: string[] = []
const received: ReceivedWebhook[] = []

let adminToken = ''
let domainId = ''
let seededLinkId = ''
let receiverServer: http.Server
let receiverPort = 0
let consumerSecret = ''
let webhookSecret = ''
let campaignId = ''
let seedSlug = 'l4-seed'

function attachDiagnostics(page: Page) {
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()) })
  page.on('pageerror', err => pageErrors.push(err.message))
  page.on('requestfailed', req => {
    const failure = req.failure()?.errorText || ''
    if (!failure.includes('ERR_ABORTED'))
      failedRequests.push(`${req.method()} ${req.url()} :: ${failure}`)
  })
  page.on('response', res => { if (res.status() >= 500) serverErrors.push(`${res.status()} ${res.request().method()} ${res.url()}`) })
}

async function apiLogin(username = 'admin@tara.local', password = 'Admin123!') {
  const res = await fetch(`${apiBase}/api/v1/auth/login`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ username, password }),
  })
  if (!res.ok) throw new Error(`login failed: ${res.status} ${await res.text()}`)
  return (await res.json()).accessToken as string
}

async function api(token: string, pathname: string, init: RequestInit = {}) {
  return fetch(`${apiBase}${pathname}`, {
    ...init,
    headers: {
      authorization: `Bearer ${token}`,
      ...(init.body ? { 'content-type': 'application/json' } : {}),
      ...(init.headers || {}),
    },
  })
}

async function ensureDomain(token: string) {
  const list = await (await api(token, `/api/v1/environments/${defaultEnv}/link-domains`)).json() as any[]
  const existing = list.find(d => d.host === host && d.verificationStatus === 'Verified')
  if (existing) return existing.id as string
  let domain = existing ?? list.find(d => d.host === host)
  if (!domain) {
    const create = await api(token, `/api/v1/environments/${defaultEnv}/link-domains`, {
      method: 'POST', body: JSON.stringify({ host, verificationMethod: 'DnsTxt' }),
    })
    const body = await create.text()
    expect(create.status, body).toBe(201)
    domain = JSON.parse(body)
  }
  const verify = await api(token, `/api/v1/environments/${defaultEnv}/link-domains/${domain.id}/verify`, {
    method: 'POST', body: JSON.stringify({ method: 'AdminApproval', evidence: 'L4 E2E approval' }),
  })
  expect(verify.ok, await verify.text()).toBe(true)
  return domain.id as string
}

async function createLink(token: string, title: string, slug: string) {
  const res = await api(token, `/api/v1/environments/${defaultEnv}/links`, {
    method: 'POST',
    body: JSON.stringify({ title, domainId, slug, destinationUrl: `${destinationBase}?slug=${slug}` }),
  })
  const body = await res.text()
  expect(res.status, body).toBe(201)
  return JSON.parse(body)
}

async function setUiPreferences(context: BrowserContext, language: 'fa' | 'en', theme: 'light' | 'dark') {
  await context.addCookies([
    { name: 'TARA-language', value: language, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-theme', value: theme, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-color-scheme', value: theme, domain: '127.0.0.1', path: '/' },
  ])
}

async function loginThroughUi(page: Page, username: string, password: string) {
  await page.goto('/login')
  await page.locator('input[placeholder="admin@tara.local"]').fill(username)
  await page.locator('input[type="password"]').fill(password)
  await page.locator('button[type="submit"]').click()
  await expect(page).not.toHaveURL(/\/login/, { timeout: 60_000 })
}

async function chooseSelectOption(page: Page, testId: string, text: string) {
  await page.locator(`[data-testid="${testId}"]`).first().click()
  await page.locator('.v-overlay .v-list-item')
    .filter({ has: page.getByText(text, { exact: true }) })
    .last()
    .click()
}

async function fillField(page: Page, testId: string, value: string) {
  await page.locator(`[data-testid="${testId}"] input`).fill(value)
}

function verifySignature(secret: string, item: ReceivedWebhook) {
  const ts = String(item.headers['x-tara-timestamp'] ?? '')
  const eventId = String(item.headers['x-tara-event-id'] ?? '')
  const signature = String(item.headers['x-tara-signature'] ?? '')
  const canonical = `${ts}.${eventId}.${item.body}`
  const expected = `sha256=${crypto.createHmac('sha256', secret).update(canonical).digest('hex')}`
  return signature === expected
}

async function waitForWebhook(predicate: (item: ReceivedWebhook) => boolean, timeoutMs = 30_000) {
  const deadline = Date.now() + timeoutMs
  while (Date.now() < deadline) {
    const match = received.find(predicate)
    if (match) return match
    await new Promise(resolve => setTimeout(resolve, 250))
  }
  throw new Error(`Expected webhook was not received. Received: ${JSON.stringify(received.map(r => r.headers['x-tara-event-type']))}`)
}

test.describe.configure({ mode: 'serial' })

test.beforeAll(async () => {
  fs.mkdirSync(path.join(artifacts, 'screenshots'), { recursive: true })
  receiverServer = http.createServer((req, res) => {
    let body = ''
    req.on('data', chunk => { body += chunk })
    req.on('end', () => {
      received.push({ path: req.url || '/', headers: req.headers, body })
      res.writeHead(200, { 'content-type': 'application/json' })
      res.end('{"ok":true}')
    })
  })
  await new Promise<void>(resolve => receiverServer.listen(0, '127.0.0.1', () => resolve()))
  receiverPort = (receiverServer.address() as AddressInfo).port

  adminToken = await apiLogin()
  domainId = await ensureDomain(adminToken)
  seededLinkId = (await createLink(adminToken, 'L4 Seed Link', seedSlug)).id
})

test('L4 admin flow: dashboard, policies, quotas, apps/ownership, consumers, webhooks, notifications, campaigns, UTM, conversions, reports, docs', async ({ browser }) => {
  const context = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  // Enterprise dashboard.
  await page.goto('/links/enterprise-dashboard')
  await expect(page.locator('[data-testid="l4-kpi-links"]')).toBeVisible()
  await expect(page.locator('[data-testid="l4-kpi-links"]')).not.toHaveText('')
  await expect(page.locator('[data-testid="l4-dashboard-quotas"]')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-01-dashboard-en-light.png'), fullPage: true })

  // Policies: create env policy with quota + blocked domain, then edit it.
  await page.goto('/links/enterprise-policies')
  await page.locator('[data-testid="l4-policy-create"]').click()
  await fillField(page, 'l4-policy-name', 'L4 Env Policy')
  await fillField(page, 'l4-policy-max-links', '500')
  await fillField(page, 'l4-policy-max-webhooks', '20')
  await fillField(page, 'l4-policy-max-dest', '3')
  await fillField(page, 'l4-policy-blocked', 'blocked.example.test')
  await page.locator('[data-testid="l4-policy-save"]').click()
  const policyRow = page.locator('[data-testid="l4-policy-row-L4 Env Policy"]')
  await expect(policyRow).toBeVisible()
  await policyRow.locator('[data-testid="l4-policy-edit"]').click()
  await fillField(page, 'l4-policy-max-links', '650')
  await page.locator('[data-testid="l4-policy-save"]').click()
  await expect(policyRow).toContainText('650')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-02-policies-en-light.png'), fullPage: true })

  // Quotas.
  await page.goto('/links/quotas')
  await expect(page.locator('[data-testid="l4-quotas-table"]')).toBeVisible()
  await expect(page.locator('[data-testid="l4-quotas-policies-table"]')).toContainText('L4 Env Policy')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-03-quotas-en-light.png'), fullPage: true })

  // Applications + link ownership.
  await page.goto('/links/applications')
  await expect(page.locator('[data-testid="l4-apps-table"]')).toBeVisible()
  await page.locator('[data-testid="l4-app-create"]').click()
  await fillField(page, 'l4-app-name', 'L4 App')
  await fillField(page, 'l4-app-external-key', 'l4-app-ext')
  await fillField(page, 'l4-app-owner', 'growth-team')
  await page.locator('[data-testid="l4-app-save"]').click()
  await expect(page.locator('[data-testid="l4-app-row-L4 App"]')).toBeVisible()
  const seedRow = page.locator('[data-testid="l4-app-links-table"] tr').filter({ hasText: 'L4 Seed Link' }).first()
  await seedRow.locator('[data-testid="l4-ownership-edit"]').click()
  await chooseSelectOption(page, 'l4-ownership-app', 'L4 App')
  await fillField(page, 'l4-ownership-owner', 'growth-team')
  await page.locator('[data-testid="l4-ownership-save"]').click()
  await expect(page.locator('.v-overlay--active')).toHaveCount(0)
  await chooseSelectOption(page, 'l4-app-filter', 'L4 App')
  await page.locator('[data-testid="l4-apps-filter-apply"]').click()
  await expect(page.locator('[data-testid="l4-app-links-table"]')).toContainText('L4 Seed Link')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-04-applications-en-light.png'), fullPage: true })

  // API consumers: create, secret once, rotate, immediate invalidation.
  await page.goto('/links/api-consumers')
  await page.locator('[data-testid="l4-consumer-create"]').click()
  await fillField(page, 'l4-consumer-name', 'L4 Consumer')
  await page.locator('[data-testid="l4-consumer-save"]').click()
  await expect(page.locator('[data-testid="l4-consumer-secret"]')).toBeVisible()
  const firstSecret = await page.locator('[data-testid="l4-consumer-secret"] input').inputValue()
  expect(firstSecret.startsWith('tara_l4_')).toBe(true)
  await page.keyboard.press('Escape')
  const consumerRow = page.locator('[data-testid="l4-consumer-row-L4 Consumer"]')
  await expect(consumerRow).toBeVisible()
  const oldKeyRes = await fetch(`${apiBase}/api/v1/environments/${defaultEnv}/links?page=1&pageSize=1`, { headers: { 'X-Tara-Api-Key': firstSecret } })
  expect(oldKeyRes.status).toBe(200)
  await consumerRow.locator('[data-testid="l4-consumer-rotate"]').click()
  await expect(page.locator('[data-testid="l4-consumer-secret"]')).toBeVisible()
  consumerSecret = await page.locator('[data-testid="l4-consumer-secret"] input').inputValue()
  expect(consumerSecret).not.toBe(firstSecret)
  await page.keyboard.press('Escape')
  const rotatedOld = await fetch(`${apiBase}/api/v1/environments/${defaultEnv}/links?page=1&pageSize=1`, { headers: { 'X-Tara-Api-Key': firstSecret } })
  expect(rotatedOld.status).toBe(401)
  const rotatedNew = await fetch(`${apiBase}/api/v1/environments/${defaultEnv}/links?page=1&pageSize=1`, { headers: { 'X-Tara-Api-Key': consumerSecret } })
  expect(rotatedNew.status).toBe(200)
  await consumerRow.locator('[data-testid="l4-consumer-usage"]').click()
  await expect(page.getByText('API consumer usage')).toBeVisible()
  await page.keyboard.press('Escape')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-05-consumers-en-light.png'), fullPage: true })

  // Webhooks: loopback receiver, private-host allowlist, signed test + real outbox event.
  await page.goto('/links/webhooks')
  await expect(page.locator('[data-testid="l4-webhooks-table"]')).toBeVisible()
  await page.locator('[data-testid="l4-webhook-create"]').click()
  await fillField(page, 'l4-webhook-name', 'L4 Receiver')
  await fillField(page, 'l4-webhook-url', `http://127.0.0.1:${receiverPort}/hook`)
  await page.locator('[data-testid="l4-webhook-private"] input').check({ force: true })
  await expect(page.locator('[data-testid="l4-webhook-allowed-hosts"] input')).toBeEnabled()
  await fillField(page, 'l4-webhook-allowed-hosts', '127.0.0.1')
  await page.locator('[data-testid="l4-webhook-save"]').click()
  await expect(page.locator('[data-testid="l4-webhook-secret"]')).toBeVisible()
  webhookSecret = await page.locator('[data-testid="l4-webhook-secret"] input').inputValue()
  expect(webhookSecret.length).toBeGreaterThan(20)
  await page.keyboard.press('Escape')
  const webhookRow = page.locator('[data-testid="l4-webhook-row-L4 Receiver"]')
  await expect(webhookRow).toBeVisible()
  await webhookRow.locator('[data-testid="l4-webhook-test"]').click()
  await expect(page.locator('[data-testid="l4-webhook-test-result"]')).toContainText('Test webhook delivered.')
  const testEvent = await waitForWebhook(item => item.headers['x-tara-event-type'] === 'tara.link.webhook.test', 15_000)
  expect(testEvent.headers['x-tara-delivery-id']).toBeTruthy()
  expect(testEvent.headers['x-tara-signature']).toMatch(/^sha256=/)
  expect(verifySignature(webhookSecret, testEvent)).toBe(true)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-06-webhooks-en-light.png'), fullPage: true })

  // Trigger real link-created event through outbox -> webhook delivery.
  const notifySlug = `l4-notify-${Date.now()}`
  const notifyLink = await createLink(adminToken, 'L4 Notify Link', notifySlug)
  const createdEvent = await waitForWebhook(item => item.headers['x-tara-event-type'] === 'tara.link.created', 30_000)
  expect(verifySignature(webhookSecret, createdEvent)).toBe(true)
  const createdBody = JSON.parse(createdEvent.body)
  expect(createdBody.eventType).toBe('tara.link.created')
  expect(createdBody.linkId).toBe(notifyLink.id)

  // Delivery history + payload detail.
  await page.goto('/links/webhook-deliveries')
  await expect(page.locator('[data-testid="l4-deliveries-table"]')).toBeVisible()
  await expect(page.locator('[data-testid="l4-delivery-row-Succeeded"]').first()).toBeVisible({ timeout: 15_000 })
  await expect(page.locator('[data-testid="l4-deliveries-table"]')).toContainText('tara.link.created')
  await page.locator('[data-testid="l4-delivery-detail"]').first().click()
  await expect(page.locator('[data-testid="l4-delivery-payload"]')).toBeVisible()
  await page.keyboard.press('Escape')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-07-deliveries-en-light.png'), fullPage: true })

  // Notification rule for tara.link.created, then trigger event and inspect Simulated history.
  await page.goto('/links/notification-rules')
  await page.locator('[data-testid="l4-notification-rule-create"]').click()
  await fillField(page, 'l4-notification-name', 'L4 Link Created Rule')
  await chooseSelectOption(page, 'l4-notification-event', 'tara.link.created')
  await fillField(page, 'l4-notification-recipients', 'ops-oncall')
  await page.locator('[data-testid="l4-notification-rule-save"]').click()
  await expect(page.locator('[data-testid="l4-notification-rule-row-L4 Link Created Rule"]')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-08-notification-rules-en-light.png'), fullPage: true })
  await createLink(adminToken, 'L4 Second Notify Link', `l4-notify2-${Date.now()}`)
  const deadline = Date.now() + 30_000
  let simulated: any[] = []
  while (Date.now() < deadline) {
    const listRes = await api(adminToken, `/api/v1/environments/${defaultEnv}/link-notifications?status=Simulated&page=1&pageSize=20`)
    if (listRes.ok) {
      simulated = await listRes.json() as any[]
      if (simulated.some(n => n.recipientRef === 'ops-oncall' && n.provider === 'rasa-testdouble')) break
    }
    await new Promise(resolve => setTimeout(resolve, 500))
  }
  expect(simulated.some(n => n.recipientRef === 'ops-oncall' && n.provider === 'rasa-testdouble'), 'notification test double history').toBe(true)
  expect(simulated.some(n => n.status === 'Sent'), 'test double must not claim Sent').toBe(false)
  await page.goto('/links/notification-history')
  await expect(page.locator('[data-testid="l4-notification-row-Simulated"]').first()).toBeVisible({ timeout: 15_000 })
  await expect(page.locator('[data-testid="l4-notifications-table"]')).toContainText('rasa-testdouble')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-09-notification-history-en-light.png'), fullPage: true })

  // Campaigns + attach link + UTM builder.
  await page.goto('/links/campaigns')
  await page.locator('[data-testid="l4-campaign-create"]').click()
  await fillField(page, 'l4-campaign-name', 'L4 Spring')
  await fillField(page, 'l4-campaign-utm-source', 'newsletter')
  await fillField(page, 'l4-campaign-utm-medium', 'email')
  await fillField(page, 'l4-campaign-utm-campaign', 'spring')
  await page.locator('[data-testid="l4-campaign-save"]').click()
  await expect(page.locator('[data-testid="l4-campaign-row-L4 Spring"]')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-10-campaigns-en-light.png'), fullPage: true })
  await page.locator('[data-testid="l4-campaign-row-L4 Spring"] [data-testid="l4-campaign-open"]').click()
  await expect(page.locator('[data-testid="l4-campaign-links-table"]')).toBeVisible()
  await page.locator('[data-testid="l4-campaign-attach-select"]').click()
  await page.locator('.v-overlay .v-list-item').filter({ hasText: 'L4 Seed Link' }).last().click()
  await page.locator('[data-testid="l4-campaign-attach"]').click()
  await expect(page.locator('[data-testid="l4-campaign-links-table"]')).toContainText('L4 Seed Link')
  await expect(page.locator('[data-testid="l4-campaign-conversions"]')).toContainText('Not Available')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-11-campaign-details-en-light.png'), fullPage: true })
  campaignId = page.url().split('/').pop() || ''
  expect(campaignId).toMatch(/^[0-9a-f-]{36}$/)

  await page.goto('/links/utm-builder')
  await fillField(page, 'l4-utm-base', 'https://dest.example.test/landing')
  await fillField(page, 'l4-utm-source', 'newsletter')
  await fillField(page, 'l4-utm-medium', 'email')
  await fillField(page, 'l4-utm-campaign', 'spring')
  await fillField(page, 'l4-utm-existing', 'x=1')
  await page.locator('[data-testid="l4-utm-generate"]').click()
  const utmResult = await page.locator('[data-testid="l4-utm-result"] input').inputValue()
  expect(utmResult).toContain('utm_source=newsletter')
  expect(utmResult).toContain('utm_medium=email')
  expect(utmResult).toContain('utm_campaign=spring')
  expect(utmResult).toContain('x=1')
  await expect(page.locator('[data-testid="l4-utm-conflicts"]')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-12-utm-builder-en-light.png'), fullPage: true })

  // Conversions: record via UI, verify idempotency/external ID dedupe and campaign rollup.
  await page.goto('/links/conversions')
  await expect(page.locator('[data-testid="l4-conversions-table"]')).toBeVisible()
  await fillField(page, 'l4-conversion-goal', 'Registration')
  await fillField(page, 'l4-conversion-visitor', 'visitor-e2e-1')
  await chooseSelectOption(page, 'l4-conversion-link', 'L4 Seed Link')
  await chooseSelectOption(page, 'l4-conversion-campaign', 'L4 Spring')
  await fillField(page, 'l4-conversion-external', 'ext-conv-e2e-1')
  await page.locator('[data-testid="l4-conversion-record"]').click()
  await expect(page.locator('[data-testid="l4-conversions-table"]')).toContainText('ext-conv-e2e-1')
  const duplicate = await api(adminToken, `/api/v1/environments/${defaultEnv}/link-conversions`, {
    method: 'POST',
    body: JSON.stringify({ goalType: 'Registration', visitorKey: 'visitor-e2e-1', linkId: seededLinkId, campaignId, externalConversionId: 'ext-conv-e2e-1', attributionModel: 'last_click' }),
  })
  expect(duplicate.status, await duplicate.clone().text()).toBe(200)
  const conversions = await (await api(adminToken, `/api/v1/environments/${defaultEnv}/link-conversions?page=1&pageSize=50`)).json() as any[]
  expect(conversions.filter(c => c.externalConversionId === 'ext-conv-e2e-1')).toHaveLength(1)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-13-conversions-en-light.png'), fullPage: true })
  await page.goto(`/links/campaigns/${campaignId}`)
  await expect(page.locator('[data-testid="l4-campaign-conversions"]')).toHaveText('1')
  // Without proxy redirect traffic in this test the rate stays honestly Not Available; with traffic it is a percentage.
  await expect(page.locator('[data-testid="l4-campaign-conversion-rate"]')).toHaveText(/^(Not Available|\d+(\.\d+)?%)$/)
  await expect(page.locator('[data-testid="l4-campaign-conversion-note"]')).toContainText('Conversions recorded')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-14-campaign-converted-en-light.png'), fullPage: true })

  // Scheduled report: create, run now, download CSV.
  await page.goto('/links/scheduled-reports')
  await page.locator('[data-testid="l4-report-create"]').click()
  await fillField(page, 'l4-report-name', 'L4 Daily Report')
  await chooseSelectOption(page, 'l4-report-channel', 'DownloadOnly')
  await fillField(page, 'l4-report-recipients', 'ops-oncall')
  await page.locator('[data-testid="l4-report-save"]').click()
  const reportRow = page.locator('[data-testid="l4-report-row-L4 Daily Report"]')
  await expect(reportRow).toBeVisible()
  await reportRow.locator('[data-testid="l4-report-run"]').click()
  await expect(reportRow).toContainText('Succeeded', { timeout: 20_000 })
  const [download] = await Promise.all([
    page.waitForEvent('download'),
    reportRow.locator('[data-testid="l4-report-download"]').first().click(),
  ])
  expect(download.suggestedFilename()).toMatch(/\.csv$/)
  await download.delete()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-15-reports-en-light.png'), fullPage: true })

  // Developer docs.
  await page.goto('/links/developer-docs')
  await expect(page.locator('[data-testid="l4-docs-events"]')).toBeVisible()
  await expect(page.locator('[data-testid="l4-docs-events"]')).toContainText('tara.link.created')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-16-developer-docs-en-light.png'), fullPage: true })

  // Dashboard now reflects data and automation can be run by admin.
  await page.goto('/links/enterprise-dashboard')
  await expect(page.locator('[data-testid="l4-kpi-conversions"]')).not.toHaveText('0')
  await page.locator('[data-testid="l4-automation-run"]').click()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-17-dashboard-populated-en-light.png'), fullPage: true })
  await context.close()
})

test('L4 permissions, tenant isolation, locale/RTL, theme and mobile checks', async ({ browser }) => {
  // Viewer: can view dashboards/conversions/reports/docs, cannot mutate or open admin-only areas.
  const viewerContext = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(viewerContext, 'en', 'light')
  const viewerPage = await viewerContext.newPage()
  attachDiagnostics(viewerPage)
  await loginThroughUi(viewerPage, 'viewer@tara.local', 'Viewer123!')
  await viewerPage.goto('/links/enterprise-dashboard')
  await expect(viewerPage.locator('[data-testid="l4-kpi-links"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="l4-automation-run"]')).toHaveCount(0)
  await viewerPage.goto('/links/enterprise-policies')
  await expect(viewerPage.locator('[data-testid="l4-policies-forbidden"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="l4-policy-create"]')).toHaveCount(0)
  await viewerPage.goto('/links/quotas')
  await expect(viewerPage.locator('[data-testid="l4-quotas-forbidden"]')).toBeVisible()
  await viewerPage.goto('/links/applications')
  await expect(viewerPage.locator('[data-testid="l4-apps-table"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="l4-app-create"]')).toHaveCount(0)
  await viewerPage.goto('/links/api-consumers')
  await expect(viewerPage.locator('[data-testid="l4-consumers-forbidden"]')).toBeVisible()
  await viewerPage.goto('/links/webhooks')
  await expect(viewerPage.locator('[data-testid="l4-webhooks-forbidden"]')).toBeVisible()
  await viewerPage.goto('/links/campaigns')
  await expect(viewerPage.locator('[data-testid="l4-campaigns-forbidden"]')).toBeVisible()
  await viewerPage.goto('/links/conversions')
  await expect(viewerPage.locator('[data-testid="l4-conversions-table"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="l4-conversion-record"]')).toHaveCount(0)
  await viewerPage.goto('/links/scheduled-reports')
  await expect(viewerPage.locator('[data-testid="l4-reports-readonly"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="l4-report-create"]')).toHaveCount(0)
  await viewerPage.goto('/links/developer-docs')
  await expect(viewerPage.locator('[data-testid="l4-docs-events"]')).toBeVisible()
  await viewerPage.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-18-viewer-docs-en-light.png'), fullPage: true })
  await viewerContext.close()

  // Tenant operator: tenant-scoped, never sees admin environment-wide L4 data and cannot manage policies.
  const tenantToken = await apiLogin('tenant@smoke-tenant.local', 'Tenant123!')
  const tenantPolicy = await api(tenantToken, `/api/v1/environments/${defaultEnv}/link-enterprise-policies`)
  expect(tenantPolicy.status).toBe(403)
  const tenantHooks = await api(tenantToken, `/api/v1/environments/${defaultEnv}/link-webhooks`)
  if (tenantHooks.ok) {
    const list = await tenantHooks.json() as any[]
    expect(list.some(h => h.name === 'L4 Receiver')).toBe(false)
  }
  else {
    expect([403, 404]).toContain(tenantHooks.status)
  }
  const tenantContext = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(tenantContext, 'en', 'light')
  const tenantPage = await tenantContext.newPage()
  attachDiagnostics(tenantPage)
  await loginThroughUi(tenantPage, 'tenant@smoke-tenant.local', 'Tenant123!')
  await tenantPage.goto('/links/webhooks')
  await expect(tenantPage.locator('[data-testid="l4-webhooks-table"], [data-testid="l4-webhooks-error"], [data-testid="l4-webhooks-forbidden"]').first()).toBeVisible()
  await expect(tenantPage.locator('[data-testid="l4-webhook-row-L4 Receiver"]')).toHaveCount(0)
  await tenantPage.goto('/links/enterprise-policies')
  await expect(tenantPage.locator('[data-testid="l4-policies-forbidden"]')).toBeVisible()
  await tenantContext.close()

  // Admin: FA/EN x light/dark and mobile responsive.
  const context = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  for (const [language, theme] of [['fa', 'light'], ['fa', 'dark'], ['en', 'light'], ['en', 'dark']] as const) {
    await setUiPreferences(context, language, theme)
    await page.goto('/links/enterprise-dashboard')
    await expect(page.locator('[data-testid="l4-kpi-links"]')).toBeVisible()
    const dir = await page.evaluate(() => document.documentElement.getAttribute('dir'))
    expect(dir, `dir ${language}`).toBe(language === 'fa' ? 'rtl' : 'ltr')
    const dark = await page.evaluate(() => !!document.querySelector('.v-application.v-theme--dark') || document.documentElement.classList.contains('v-theme--dark'))
    expect(dark, `theme ${theme}`).toBe(theme === 'dark')
    await page.screenshot({ path: path.join(artifacts, 'screenshots', `l4-dashboard-${language}-${theme}.png`), fullPage: true })
  }

  await setUiPreferences(context, 'fa', 'light')
  await page.goto('/links/campaigns')
  await expect(page.locator('[data-testid="l4-campaigns-table"]')).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.getAttribute('dir'))).toBe('rtl')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-campaigns-fa-light.png'), fullPage: true })

  await setUiPreferences(context, 'en', 'light')
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/links/enterprise-dashboard')
  await expect(page.locator('[data-testid="l4-kpi-links"]')).toBeVisible()
  const overflow = await page.evaluate(() => {
    const main = document.querySelector('main') as HTMLElement | null
    const card = document.querySelector('.v-card') as HTMLElement | null
    return {
      main: main ? main.scrollWidth - main.clientWidth : 0,
      card: card ? card.scrollWidth - card.clientWidth : 0,
    }
  })
  expect(overflow.main, `mobile main overflow ${JSON.stringify(overflow)}`).toBeLessThan(20)
  expect(overflow.card, `mobile card overflow ${JSON.stringify(overflow)}`).toBeLessThan(20)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l4-dashboard-mobile-en-light.png'), fullPage: true })
  await page.setViewportSize({ width: 1280, height: 800 })
  await context.close()
})

test.afterAll(async () => {
  if (receiverServer) await new Promise<void>(resolve => receiverServer.close(() => resolve()))
  expect(pageErrors, `page errors:\n${pageErrors.join('\n')}`).toEqual([])
  expect(serverErrors, `server errors:\n${serverErrors.join('\n')}`).toEqual([])
  const unexpectedConsole = consoleErrors.filter(e =>
    !e.includes('favicon')
    && !e.includes('Download the Vue Devtools')
    && !e.includes('status of 403')
    && !e.includes('status of 404')
    && !e.includes('status of 410')
    && !e.includes('status of 400'),
  )
  expect(unexpectedConsole, `console errors:\n${unexpectedConsole.join('\n')}`).toEqual([])
  expect(failedRequests, `failed requests:\n${failedRequests.join('\n')}`).toEqual([])
})
