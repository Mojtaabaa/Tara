import fs from 'node:fs'
import path from 'node:path'
import { expect, test, type BrowserContext, type Page } from '@playwright/test'

const apiBase = process.env.TARA_E2E_API || 'http://127.0.0.1:5116'
const artifacts = process.env.E2E_ARTIFACTS || path.resolve(process.cwd(), '../../artifacts/TARA-Link-E2E')
const defaultEnv = '11111111-1111-1111-1111-111111111101'
const host = 'go.example.test'
const destinationBase = 'http://dest.example.test:5099/landing'

const consoleErrors: string[] = []
const pageErrors: string[] = []
const failedRequests: string[] = []
const serverErrors: string[] = []

function attachDiagnostics(page: Page) {
  page.on('console', msg => {
    if (msg.type() === 'error')
      consoleErrors.push(msg.text())
  })
  page.on('pageerror', err => pageErrors.push(err.message))
  page.on('requestfailed', req => {
    const failure = req.failure()?.errorText || ''
    if (!failure.includes('ERR_ABORTED'))
      failedRequests.push(`${req.method()} ${req.url()} :: ${failure}`)
  })
  page.on('response', res => {
    if (res.status() >= 500)
      serverErrors.push(`${res.status()} ${res.request().method()} ${res.url()}`)
  })
}

async function apiLogin(username = 'admin@tara.local', password = 'Admin123!') {
  const res = await fetch(`${apiBase}/api/v1/auth/login`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ username, password }),
  })
  if (!res.ok)
    throw new Error(`login failed: ${res.status} ${await res.text()}`)
  return (await res.json()).accessToken as string
}

async function api(token: string, pathname: string, init: RequestInit = {}) {
  const res = await fetch(`${apiBase}${pathname}`, {
    ...init,
    headers: {
      authorization: `Bearer ${token}`,
      ...(init.body ? { 'content-type': 'application/json' } : {}),
      ...(init.headers || {}),
    },
  })
  return res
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
  await page.locator(`[data-testid="${testId}"]`).click()
  await page.locator('.v-overlay .v-list-item').filter({ hasText: text }).first().click()
}

async function clickRowAction(page: Page, testId: string, itemText: string) {
  await page.locator(`[data-testid="${testId}"]`).click()
  await page.locator('.v-overlay .v-list-item').filter({ hasText: itemText }).first().click()
}

async function publishSnapshot(token: string) {
  const res = await api(token, `/api/v1/environments/${defaultEnv}/publish/snapshot`, { method: 'POST' })
  const body = await res.text()
  expect(res.status, body).toBe(200)
  const snapshot = JSON.parse(body)
  await waitForProxyReady()
  return snapshot
}

async function waitForProxyReady() {
  const deadline = Date.now() + 20_000
  while (Date.now() < deadline) {
    try {
      const res = await fetch('http://127.0.0.1:80/health/ready')
      if (res.status === 200)
        return
    }
    catch {
      // keep waiting
    }
    await new Promise(r => setTimeout(r, 300))
  }
  throw new Error('Proxy did not become ready after publish')
}

test.describe.configure({ mode: 'serial' })

test.beforeAll(async () => {
  fs.mkdirSync(artifacts, { recursive: true })
  const token = await apiLogin()
  const createCluster = await api(token, `/api/v1/environments/${defaultEnv}/clusters`, {
    method: 'POST',
    body: JSON.stringify({
      id: 'e2e-cluster',
      policy: 'RoundRobin',
      destinations: [{ id: 'd1', address: 'http://127.0.0.1:5999/', weight: 1, enabled: true }],
    }),
  })
  if (!createCluster.ok && createCluster.status !== 409)
    throw new Error(`cluster setup failed: ${createCluster.status} ${await createCluster.text()}`)
})

