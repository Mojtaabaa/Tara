import fs from 'node:fs'
import path from 'node:path'
import { expect, test, type Browser, type BrowserContext, type Page } from '@playwright/test'

const apiBase = process.env.TARA_E2E_API || 'http://127.0.0.1:5116'
const artifacts = process.env.E2E_ARTIFACTS || path.resolve(process.cwd(), '../../artifacts/TARA-Link-E2E')
const defaultEnv = '11111111-1111-1111-1111-111111111101'
const host = 'l2.example.test'
const destinationPort = process.env.E2E_DEST_PORT || '5099'
const destinationBase = `http://dest.example.test:${destinationPort}/landing`
const password = 'E2ePass!123'
const humanUserAgent = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36'

const consoleErrors: string[] = []
const pageErrors: string[] = []
const failedRequests: string[] = []
const serverErrors: string[] = []

let adminToken = ''
let domainId = ''
const seeded: Record<string, { id: string; shortUrl: string; etag?: string }> = {}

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

async function apiLogin(username = 'admin@tara.local', passwordValue = 'Admin123!') {
  const res = await fetch(`${apiBase}/api/v1/auth/login`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ username, password: passwordValue }),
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
    method: 'POST', body: JSON.stringify({ method: 'AdminApproval', evidence: 'L2 E2E approval' }),
  })
  expect(verify.ok, await verify.text()).toBe(true)
  return domain.id as string
}

