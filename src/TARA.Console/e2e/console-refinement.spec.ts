import { expect, test, type BrowserContext, type Page } from '@playwright/test'

async function setUiPreferences(context: BrowserContext, language: 'fa' | 'en', theme: 'light' | 'dark') {
  await context.addCookies([
    { name: 'TARA-language', value: language, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-theme', value: theme, domain: '127.0.0.1', path: '/' },
    { name: 'TARA-color-scheme', value: theme, domain: '127.0.0.1', path: '/' },
  ])
}

async function loginThroughUi(page: Page, username = 'admin@tara.local', password = 'Admin123!') {
  await page.goto('/login')
  await page.locator('input[placeholder="admin@tara.local"]').fill(username)
  await page.locator('input[type="password"]').fill(password)
  await page.locator('button[type="submit"]').click()
}

function contrastScript() {
  const parse = (value: string) => {
    const m = value.match(/\d+(\.\d+)?/g)
    if (!m || m.length < 3) return null
    return m.slice(0, 3).map(Number)
  }
  const lum = (rgb: number[]) => {
    const a = rgb.map((v) => {
      const s = v / 255
      return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4
    })
    return 0.2126 * a[0] + 0.7152 * a[1] + 0.0722 * a[2]
  }
  const ratio = (a: number[], b: number[]) => {
    const l1 = lum(a)
    const l2 = lum(b)
    return (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05)
  }
  const btn = [...document.querySelectorAll('.v-btn')].find((el) => {
    const bg = getComputedStyle(el).backgroundColor
    return /^rgb\(/.test(bg) && !/^rgba\(/.test(bg)
  }) as HTMLElement | undefined
  const card = document.querySelector('.v-card')
  const tableHead = document.querySelector('.v-table thead th')
  const theme = document.documentElement.dataset.theme
  const result: Record<string, unknown> = { theme }
  if (btn) {
    const s = getComputedStyle(btn)
    const fg = parse(s.color)
    const bg = parse(s.backgroundColor)
    result.buttonText = btn.textContent?.trim().slice(0, 60)
    result.buttonClass = btn.className
    result.buttonColor = s.color
    result.buttonBackground = s.backgroundColor
    if (fg && bg) result.buttonContrast = Number(ratio(fg, bg).toFixed(2))
  }
  if (card) {
    const s = getComputedStyle(card)
    const fg = parse(s.color)
    const bg = parse(s.backgroundColor)
    if (fg && bg) result.cardContrast = Number(ratio(fg, bg).toFixed(2))
  }
  if (tableHead) {
    const s = getComputedStyle(tableHead)
    result.tableHeadBackground = s.backgroundColor
  }
  return result
}

test.describe.configure({ mode: 'serial' })

test('theme, language, accessible login and loader handoff work end to end', async ({ browser }) => {
  const context = await browser.newContext()
  await setUiPreferences(context, 'en', 'dark')
  const page = await context.newPage()
  const consoleErrors: string[] = []
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()) })
  await page.goto('/login')

  // Stored dark theme must be applied before Vite mounts and persist in document signals.
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
  await expect(page.locator('.v-application')).toHaveClass(/v-theme--dark/)
  const loaderKeys = await page.evaluate(() => ({
    bg: localStorage.getItem('TARA-initial-loader-bg'),
    legacy: localStorage.getItem('materialize-initial-loader-bg'),
  }))
  expect(loaderKeys.bg).toBeTruthy()
  expect(loaderKeys.legacy).toBeNull()

  // Login accessibility: password visibility control has an accessible name and toggles type.
  const passwordToggle = page.getByRole('button', { name: 'Show password' })
  await expect(passwordToggle).toBeVisible()
  await passwordToggle.click()
  await expect(page.locator('input[name="password"]')).toHaveAttribute('type', 'text')
  await page.getByRole('button', { name: 'Hide password' }).click()
  await expect(page.locator('input[name="password"]')).toHaveAttribute('type', 'password')

  // Friendly 401 message (no stack trace / technical detail).
  await page.locator('input[placeholder="admin@tara.local"]').fill('admin@tara.local')
  await page.locator('input[name="password"]').fill('wrong-password')
  await page.locator('button[type="submit"]').click()
  await expect(page.getByRole('alert')).toContainText('Incorrect username or password.')

  await page.locator('input[name="password"]').fill('Admin123!')
  await page.locator('button[type="submit"]').click()
  await expect(page).not.toHaveURL(/\/login/, { timeout: 60_000 })
  await expect(page.locator('.v-application')).toHaveClass(/v-theme--dark/)

  // Theme switch through accessible control.
  await page.getByRole('button', { name: 'Change theme' }).click()
  await page.getByRole('menuitemradio', { name: 'Light' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'light')
  await expect(page.locator('.v-application')).toHaveClass(/v-theme--light/)
  const lightContrast = await page.evaluate(contrastScript) as Record<string, number>
  expect(lightContrast.buttonContrast).toBeGreaterThanOrEqual(4.5)

  await page.getByRole('button', { name: 'Change theme' }).click()
  await page.getByRole('menuitemradio', { name: 'Dark' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
  await page.goto('/links/list')
  await expect(page.locator('.v-application')).toHaveClass(/v-theme--dark/)
  await expect(page.locator('[data-testid="link-search"] input')).toBeVisible()
  const darkContrast = await page.evaluate(contrastScript) as Record<string, unknown>
  if (typeof darkContrast.buttonContrast === 'number')
    expect(darkContrast.buttonContrast, JSON.stringify(darkContrast)).toBeGreaterThanOrEqual(4.5)
  if (typeof darkContrast.cardContrast === 'number')
    expect(darkContrast.cardContrast, JSON.stringify(darkContrast)).toBeGreaterThanOrEqual(7)

  // Language switch through accessible control and persisted direction.
  await page.getByRole('button', { name: 'Select language' }).click()
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click()
  await expect(page.locator('html')).toHaveAttribute('lang', 'fa')
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl')
  await expect(page.locator('.v-application')).toHaveClass(/v-theme--dark/)

  // No unexpected console errors during the scenario (the 401 from the deliberate invalid login is expected).
  expect(consoleErrors.filter(e => !e.includes('Download the Vue Devtools') && !e.includes('favicon') && !e.includes('401 (Unauthorized)'))).toEqual([])
  await context.close()
})

test('breadcrumbs are localized, command palette navigates, and mobile layout has no page overflow', async ({ browser }) => {
  const context = await browser.newContext()
  await setUiPreferences(context, 'en', 'light')
  const page = await context.newPage()
  const consoleErrors: string[] = []
  page.on('console', msg => { if (msg.type() === 'error') consoleErrors.push(msg.text()) })
  await loginThroughUi(page)
  await expect(page).not.toHaveURL(/\/login/, { timeout: 60_000 })

  // Link routes show localized breadcrumb labels instead of raw route names.
  await page.goto('/links/qr')
  await expect(page.locator('.tara-breadcrumb-nav')).toContainText('QR designer')
  await expect(page.locator('.tara-breadcrumb-nav')).not.toContainText('links-qr')

  // Command palette opens with Ctrl+K and navigates with keyboard.
  await page.keyboard.press('Control+k')
  await expect(page.getByText('Quick page search', { exact: true })).toBeVisible()
  const paletteInput = page.locator('[data-testid="command-palette-input"] input')
  await expect(paletteInput).toBeFocused()
  await paletteInput.fill('Create new link')
  await expect(page.getByRole('option', { name: /Create new link/ })).toBeVisible()
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/links\/create$/)

  // List usability: result summary, clear filters action and mobile overflow guard.
  await page.goto('/links/list')
  await expect(page.getByText(/Showing \d+–\d+ of \d+/)).toBeVisible()
  const search = page.locator('[data-testid="link-search"] input')
  await search.fill('zz-no-match-zz')
  await expect(page.getByRole('button', { name: 'Clear filters' })).toBeVisible()
  await page.getByRole('button', { name: 'Clear filters' }).click()
  await expect(search).toHaveValue('')

  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/links/list')
  await expect(page.locator('[data-testid="link-search"] input')).toBeVisible()
  const overflow = await page.evaluate(() => ({
    doc: document.documentElement.scrollWidth - window.innerWidth,
    main: (() => {
      const el = document.querySelector('main') as HTMLElement | null
      return el ? el.scrollWidth - el.clientWidth : 0
    })(),
    card: (() => {
      const el = document.querySelector('.v-card') as HTMLElement | null
      return el ? el.scrollWidth - el.clientWidth : 0
    })(),
  }))
  expect(overflow.doc, JSON.stringify(overflow)).toBeLessThanOrEqual(1)
  expect(overflow.main, JSON.stringify(overflow)).toBeLessThan(20)
  expect(overflow.card, JSON.stringify(overflow)).toBeLessThan(20)

  await page.setViewportSize({ width: 1280, height: 800 })
  expect(consoleErrors.filter(e => !e.includes('Download the Vue Devtools') && !e.includes('favicon'))).toEqual([])
  await context.close()
})