test('L1 MVP browser flow: auth, domain verification, links, redirect, analytics, restore/purge', async ({ browser }) => {
  const context = await browser.newContext({
    baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173',
    permissions: ['clipboard-read', 'clipboard-write'],
  })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  const token = await apiLogin()

  // Login + navigation.
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')
  await expect(page.getByText('Link management', { exact: true }).first()).toBeVisible({ timeout: 30_000 })
  await page.getByText('Link management', { exact: true }).first().click()
  await expect(page.getByText('Link dashboard', { exact: true }).first()).toBeVisible()
  await page.getByText('Link dashboard', { exact: true }).first().click()
  await expect(page).toHaveURL(/\/links$/)
  await expect(page.getByText('Overview of short links and recent click activity.')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '01-dashboard-en-light.png'), fullPage: true })

  // Domain create + verification in test environment (Admin approval).
  await page.getByText('Short domains', { exact: true }).first().click()
  await expect(page).toHaveURL(/\/links\/domains$/)
  await page.locator('[data-testid="domain-add"]').click()
  await page.locator('[data-testid="domain-host"] input').fill(host)
  await page.locator('[data-testid="domain-create-submit"]').click()
  await expect(page.locator('td').filter({ hasText: host }).first()).toBeVisible()
  await clickRowAction(page, `domain-actions-${host}`, 'Verify domain')
  await chooseSelectOption(page, 'verify-method', 'Admin approval')
  await page.locator('[data-testid="domain-evidence"] input').fill('E2E internal approval')
  await page.locator('[data-testid="domain-verify-submit"]').click()
  await expect(page.locator('tr').filter({ hasText: host }).getByText('Verified', { exact: true })).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '02-domains-verified-en-light.png'), fullPage: true })

  // Categories and tags.
  await page.getByText('Categories', { exact: true }).first().click()
  await page.locator('[data-testid="category-add"]').click()
  await page.locator('[data-testid="category-name"] input').fill('Training')
  await page.locator('[data-testid="category-save"]').click()
  await expect(page.getByText('Training', { exact: true })).toBeVisible()
  await page.getByText('Tags', { exact: true }).first().click()
  await page.locator('[data-testid="tag-name"] input').fill('promo')
  await page.locator('[data-testid="tag-add"]').click()
  await expect(page.locator('td').filter({ hasText: 'promo' }).first()).toBeVisible()

  // Auto-generated slug link + expiration.
  await page.goto('/links/create')
  await page.locator('[data-testid="link-title"] input').fill('Auto Link')
  await page.locator('[data-testid="link-destination"] input').fill(`${destinationBase}?auto=1`)
  const future = new Date(Date.now() + 7 * 24 * 3600 * 1000)
  const localExpiry = new Date(future.getTime() - future.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
  await page.locator('[data-testid="link-valid-until"] input').fill(localExpiry)
  await page.locator('[data-testid="link-save"]').click()
  await expect(page).toHaveURL(/\/links\/[0-9a-f-]{36}$/)
  const autoShortUrl = (await page.locator('.link-url').first().textContent())?.trim() || ''
  expect(autoShortUrl).toMatch(new RegExp(`^http://${host.replaceAll('.', '\\.')}/[a-z0-9]{8}$`))
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Active')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '03-link-detail-en-light.png'), fullPage: true })

  // Duplicate link from detail page.
  await page.locator('[data-testid="link-duplicate"]').click()
  await expect(page).toHaveURL(/\/links\/[0-9a-f-]{36}$/)
  await expect(page.getByText('Auto Link', { exact: true }).first()).toBeVisible()

  // Custom slug link with category/tag.
  await page.goto('/links/create')
  await page.locator('[data-testid="link-title"] input').fill('Training Link')
  await page.locator('[data-testid="link-destination"] input').fill(`${destinationBase}?course=42`)
  await page.locator('[data-testid="link-slug"] input').fill('training')
  await chooseSelectOption(page, 'link-domain', host)
  await page.locator('[data-testid="link-save"]').click()
  await expect(page).toHaveURL(/\/links\/[0-9a-f-]{36}$/)
  const trainingUrl = `http://${host}/training`
  await expect(page.locator('.link-url').first()).toHaveText(trainingUrl)
  const detailUrl = page.url()

  // Publish and verify real redirect through Data Plane + browser host mapping.
  const snap1 = await publishSnapshot(token)
  fs.writeFileSync(path.join(artifacts, 'publish-1.json'), JSON.stringify(snap1, null, 2))
  const redirectResponse = await page.goto(trainingUrl)
  expect(redirectResponse?.status()).toBe(200)
  await expect(page.getByText('TARA_LINK_DESTINATION_OK')).toBeVisible()
  expect(page.url()).toContain('dest.example.test:5099/landing')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '04-destination-after-redirect.png'), fullPage: true })

  // Invalid slug branded error page.
  const missing = await page.goto(`http://${host}/does-not-exist-e2e`)
  expect(missing?.status()).toBe(404)
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr')
  await expect(page.getByText('Page not found')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '05-link-error-404.png'), fullPage: true })

  // Edit destination, then publish and verify new destination.
  await page.goto(detailUrl)
  await page.locator('[data-testid="link-edit"]').click()
  await expect(page.locator('[data-testid="link-title"] input')).toHaveValue('Training Link')
  await expect(page.locator('[data-testid="link-destination"] input')).toHaveValue(`${destinationBase}?course=42`)
  await page.locator('[data-testid="link-destination"] input').fill(`${destinationBase}?course=43`)
  await page.locator('[data-testid="link-save"]').click()
  await expect(page).toHaveURL(/\/links\/[0-9a-f-]{36}$/)
  await expect(page.locator('body')).toContainText('course=43')
  await publishSnapshot(token)
  await page.goto(trainingUrl)
  await expect(page.locator('#path')).toContainText('/landing?course=43')

  // Copy short URL from detail page.
  await page.goto(detailUrl)
  await page.getByRole('button', { name: 'Copy' }).first().click()
  await expect(page.getByText('Short link copied.')).toBeVisible()
  const clipboard = await page.evaluate(async () => navigator.clipboard.readText())
  expect(clipboard).toBe(trainingUrl)

  // Disable -> publish -> 410; enable -> publish -> redirect.
  await page.locator('[data-testid="link-toggle"]').click()
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Disabled')
  await publishSnapshot(token)
  const disabled = await page.goto(trainingUrl)
  expect(disabled?.status()).toBe(410)
  await expect(page.getByText('This link is disabled')).toBeVisible()
  await page.goto(detailUrl)
  await page.locator('[data-testid="link-toggle"]').click()
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Active')
  await publishSnapshot(token)
  await page.goto(trainingUrl)
  await expect(page.locator('#path')).toContainText('/landing?course=43')

  // Analytics ingestion becomes visible via Management API (real proxy -> ingestion).
  let clicksToday = 0
  const deadline = Date.now() + 15_000
  while (Date.now() < deadline) {
    const res = await api(token, `/api/v1/environments/${defaultEnv}/link-analytics/summary`)
    if (res.ok) {
      const summary = await res.json()
      clicksToday = Number(summary.clicksToday || 0)
      if (clicksToday >= 1)
        break
    }
    await new Promise(r => setTimeout(r, 500))
  }
  expect(clicksToday).toBeGreaterThanOrEqual(1)
  await page.goto('/links/analytics')
  await expect(page.getByText('Click reports', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '06-analytics-en-light.png'), fullPage: true })

  // List: search, filter, pagination, delete, show deleted, restore, purge, confirm guards.
  // Create extra links via API to exercise pagination (pageSize 20).
  for (let i = 0; i < 21; i++) {
    const res = await api(token, `/api/v1/environments/${defaultEnv}/links`, {
      method: 'POST',
      headers: { 'Idempotency-Key': `e2e-page-${Date.now()}-${i}` },
      body: JSON.stringify({
        title: `Bulk Page Link ${i}`,
        domainId: (await (await api(token, `/api/v1/environments/${defaultEnv}/link-domains`)).json()).find((d: any) => d.host === host).id,
        destinationUrl: `${destinationBase}?bulk=${i}`,
      }),
    })
    expect(res.status, await res.clone().text()).toBe(201)
  }

  await page.goto('/links/list')
  await expect(page.getByText('Bulk Page Link 20', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="link-search"] input').fill('Training Link')
  await expect(page.getByText('Training Link', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="link-search"] input').fill('')
  await page.waitForTimeout(700)
  const pagerButtons = page.locator('.v-pagination button')
  await expect(pagerButtons).toHaveCount(4)
  await pagerButtons.nth(2).click()
  await expect(page.getByText('Bulk Page Link 0', { exact: true }).first()).toBeVisible()
  await pagerButtons.nth(1).click()
  await expect(page.getByText('Bulk Page Link 20', { exact: true }).first()).toBeVisible()

  // Soft delete training link with explicit confirm dialog.
  await page.goto(detailUrl)
  await page.locator('[data-testid="link-delete"]').click()
  await expect(page.getByText('Delete link', { exact: true }).last()).toBeVisible()
  await page.locator('[data-testid="confirm-action"]').click()
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Deleted')
  await expect(page.locator('[data-testid="link-restore"]')).toBeVisible()

  // Show deleted filter on list.
  await page.goto('/links/list')
  await page.getByLabel('Show deleted links only').check()
  await expect(page.locator('tr').filter({ hasText: 'Training Link' })).toBeVisible()
  await page.getByLabel('Show deleted links only').uncheck()

  // Restore from detail page.
  await page.goto(detailUrl)
  await page.locator('[data-testid="link-restore"]').click()
  await page.locator('[data-testid="confirm-action"]').click()
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Active')

  // Delete again and purge with mandatory acknowledgement.
  await page.locator('[data-testid="link-delete"]').click()
  await page.locator('[data-testid="confirm-action"]').click()
  await expect(page.locator('[data-testid="link-status"]')).toContainText('Deleted')
  await page.locator('[data-testid="link-purge"]').click()
  const confirmButton = page.locator('[data-testid="confirm-action"]')
  await expect(confirmButton).toBeDisabled()
  await page.getByLabel('I understand this action is irreversible.').check()
  await expect(confirmButton).toBeEnabled()
  await confirmButton.click()
  await expect(page).toHaveURL(/\/links\/list$/)
  await expect(page.locator('tr').filter({ hasText: 'Training Link' })).toHaveCount(0)

  // Four UI states: fa/en x light/dark, RTL/LTR, URL direction, screenshots.
  for (const [language, theme] of [['fa', 'light'], ['fa', 'dark'], ['en', 'light'], ['en', 'dark']] as const) {
    await setUiPreferences(context, language, theme)
    await page.goto('/links/list')
    await expect(page.locator('html')).toHaveAttribute('lang', language)
    await expect(page.locator('html')).toHaveAttribute('dir', language === 'fa' ? 'rtl' : 'ltr')
    await expect(page.locator('[data-testid="link-search"] input')).toBeVisible()
    await expect(page.locator('tr').filter({ hasText: 'Bulk Page Link' }).first()).toBeVisible()
    await page.waitForTimeout(400)
    const dark = await page.evaluate(() => !!document.querySelector('.v-application.v-theme--dark') || document.documentElement.classList.contains('v-theme--dark'))
    expect(dark, `theme ${theme} should be applied`).toBe(theme === 'dark')
    await page.screenshot({ path: path.join(artifacts, 'screenshots', `07-list-${language}-${theme}.png`), fullPage: true })
  }
  await setUiPreferences(context, 'en', 'light')

  // Responsive checks (tablet/mobile viewport).
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/links/list')
  await expect(page.getByText('All links', { exact: true }).first()).toBeVisible()
  const overflowInfo = await page.evaluate(() => {
    const main = document.querySelector('main') as HTMLElement | null
    const card = document.querySelector('.v-card') as HTMLElement | null
    return {
      main: main ? main.scrollWidth - main.clientWidth : 0,
      card: card ? card.scrollWidth - card.clientWidth : 0,
      doc: document.documentElement.scrollWidth - window.innerWidth,
    }
  })
  // Existing console top bar has minor overflow at 390px; Link page content itself must fit.
  expect(overflowInfo.main, JSON.stringify(overflowInfo)).toBeLessThan(20)
  expect(overflowInfo.card, JSON.stringify(overflowInfo)).toBeLessThan(20)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '08-list-mobile-en-light.png'), fullPage: true })
  await page.setViewportSize({ width: 1280, height: 800 })

  // Console/network health check.
  expect(pageErrors, `page errors: ${pageErrors.join('\n')}`).toEqual([])
  expect(serverErrors, `server errors: ${serverErrors.join('\n')}`).toEqual([])
  // 404/410 resource console messages are expected because the flow intentionally visits a missing and a disabled link.
  const unexpectedConsole = consoleErrors.filter(e =>
    !e.includes('favicon')
    && !e.includes('Download the Vue Devtools')
    && !e.includes('status of 404 (Not Found)')
    && !e.includes('status of 410 (Gone)'),
  )
  expect(unexpectedConsole, `console errors: ${unexpectedConsole.join('\n')}`).toEqual([])
  expect(failedRequests, `failed requests: ${failedRequests.join('\n')}`).toEqual([])

  await context.close()
})