async function seedLink(token: string, slug: string, extra: Record<string, unknown> = {}) {
  const res = await api(token, `/api/v1/environments/${defaultEnv}/links`, {
    method: 'POST',
    body: JSON.stringify({
      title: `L2 ${slug}`,
      domainId,
      slug,
      destinationUrl: `${destinationBase}?slug=${slug}`,
      ...extra,
    }),
  })
  const body = await res.text()
  expect(res.status, body).toBe(201)
  const dto = JSON.parse(body)
  seeded[slug] = { id: dto.id, shortUrl: dto.shortUrl, etag: dto.etag }
  return dto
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

async function pollJob(token: string, jobId: string) {
  const deadline = Date.now() + 30_000
  while (Date.now() < deadline) {
    const res = await api(token, `/api/v1/environments/${defaultEnv}/links/bulk/jobs/${jobId}`)
    const job = await res.json()
    if (job.status === 'Completed' || job.status === 'Failed')
      return job
    await new Promise(r => setTimeout(r, 300))
  }
  throw new Error(`Job ${jobId} did not complete`)
}

function crc32(buffer: Buffer) {
  let crc = 0xFFFFFFFF
  for (const byte of buffer) {
    crc ^= byte
    for (let i = 0; i < 8; i++) crc = (crc & 1) ? (crc >>> 1) ^ 0xEDB88320 : crc >>> 1
  }
  return (crc ^ 0xFFFFFFFF) >>> 0
}

function makeStoredZip(files: Array<{ name: string; data: Buffer }>) {
  const localParts: Buffer[] = []
  const centralParts: Buffer[] = []
  let offset = 0
  for (const file of files) {
    const name = Buffer.from(file.name, 'utf8')
    const crc = crc32(file.data)
    const local = Buffer.alloc(30)
    local.writeUInt32LE(0x04034b50, 0)
    local.writeUInt16LE(20, 4)
    local.writeUInt16LE(0x0800, 6)
    local.writeUInt16LE(0, 8)
    local.writeUInt16LE(0, 10)
    local.writeUInt16LE(0, 12)
    local.writeUInt32LE(crc, 14)
    local.writeUInt32LE(file.data.length, 18)
    local.writeUInt32LE(file.data.length, 22)
    local.writeUInt16LE(name.length, 26)
    local.writeUInt16LE(0, 28)
    localParts.push(local, name, file.data)
    const central = Buffer.alloc(46)
    central.writeUInt32LE(0x02014b50, 0)
    central.writeUInt16LE(20, 4)
    central.writeUInt16LE(20, 6)
    central.writeUInt16LE(0x0800, 8)
    central.writeUInt16LE(0, 10)
    central.writeUInt16LE(0, 12)
    central.writeUInt16LE(0, 14)
    central.writeUInt32LE(crc, 16)
    central.writeUInt32LE(file.data.length, 20)
    central.writeUInt32LE(file.data.length, 24)
    central.writeUInt16LE(name.length, 28)
    central.writeUInt16LE(0, 30)
    central.writeUInt16LE(0, 32)
    central.writeUInt16LE(0, 34)
    central.writeUInt16LE(0, 36)
    central.writeUInt32LE(0, 38)
    central.writeUInt32LE(offset, 42)
    centralParts.push(central, name)
    offset += 30 + name.length + file.data.length
  }
  const centralSize = centralParts.reduce((sum, b) => sum + b.length, 0)
  const end = Buffer.alloc(22)
  end.writeUInt32LE(0x06054b50, 0)
  end.writeUInt16LE(0, 4)
  end.writeUInt16LE(0, 6)
  end.writeUInt16LE(files.length, 8)
  end.writeUInt16LE(files.length, 10)
  end.writeUInt32LE(centralSize, 12)
  end.writeUInt32LE(offset, 16)
  end.writeUInt16LE(0, 20)
  return Buffer.concat([...localParts, ...centralParts, end])
}

function createMinimalXlsx(rows: string[][]) {
  const esc = (s: string) => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;')
  const colName = (index: number) => String.fromCharCode(65 + index)
  const sheetRows = rows.map((row, r) => `<row r="${r + 1}">${row.map((value, c) =>
    `<c r="${colName(c)}${r + 1}" t="inlineStr"><is><t>${esc(value)}</t></is></c>`).join('')}</row>`).join('')
  const sheet = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>${sheetRows}</sheetData></worksheet>`
  const workbook = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Links" sheetId="1" r:id="rId1"/></sheets></workbook>'
  const wbRels = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>'
  const rootRels = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>'
  const types = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>'
  return makeStoredZip([
    { name: '[Content_Types].xml', data: Buffer.from(types) },
    { name: '_rels/.rels', data: Buffer.from(rootRels) },
    { name: 'xl/workbook.xml', data: Buffer.from(workbook) },
    { name: 'xl/_rels/workbook.xml.rels', data: Buffer.from(wbRels) },
    { name: 'xl/worksheets/sheet1.xml', data: Buffer.from(sheet) },
  ])
}

async function setUiPreferences(context: BrowserContext, language: 'fa' | 'en', theme: 'light' | 'dark') {
  await context.addCookies([
    { name: 'TARA-language', value: language, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-theme', value: theme, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-color-scheme', value: theme, domain: '127.0.0.1', path: '/' },
  ])
}

async function loginThroughUi(page: Page, username: string, passwordValue: string) {
  await page.goto('/login')
  await page.locator('input[placeholder="admin@tara.local"]').fill(username)
  await page.locator('input[type="password"]').fill(passwordValue)
  await page.locator('button[type="submit"]').click()
  await expect(page).not.toHaveURL(/\/login/, { timeout: 60_000 })
}

async function chooseSelectOption(page: Page, testId: string, text: string) {
  await page.locator(`[data-testid="${testId}"]`).click()
  await page.locator('.v-overlay .v-list-item').filter({ hasText: text }).first().click()
}

async function selectSecureLink(page: Page, title: string, linkId: string) {
  const wait = page.waitForResponse(r => r.request().method() === 'GET' && r.url().includes(`/links/${linkId}/security`) && r.status() === 200, { timeout: 15_000 })
  await chooseSelectOption(page, 'secure-link-select', title)
  await wait
  await page.waitForTimeout(200)
}

async function downloadWith(page: Page, action: () => Promise<void>, filePath: string) {
  const [download] = await Promise.all([page.waitForEvent('download', { timeout: 30_000 }), action()])
  await download.saveAs(filePath)
  return { name: download.suggestedFilename(), size: fs.statSync(filePath).size }
}

function localInput(date: Date) {
  return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
}

test.describe.configure({ mode: 'serial' })

test.beforeAll(async () => {
  fs.mkdirSync(path.join(artifacts, 'screenshots'), { recursive: true })
  adminToken = await apiLogin()
  domainId = await ensureDomain(adminToken)
  await seedLink(adminToken, 'l2-pw')
  await seedLink(adminToken, 'l2-single')
  await seedLink(adminToken, 'l2-limited')
  await seedLink(adminToken, 'l2-sched')
  await seedLink(adminToken, 'l2-policy')
  await seedLink(adminToken, 'l2-mod')
  await seedLink(adminToken, 'l2-qr')
  await seedLink(adminToken, 'l2-import-target')
  await seedLink(adminToken, 'l2-active', {
    validFromUtc: new Date(Date.now() - 3600_000).toISOString(),
    validUntilUtc: new Date(Date.now() + 7200_000).toISOString(),
  })
  const xlsx = createMinimalXlsx([
    ['Title', 'Slug', 'Host', 'DestinationUrl'],
    ['Excel Imported Row', 'excel-imported', host, `${destinationBase}?excel=1`],
  ])
  fs.writeFileSync(path.join(artifacts, 'e2e-excel-import.xlsx'), xlsx)
})

test('L2 UI: secure settings, moderation, QR designer and downloads', async ({ browser }) => {
  const context = await browser.newContext({
    baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173',
    permissions: ['clipboard-read', 'clipboard-write'],
  })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  // Secure link page: password, usage limits, schedule, access policy/rate limit.
  await page.goto('/links/secure')
  await expect(page.getByText('Secure link settings', { exact: true }).first()).toBeVisible()
  await selectSecureLink(page, 'L2 l2-pw', seeded['l2-pw'].id)
  await page.locator('[data-testid="secure-password"] input').fill(password)
  await page.locator('[data-testid="secure-password-set"]').click()
  await expect(page.getByText('Password updated', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-01-secure-password-en-light.png'), fullPage: true })

  await selectSecureLink(page, 'L2 l2-single', seeded['l2-single'].id)
  await page.locator('[data-testid="secure-usage-limit"] input').fill('1')
  await page.locator('[data-testid="secure-usage-save"]').click()
  await expect(page.getByText('Usage limit updated', { exact: true }).first()).toBeVisible()
  await selectSecureLink(page, 'L2 l2-limited', seeded['l2-limited'].id)
  await page.locator('[data-testid="secure-usage-limit"] input').fill('2')
  await page.locator('[data-testid="secure-usage-save"]').click()
  await expect(page.getByText('Usage limit updated', { exact: true }).first()).toBeVisible()

  await selectSecureLink(page, 'L2 l2-sched', seeded['l2-sched'].id)
  await page.locator('[data-testid="schedule-from"] input').fill(localInput(new Date(Date.now() + 2 * 3600_000)))
  await page.locator('[data-testid="schedule-until"] input').fill(localInput(new Date(Date.now() + 3 * 3600_000)))
  await page.locator('[data-testid="schedule-save"]').click()
  await expect(page.getByText('Schedule updated', { exact: true }).first()).toBeVisible()

  await selectSecureLink(page, 'L2 l2-policy', seeded['l2-policy'].id)
  await page.locator('[data-testid="policy-allowed-cidrs"] input').fill('10.0.0.0/8')
  await page.locator('[data-testid="policy-rate-limit"] input').fill('60')
  await page.locator('[data-testid="policy-distributed"] input').check({ force: true })
  await page.locator('[data-testid="policy-save"]').click()
  await expect(page.getByText('Access policy updated', { exact: true }).first()).toBeVisible()
  const policyDetail = await (await api(adminToken, `/api/v1/environments/${defaultEnv}/links/${seeded['l2-policy'].id}/security`)).json()
  expect(policyDetail.rateLimitPerMinute).toBe(60)
  expect(policyDetail.rateLimitDistributed).toBe(true)
  expect(policyDetail.accessPolicy.allowedCidrs).toEqual(['10.0.0.0/8'])
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-02-secure-policy-en-light.png'), fullPage: true })

  // Moderation page: quarantine, abuse report + resolve, blocklist add/delete.
  await page.goto('/links/moderation')
  await expect(page.getByText('Moderation & abuse', { exact: true }).first()).toBeVisible()
  await chooseSelectOption(page, 'moderation-link-select', 'L2 l2-mod')
  await page.locator('[data-testid="quarantine-reason"] input').fill('E2E quarantine reason')
  await page.locator('[data-testid="quarantine-submit"]').click()
  await expect(page.getByText('Link quarantined.', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="report-message"] input').fill('E2E abuse report message')
  await page.locator('[data-testid="report-create"]').click()
  await expect(page.locator('tr').filter({ hasText: 'E2E abuse report message' })).toBeVisible()
  await page.locator('tr').filter({ hasText: 'E2E abuse report message' }).getByRole('button', { name: 'Review' }).click()
  await expect(page.locator('tr').filter({ hasText: 'E2E abuse report message' }).getByText('Reviewed', { exact: true })).toBeVisible()
  await page.locator('[data-testid="blocklist-pattern"] input').fill('blocked-e2e.example.test')
  await page.locator('[data-testid="blocklist-add"]').click()
  await expect(page.locator('td').filter({ hasText: 'blocked-e2e.example.test' }).first()).toBeVisible()
  const entryRow = page.locator('tr').filter({ hasText: 'blocked-e2e.example.test' }).first()
  await entryRow.getByRole('button', { name: 'Delete' }).click()
  await expect(page.locator('td').filter({ hasText: 'blocked-e2e.example.test' })).toHaveCount(0)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-03-moderation-en-light.png'), fullPage: true })

  // QR designer: preview, PNG/SVG download, template, bulk ZIP.
  await page.goto('/links/qr')
  await expect(page.getByText('QR Code designer', { exact: true }).first()).toBeVisible()
  await chooseSelectOption(page, 'qr-link-select', 'L2 l2-qr')
  await page.locator('[data-testid="qr-preview"]').click()
  await expect(page.locator('img[alt="Preview"]')).toBeVisible({ timeout: 20_000 })
  const pngDownload = await downloadWith(page, () => page.locator('[data-testid="qr-download"]').click(), path.join(artifacts, 'qr-e2e.png'))
  expect(pngDownload.name).toMatch(/\.png$/)
  expect(fs.readFileSync(path.join(artifacts, 'qr-e2e.png')).subarray(0, 4).toString('hex')).toBe('89504e47')
  await chooseSelectOption(page, 'qr-format', 'svg')
  await page.locator('[data-testid="qr-preview"]').click()
  await expect(page.locator('object[type="image/svg+xml"]')).toBeVisible({ timeout: 20_000 })
  const svgDownload = await downloadWith(page, () => page.locator('[data-testid="qr-download"]').click(), path.join(artifacts, 'qr-e2e.svg'))
  expect(svgDownload.name).toMatch(/\.svg$/)
  expect(fs.readFileSync(path.join(artifacts, 'qr-e2e.svg'), 'utf8')).toContain('<svg')
  await page.locator('[data-testid="qr-template-name"] input').fill('E2E Template')
  await page.locator('[data-testid="qr-template-save"]').click()
  await expect(page.getByText('Template saved.', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="qr-bulk-check"] input').first().check({ force: true })
  const zipDownload = await downloadWith(page, () => page.locator('[data-testid="qr-bulk-download"]').click(), path.join(artifacts, 'qr-e2e.zip'))
  expect(zipDownload.name).toMatch(/\.zip$/)
  expect(fs.readFileSync(path.join(artifacts, 'qr-e2e.zip')).subarray(0, 2).toString()).toBe('PK')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-04-qr-designer-en-light.png'), fullPage: true })

  await context.close()
})

test('L2 browser resolver: password, single/limited use, schedule, policy, quarantine and release', async ({ browser }) => {
  await publishSnapshot(adminToken)
  const url = (slug: string) => `http://${host}/${slug}`

  // Password protected: EN + FA RTL form, wrong path/CSRF not needed; correct password redirects.
  const enContext = await browser.newContext({ userAgent: humanUserAgent })
  const enPage = await enContext.newPage()
  attachDiagnostics(enPage)
  const pwGet = await enPage.goto(url('l2-pw'))
  expect(pwGet?.status()).toBe(200)
  await expect(enPage.getByText('This link is password protected', { exact: true })).toBeVisible()
  await expect(enPage.locator('html')).toHaveAttribute('dir', 'ltr')
  const faContext = await browser.newContext({ locale: 'fa-IR', userAgent: humanUserAgent })
  const faPage = await faContext.newPage()
  await faPage.goto(url('l2-pw'))
  await expect(faPage.getByText('این لینک محافظت‌شده است', { exact: true })).toBeVisible()
  await expect(faPage.locator('html')).toHaveAttribute('dir', 'rtl')
  await faContext.close()
  await enPage.locator('input[type="password"]').fill(password)
  await enPage.getByRole('button', { name: 'Continue' }).click()
  await expect(enPage).toHaveURL(new RegExp(`dest\\.example\\.test:${destinationPort}/landing`))
  await expect(enPage.getByText('TARA_LINK_DESTINATION_OK')).toBeVisible()
  await enContext.close()

  // Single-use: interstitial does not consume; confirm redirects once; next attempt 410.
  const singleContext = await browser.newContext({ userAgent: humanUserAgent })
  const singlePage = await singleContext.newPage()
  attachDiagnostics(singlePage)
  const singleFirst = await singlePage.goto(url('l2-single'))
  expect(singleFirst?.status()).toBe(200)
  await expect(singlePage.getByText('Confirm link access', { exact: true })).toBeVisible()
  await singlePage.getByRole('button', { name: 'Continue' }).click()
  await expect(singlePage).toHaveURL(new RegExp(`dest\\.example\\.test:${destinationPort}/landing`))
  await singlePage.goto(url('l2-single'))
  await expect(singlePage.getByText('Confirm link access', { exact: true })).toBeVisible()
  const singleThird = await Promise.all([
    singlePage.waitForNavigation({ waitUntil: 'domcontentloaded' }),
    singlePage.getByRole('button', { name: 'Continue' }).click(),
  ])
  expect(singleThird[0]?.status()).toBe(410)
  await expect(singlePage.getByText('This link has reached its usage limit')).toBeVisible()
  await singleContext.close()

  // Limited-use (2): two redirects then 410.
  const limitedContext = await browser.newContext({ userAgent: humanUserAgent })
  const limitedPage = await limitedContext.newPage()
  attachDiagnostics(limitedPage)
  for (let i = 0; i < 2; i++) {
    await limitedPage.goto(url('l2-limited'))
    await limitedPage.getByRole('button', { name: 'Continue' }).click()
    await expect(limitedPage).toHaveURL(new RegExp(`dest\\.example\\.test:${destinationPort}/landing`))
  }
  await limitedPage.goto(url('l2-limited'))
  const limitedThird = await Promise.all([
    limitedPage.waitForNavigation({ waitUntil: 'domcontentloaded' }),
    limitedPage.getByRole('button', { name: 'Continue' }).click(),
  ])
  expect(limitedThird[0]?.status()).toBe(410)
  await expect(limitedPage.getByText('This link has reached its usage limit')).toBeVisible()
  await limitedContext.close()

  // Schedule: future start is not eligible (410); active window redirects.
  const schedContext = await browser.newContext({ userAgent: humanUserAgent })
  const schedPage = await schedContext.newPage()
  attachDiagnostics(schedPage)
  const future = await schedPage.goto(url('l2-sched'))
  expect(future?.status()).toBe(410)
  await expect(schedPage.getByText('This link has expired', { exact: true })).toBeVisible()
  const active = await schedPage.goto(url('l2-active'))
  expect(active?.status()).toBe(200)
  await expect(schedPage.getByText('TARA_LINK_DESTINATION_OK')).toBeVisible()
  await schedContext.close()

  // Access policy: allowed CIDR 10/8 denies loopback browser with 403.
  const policyContext = await browser.newContext({ userAgent: humanUserAgent })
  const policyPage = await policyContext.newPage()
  attachDiagnostics(policyPage)
  const denied = await policyPage.goto(url('l2-policy'))
  expect(denied?.status()).toBe(403)
  await expect(policyPage.getByText('Access denied', { exact: true })).toBeVisible()
  await policyContext.close()

  // Quarantine excludes link; release + republish restores redirect.
  const modContext = await browser.newContext({ userAgent: humanUserAgent })
  const modPage = await modContext.newPage()
  attachDiagnostics(modPage)
  const quarantined = await modPage.goto(url('l2-mod'))
  expect(quarantined?.status()).toBe(404)
  await modContext.close()

  const adminUi = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(adminUi, 'en', 'light')
  const adminPage = await adminUi.newPage()
  await loginThroughUi(adminPage, 'admin@tara.local', 'Admin123!')
  await adminPage.goto('/links/moderation')
  await chooseSelectOption(adminPage, 'moderation-link-select', 'L2 l2-mod')
  await adminPage.locator('[data-testid="release-submit"]').click()
  await expect(adminPage.getByText('Link released.', { exact: true }).first()).toBeVisible()
  await adminUi.close()
  await publishSnapshot(adminToken)
  const releasedContext = await browser.newContext({ userAgent: humanUserAgent })
  const releasedPage = await releasedContext.newPage()
  const released = await releasedPage.goto(url('l2-mod'))
  expect(released?.status()).toBe(200)
  await expect(releasedPage.getByText('TARA_LINK_DESTINATION_OK')).toBeVisible()
  await releasedContext.close()
})

