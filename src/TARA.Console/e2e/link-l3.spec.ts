import fs from 'node:fs'
import path from 'node:path'
import { expect, test, type BrowserContext, type Page } from '@playwright/test'

const apiBase = process.env.TARA_E2E_API || 'http://127.0.0.1:5116'
const artifacts = process.env.E2E_ARTIFACTS || path.resolve(process.cwd(), '../../artifacts/TARA-Link-E2E')
const defaultEnv = '11111111-1111-1111-1111-111111111101'
const host = 'l3.example.test'
const destinationPort = process.env.E2E_DEST_PORT || '5099'
const destinationBase = `http://dest.example.test:${destinationPort}/landing`

const consoleErrors: string[] = []
const pageErrors: string[] = []
const failedRequests: string[] = []
const serverErrors: string[] = []

let adminToken = ''
let domainId = ''
let linkId = ''
const slug = 'l3-smart'
const linkTitle = 'L3 Smart Link'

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
    method: 'POST', body: JSON.stringify({ method: 'AdminApproval', evidence: 'L3 E2E approval' }),
  })
  expect(verify.ok, await verify.text()).toBe(true)
  return domain.id as string
}

async function publishSnapshot(token: string) {
  const res = await api(token, `/api/v1/environments/${defaultEnv}/publish/snapshot`, { method: 'POST' })
  const body = await res.text()
  expect(res.status, body).toBe(200)
  await waitForProxyReady()
  return JSON.parse(body)
}

async function waitForProxyReady() {
  const deadline = Date.now() + 20_000
  while (Date.now() < deadline) {
    try {
      const res = await fetch('http://127.0.0.1:80/health/ready')
      if (res.status === 200) return
    }
    catch { /* retry */ }
    await new Promise(r => setTimeout(r, 250))
  }
  throw new Error('Proxy did not become ready')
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
  const target = testId.startsWith('.') ? page.locator(testId) : page.locator(`[data-testid="${testId}"]`)
  await target.first().click()
  await page.locator('.v-overlay .v-list-item')
    .filter({ has: page.getByText(text, { exact: true }) })
    .last()
    .click()
}

async function selectLink(page: Page, testId: string) {
  await page.locator(`[data-testid="${testId}"]`).click()
  await page.locator('.v-overlay .v-list-item').filter({ hasText: linkTitle }).last().click()
  await page.waitForTimeout(500)
}

test.describe.configure({ mode: 'serial' })

test.beforeAll(async () => {
  fs.mkdirSync(path.join(artifacts, 'screenshots'), { recursive: true })
  adminToken = await apiLogin()
  domainId = await ensureDomain(adminToken)
  const seed = await api(adminToken, `/api/v1/environments/${defaultEnv}/links`, {
    method: 'POST',
    body: JSON.stringify({
      title: linkTitle,
      domainId,
      slug,
      destinationUrl: `${destinationBase}?slug=primary`,
    }),
  })
  const seedBody = await seed.text()
  expect(seed.status, seedBody).toBe(201)
  linkId = JSON.parse(seedBody).id
})