test('Feature flag disables Link API and navigation in simulated disabled environment', async ({ browser }) => {
  const context = await browser.newContext()
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  await page.route('**/api/v1/link-capabilities', route => route.fulfill({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ enabled: false, permissions: [] }),
  }))
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')
  await page.waitForTimeout(500)
  await expect(page.getByText('Link management', { exact: true })).toHaveCount(0)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '09-feature-flag-disabled.png'), fullPage: true })
  await context.close()
})

test('Permission-based navigation hides create and backend rejects viewer mutations', async ({ browser }) => {
  const context = await browser.newContext()
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'viewer@tara.local', 'Viewer123!')
  await expect(page.getByText('Link management', { exact: true }).first()).toBeVisible()
  await page.getByText('Link management', { exact: true }).first().click()
  await expect(page.getByText('Link dashboard', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Create new link', { exact: true })).toHaveCount(0)
  await expect(page.getByText('Link settings', { exact: true })).toHaveCount(0)
  await expect(page.getByText('All links', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Short domains', { exact: true }).first()).toBeVisible()
  await page.goto('/links/list')
  await expect(page.getByText('All links', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', '10-viewer-list-en-light.png'), fullPage: true })
  await page.goto('/links/create')
  await expect(page.locator('[data-testid="permission-denied"]')).toBeVisible()
  const viewerToken = await apiLogin('viewer@tara.local', 'Viewer123!')
  const createRes = await api(viewerToken, `/api/v1/environments/${defaultEnv}/links`, {
    method: 'POST',
    body: JSON.stringify({ title: 'blocked', domainId: '00000000-0000-0000-0000-000000000001', destinationUrl: 'https://example.test/' }),
  })
  expect(createRes.status).toBe(403)
  await context.close()
})