test('L2 UI: bulk import/export, analytics exports, policies, permissions and locales', async ({ browser }) => {
  const context = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  attachDiagnostics(page)
  await loginThroughUi(page, 'admin@tara.local', 'Admin123!')

  // CSV import preview with validation error, job history, error report.
  const csvPath = path.join(artifacts, 'e2e-import.csv')
  fs.writeFileSync(csvPath, [
    'Title,Slug,Host,DestinationUrl,Description,RedirectType,ValidFromUtc,ValidUntilUtc',
    `E2E Imported,e2e-imported,${host},${destinationBase}?imported=1,,302,,`,
    `E2E Invalid,e2e-invalid,${host},javascript:alert(1),,302,,`,
  ].join('\r\n'))
  await page.goto('/links/import')
  await expect(page.getByText('Bulk operations & import/export', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="import-file"] input[type="file"]').setInputFiles(csvPath)
  await page.locator('[data-testid="import-preview"]').click()
  await expect(page.locator('[data-testid="import-valid-count"]')).toContainText('1')
  await expect(page.locator('[data-testid="import-invalid-count"]')).toContainText('1')
  await expect(page.locator('[data-testid="import-errors-title"]')).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-05-import-preview-en-light.png'), fullPage: true })
  await page.locator('[data-testid="import-start"]').click()
  await expect(page).toHaveURL(/\/links\/jobs$/)
  await expect(page.locator('tr').filter({ hasText: 'Import' }).filter({ hasText: 'Completed' }).first()).toBeVisible({ timeout: 30_000 })
  const errorDownload = await downloadWith(page,
    () => page.locator('tr').filter({ hasText: 'Import' }).first().getByRole('button', { name: 'Error report' }).click(),
    path.join(artifacts, 'e2e-errors.json'))
  expect(errorDownload.name).toMatch(/errors\.json$/)
  const errorBody = fs.readFileSync(path.join(artifacts, 'e2e-errors.json'), 'utf8')
  expect(errorBody).toContain('rowNumber')
  expect(errorBody).toContain('Only http and https URLs are allowed.')

  // Excel import from a real exported XLSX.
  await page.goto('/links/import')
  await page.locator('[data-testid="import-file"] input[type="file"]').setInputFiles(path.join(artifacts, 'e2e-excel-import.xlsx'))
  await page.locator('[data-testid="import-preview"]').click()
  await expect(page.locator('[data-testid="import-valid-count"]')).toContainText('1')
  await page.locator('[data-testid="import-start"]').click()
  await expect(page).toHaveURL(/\/links\/jobs$/)
  await expect(page.locator('tr').filter({ hasText: 'Import' }).filter({ hasText: 'Completed' })).toHaveCount(2, { timeout: 30_000 })

  // CSV export + Excel export through background jobs.
  for (const format of ['csv', 'xlsx'] as const) {
    await page.goto('/links/import')
    await page.getByRole('tab', { name: 'Export' }).click()
    await chooseSelectOption(page, 'export-format', format)
    const priorCompleted = await (await api(adminToken, `/api/v1/environments/${defaultEnv}/links/bulk/jobs?pageSize=100`)).json()
    const priorExportCount = (priorCompleted.items as any[]).filter(j => j.jobType === 'Export' && j.status === 'Completed').length
    await page.locator('[data-testid="export-start"]').click()
    await expect(page).toHaveURL(/\/links\/jobs$/)
    await expect(page.locator('tr').filter({ hasText: 'Export' }).filter({ hasText: 'Completed' })).toHaveCount(priorExportCount + 1, { timeout: 30_000 })
    const row = page.locator('tr').filter({ hasText: 'Export' }).filter({ hasText: 'Completed' }).first()
    const outPath = path.join(artifacts, `e2e-export.${format}`)
    const dl = await downloadWith(page, () => row.getByRole('button', { name: 'Download' }).click(), outPath)
    expect(dl.name).toMatch(new RegExp(`\\.${format}$`))
    expect(dl.size).toBeGreaterThan(10)
    if (format === 'csv') expect(fs.readFileSync(outPath, 'utf8')).toContain('Title')
    else expect(fs.readFileSync(outPath).subarray(0, 2).toString()).toBe('PK')
  }
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-06-jobs-en-light.png'), fullPage: true })

  // Advanced analytics page + exports.
  const deadline = Date.now() + 15_000
  while (Date.now() < deadline) {
    const adv = await api(adminToken, `/api/v1/environments/${defaultEnv}/link-analytics/advanced`)
    if (adv.ok && (await adv.json()).totalClicks >= 1) break
    await new Promise(r => setTimeout(r, 400))
  }
  await page.goto('/links/analytics')
  await expect(page.getByText('Advanced analytics', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Browser', { exact: true }).first()).toBeVisible()
  const advCsv = await downloadWith(page, () => page.getByRole('button', { name: 'Export CSV' }).click(), path.join(artifacts, 'e2e-analytics.csv'))
  expect(advCsv.size).toBeGreaterThan(10)
  const advXlsx = await downloadWith(page, () => page.getByRole('button', { name: 'Export Excel' }).click(), path.join(artifacts, 'e2e-analytics.xlsx'))
  expect(fs.readFileSync(path.join(artifacts, 'e2e-analytics.xlsx')).subarray(0, 2).toString()).toBe('PK')
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-07-analytics-en-light.png'), fullPage: true })

  // Policies & retention settings.
  await page.goto('/links/policies')
  await expect(page.getByText('Policies & maintenance', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="retention-raw-days"] input').fill('90')
  await page.locator('[data-testid="retention-aggregate-months"] input').fill('24')
  await page.locator('[data-testid="retention-save"]').click()
  await expect(page.getByText('Saved', { exact: true }).first()).toBeVisible()
  await page.locator('[data-testid="retention-run"]').click()
  await expect(page.getByText('Retention run completed', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-08-policies-en-light.png'), fullPage: true })

  // Locale / RTL / theme / responsive checks across L2 pages.
  for (const [language, theme] of [['fa', 'light'], ['fa', 'dark'], ['en', 'light'], ['en', 'dark']] as const) {
    await setUiPreferences(context, language, theme)
    await page.goto('/links/qr')
    await expect(page.locator('html')).toHaveAttribute('lang', language)
    await expect(page.locator('html')).toHaveAttribute('dir', language === 'fa' ? 'rtl' : 'ltr')
    await page.waitForTimeout(300)
    const dark = await page.evaluate(() => !!document.querySelector('.v-application.v-theme--dark') || document.documentElement.classList.contains('v-theme--dark'))
    expect(dark, `theme ${theme}`).toBe(theme === 'dark')
    await page.screenshot({ path: path.join(artifacts, 'screenshots', `l2-qr-${language}-${theme}.png`), fullPage: true })
  }
  await setUiPreferences(context, 'en', 'light')
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/links/qr')
  const overflow = await page.evaluate(() => {
    const main = document.querySelector('main') as HTMLElement | null
    const card = document.querySelector('.v-card') as HTMLElement | null
    return {
      main: main ? main.scrollWidth - main.clientWidth : 0,
      card: card ? card.scrollWidth - card.clientWidth : 0,
    }
  })
  expect(overflow.main, JSON.stringify(overflow)).toBeLessThan(20)
  expect(overflow.card, JSON.stringify(overflow)).toBeLessThan(20)
  await page.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-qr-mobile-en-light.png'), fullPage: true })
  await page.setViewportSize({ width: 1280, height: 800 })
  await context.close()

  // Permission-aware UI for viewer.
  const viewerContext = await browser.newContext({ baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173' })
  await setUiPreferences(viewerContext, 'en', 'light')
  const viewerPage = await viewerContext.newPage()
  attachDiagnostics(viewerPage)
  await loginThroughUi(viewerPage, 'viewer@tara.local', 'Viewer123!')
  await viewerPage.getByText('Link management', { exact: true }).first().click()
  await expect(viewerPage.getByText('Link dashboard', { exact: true }).first()).toBeVisible()
  for (const label of ['QR designer', 'Link security', 'Bulk & import', 'Job history', 'Moderation', 'Policies & maintenance'])
    await expect(viewerPage.getByText(label, { exact: true })).toHaveCount(0)
  await viewerPage.goto('/links/qr')
  await expect(viewerPage.locator('.v-alert').filter({ hasText: /permission|disabled/i }).first()).toBeVisible()
  await expect(viewerPage.locator('[data-testid="qr-download"]')).toHaveCount(0)
  await viewerPage.goto('/links/analytics')
  await expect(viewerPage.getByRole('button', { name: 'Export CSV' })).toHaveCount(0)
  await viewerPage.screenshot({ path: path.join(artifacts, 'screenshots', 'l2-09-viewer-analytics-en-light.png'), fullPage: true })
  await viewerContext.close()
})

test.afterAll(() => {
  expect(pageErrors, `page errors:\n${pageErrors.join('\n')}`).toEqual([])
  expect(serverErrors, `server errors:\n${serverErrors.join('\n')}`).toEqual([])
  const unexpectedConsole = consoleErrors.filter(e =>
    !e.includes('favicon')
    && !e.includes('Download the Vue Devtools')
    && !e.includes('status of 403')
    && !e.includes('status of 404')
    && !e.includes('status of 410'),
  )
  expect(unexpectedConsole, `console errors:\n${unexpectedConsole.join('\n')}`).toEqual([])
  expect(failedRequests, `failed requests:\n${failedRequests.join('\n')}`).toEqual([])
})