test('L3 UI admin flow and browser resolver: destinations, rules, simulator, experiments, health, history, trace', async ({ browser }) => {
  const context = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  // Smart dashboard.
  await page.goto('/links/smart')
  await selectLink(page, 'smart-link-select')
  await expect(page.locator('[data-testid="smart-destination-count"]')).toHaveText('1')
  await expect(page.locator('[data-testid="smart-algorithm"]')).toHaveText('Priority')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-01-smart-dashboard-en-light.png'), fullPage: true })

  // Destinations: create Dest B and fallback C, edit B weight, verify last-destination policy.
  await page.goto('/links/destinations')
  await expect(page.locator('[data-testid="destinations-table"]')).toBeVisible()
  await selectLink(page, 'destinations-link-select')

  await page.locator('[data-testid="destination-create"]').click()
  await page.locator('[data-testid="destination-name"] input').fill('Dest B')
  await page.locator('[data-testid="destination-url"] input').fill(`${destinationBase}?slug=b`)
  await page.locator('[data-testid="destination-priority"] input').fill('10')
  await page.locator('[data-testid="destination-weight"] input').fill('200')
  await page.locator('[data-testid="destination-save"]').click()
  await expect(page.locator('[data-testid="destination-row-Dest B"]')).toBeVisible()

  await page.locator('[data-testid="destination-create"]').click()
  await page.locator('[data-testid="destination-name"] input').fill('Fallback C')
  await page.locator('[data-testid="destination-url"] input').fill(`${destinationBase}?slug=c`)
  await page.locator('[data-testid="destination-priority"] input').fill('90')
  await page.locator('[data-testid="destination-fallback"] input').check({ force: true })
  await page.locator('[data-testid="destination-save"]').click()
  await expect(page.locator('[data-testid="destination-row-Fallback C"]')).toBeVisible()

  const rowB = page.locator('[data-testid="destination-row-Dest B"]')
  await rowB.locator('[data-testid="destination-edit"]').click()
  await page.locator('[data-testid="destination-weight"] input').fill('150')
  await page.locator('[data-testid="destination-save"]').click()
  await expect(rowB).toContainText('150')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-02-destinations-en-light.png'), fullPage: true })

  // Rules: validation error, then create a declarative rule for utm_campaign=spring -> Dest B.
  await page.goto('/links/rules')
  await selectLink(page, 'rules-link-select')
  await page.locator('[data-testid="rule-create"]').click()
  await page.locator('[data-testid="rule-save"]').click()
  await expect(page.locator('[data-testid="rules-error"]')).toBeVisible()
  await page.locator('[data-testid="rule-name"] input').fill('Spring campaign')
  await chooseSelectOption(page, 'rule-target', 'Dest B (http://dest.example.test:5099/landing?slug=b)')
  await chooseSelectOption(page, 'rule-condition-field', 'utm_campaign')
  await page.locator('[data-testid="rule-condition-value"] input').fill('spring')
  await page.locator('[data-testid="rule-save"]').click()
  await expect(page.locator('[data-testid="rule-row-Spring campaign"]')).toBeVisible()
  await expect(page.locator('[data-testid="rules-error"]')).toHaveCount(0)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-03-rules-en-light.png'), fullPage: true })

  // Simulator: matched and unmatched decisions, zero side effects notice.
  await page.goto('/links/simulator')
  await selectLink(page, 'simulator-link-select')
  await expect(page.locator('[data-testid="simulator-zero-side-effect"]')).toBeVisible()
  await page.locator('[data-testid="sim-query"] input').fill('utm_campaign=spring')
  await page.locator('[data-testid="simulate-submit"]').click()
  await expect(page.locator('[data-testid="simulator-selected-destination"]')).toHaveText('Dest B')
  await expect(page.locator('[data-testid="simulator-reason"]')).toHaveText('rule_match')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-04-simulator-en-light.png'), fullPage: true })
  await page.locator('[data-testid="sim-query"] input').fill('utm_source=other')
  await page.locator('[data-testid="simulate-submit"]').click()
  await expect(page.locator('[data-testid="simulator-selected-destination"]')).toHaveText('Primary')

  // Experiments: create, start, honest analytics (Not Available), conversion, pause, winner, completed.
  await page.goto('/links/experiments')
  await selectLink(page, 'experiments-link-select')
  await page.locator('[data-testid="experiment-create"]').click()
  await page.locator('[data-testid="experiment-name"] input').fill('Hero test')
  await page.locator('[data-testid="experiment-save"]').click()
  const expRow = page.locator('[data-testid="experiment-row-Hero test"]')
  await expect(expRow).toBeVisible()
  await expect(expRow).toContainText('Draft')
  await expRow.locator('[data-testid="experiment-start"]').click()
  await expect(expRow).toContainText('Running')
  await expRow.locator('[data-testid="experiment-analytics"]').click()
  await expect(page.locator('[data-testid="experiment-analytics-section"]')).toBeVisible()
  await expect(page.locator('[data-testid="conversion-not-available"]')).toBeVisible()
  await page.locator('[data-testid="conversion-visitor"] input').fill('visitor-ui-1')
  await page.locator('[data-testid="conversion-submit"]').click()
  await expect(page.getByText('Conversions available').first()).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-05-experiments-en-light.png'), fullPage: true })
  await expRow.locator('[data-testid="experiment-pause"]').click()
  await expect(expRow).toContainText('Paused')
  await expRow.locator('[data-testid="experiment-winner-control"]').click()
  await expect(expRow).toContainText('Completed')
  await expect(expRow).toContainText('Control')

  // Health: override Primary to Unhealthy, history dialog, policy create/delete.
  await page.goto('/links/health')
  // Scope to the seeded L3 link so shared-DB combined runs with other L1/L2 links remain deterministic.
  const primaryHealthRow = page.locator('[data-testid="health-row-Primary"]').filter({ hasText: linkTitle })
  await expect(primaryHealthRow).toBeVisible()
  await primaryHealthRow.locator('[data-testid="health-override"]').click()
  await chooseSelectOption(page, 'health-override-status', 'Unhealthy')
  await page.locator('[data-testid="health-override-reason"] input').fill('E2E maintenance')
  await page.locator('[data-testid="health-override-save"]').click()
  await expect(primaryHealthRow.locator('[data-testid="health-status-Primary"]')).toHaveText('Unhealthy')
  await primaryHealthRow.locator('[data-testid="health-override"]').click()
  await chooseSelectOption(page, 'health-override-status', 'Healthy')
  await page.locator('[data-testid="health-override-reason"] input').fill('Restored')
  await page.locator('[data-testid="health-override-save"]').click()
  await expect(primaryHealthRow.locator('[data-testid="health-status-Primary"]')).toHaveText('Healthy')
  await primaryHealthRow.getByRole('button', { name: 'History' }).click()
  await expect(page.getByText('ManualOverride').first()).toBeVisible()
  await page.getByRole('button', { name: 'Close' }).click()

  await page.locator('[data-testid="health-policy-create"]').click()
  await page.locator('[data-testid="health-policy-name"] input').fill('E2E probe')
  await page.locator('[data-testid="health-policy-save"]').click()
  const policyRow = page.locator('[data-testid="health-policy-row-E2E probe"]')
  await expect(policyRow).toBeVisible()
  await policyRow.getByRole('button', { name: 'Delete' }).click()
  await expect(policyRow).toHaveCount(0)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-06-health-en-light.png'), fullPage: true })

  // Publish and exercise the real proxy resolver with rule + completed experiment winner.
  await publishSnapshot(adminToken)

  const resolverContext = await browser.newContext({ userAgent: 'Mozilla/5.0 (Linux; Android 14) Chrome/120 Mobile Safari/537.36' })
  const resolverPage = await resolverContext.newPage()
  attachDiagnostics(resolverPage)
  await resolverPage.goto(`http://${host}/${slug}?utm_campaign=spring`)
  await expect(resolverPage.locator('h1')).toHaveText('TARA_LINK_DESTINATION_OK')
  expect(resolverPage.url()).toContain('slug=b')

  await resolverPage.goto(`http://${host}/${slug}?x=1`)
  await expect(resolverPage.locator('h1')).toHaveText('TARA_LINK_DESTINATION_OK')
  expect(resolverPage.url()).toContain('slug=primary')
  await resolverContext.close()

  // Wait for trace ingestion to Management API.
  const deadline = Date.now() + 25_000
  let traces: any[] = []
  while (Date.now() < deadline) {
    const res = await api(adminToken, `/api/v1/environments/${defaultEnv}/link-routing/traces?linkId=${linkId}`)
    if (res.ok) {
      traces = await res.json() as any[]
      if (traces.some(t => t.decisionReason === 'rule_match')) break
    }
    await new Promise(r => setTimeout(r, 500))
  }
  expect(traces.some(t => t.decisionReason === 'rule_match'), `traces not ingested: ${JSON.stringify(traces)}`).toBe(true)

  await page.goto('/links/routing-history')
  await expect(page.locator('[data-testid="trace-row-rule_match"]').first()).toBeVisible({ timeout: 15_000 })
  await expect(page.locator('[data-testid="history-table"]')).toContainText('destination_created')
  await page.locator('[data-testid="trace-detail"]').first().click()
  await expect(page.getByText('Decision trace', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Close' }).click()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-07-history-en-light.png'), fullPage: true })
  await context.close()
})

test('L3 UI permissions, locale/RTL, theme and responsive checks', async ({ browser }) => {
  // Viewer: can view routing pages and simulate, cannot mutate.
  const viewerContext = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(viewerContext, 'en', 'light')
  const viewerPage = await viewerContext.newPage()
  attachDiagnostics(viewerPage)
  await loginThroughUi(viewerPage, 'viewer@tara.local', 'Viewer123!')
  await viewerPage.goto('/links/smart')
  await selectLink(viewerPage, 'smart-link-select')
  await expect(viewerPage.locator('[data-testid="smart-destination-count"]')).toBeVisible()
  await expect(viewerPage.locator('[data-testid="smart-validate"]')).toBeDisabled()
  await viewerPage.goto('/links/destinations')
  await selectLink(viewerPage, 'destinations-link-select')
  await expect(viewerPage.locator('[data-testid="destination-create"]')).toBeDisabled()
  await expect(viewerPage.locator('[data-testid="destination-edit"]').first()).toBeDisabled()
  await viewerPage.goto('/links/rules')
  await selectLink(viewerPage, 'rules-link-select')
  await expect(viewerPage.locator('[data-testid="rule-create"]')).toBeDisabled()
  await viewerPage.goto('/links/simulator')
  await selectLink(viewerPage, 'simulator-link-select')
  await viewerPage.locator('[data-testid="simulate-submit"]').click()
  await expect(viewerPage.locator('[data-testid="simulator-result"]')).toBeVisible()
  await viewerPage.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-08-viewer-simulator-en-light.png'), fullPage: true })
  await viewerContext.close()

  // Admin: FA/EN x light/dark and mobile responsive.
  const context = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  for (const [language, theme] of [['fa', 'light'], ['fa', 'dark'], ['en', 'light'], ['en', 'dark']] as const) {
    await setUiPreferences(context, language, theme)
    await page.goto('/links/smart')
    await expect(page.locator('[data-testid="smart-destination-count"]')).toBeVisible()
    const dir = await page.evaluate(() => document.documentElement.getAttribute('dir'))
    expect(dir, `dir ${language}`).toBe(language === 'fa' ? 'rtl' : 'ltr')
    const dark = await page.evaluate(() => !!document.querySelector('.v-application.v-theme--dark') || document.documentElement.classList.contains('v-theme--dark'))
    expect(dark, `theme ${theme}`).toBe(theme === 'dark')
    await page.screenshot({ path: path.join(artifacts, 'screenshots', `l3-smart-${language}-${theme}.png`), fullPage: true })
  }

  await setUiPreferences(context, 'fa', 'light')
  await page.goto('/links/rules')
  await expect(page.locator('[data-testid="rules-table"]')).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.getAttribute('dir'))).toBe('rtl')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-rules-fa-light.png'), fullPage: true })

  await setUiPreferences(context, 'en', 'light')
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/links/destinations')
  await expect(page.locator('[data-testid="destinations-table"]')).toBeVisible()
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
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l3-destinations-mobile-en-light.png'), fullPage: true })
  await page.setViewportSize({ width: 1280, height: 800 })
  await context.close()
})

test.afterAll(() => {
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
