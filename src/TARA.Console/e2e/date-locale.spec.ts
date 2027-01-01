import { expect, test, type BrowserContext, type Page } from '@playwright/test'

async function setLanguage(context: BrowserContext, language: 'fa' | 'en') {
  await context.addCookies([
    { name: 'TARA-language', value: language, domain: '127.0.0.1', path: '/' },
  ])
}

async function login(page: Page) {
  await page.goto('/login')
  await page.locator('input[placeholder="admin@tara.local"]').fill('admin@tara.local')
  await page.locator('input[type="password"]').fill('Admin123!')
  await page.locator('button[type="submit"]').click()
  await expect(page).not.toHaveURL(/\/login/, { timeout: 60_000 })
}

test('date picker and displayed dates follow the selected language calendar', async ({ browser }) => {
  const context = await browser.newContext()
  await setLanguage(context, 'en')
  const page = await context.newPage()
  await login(page)
  await page.goto('/links/create')

  const field = page.locator('[data-testid="link-valid-until"] input')
  await expect(field).toBeVisible()
  await field.fill('2026-12-30T14:05')
  await expect(field).toHaveValue('2026-12-30 14:05')

  await field.click()
  const menu = page.locator('.tara-date-picker__menu')
  await expect(menu).toBeVisible()
  await expect(menu).toContainText('December 2026')
  await menu.locator('.tara-date-picker__day:not(.is-outside)').filter({ hasText: /^31$/ }).click()
  await expect(field).toHaveValue('2026-12-31 14:05')

  await page.getByRole('button', { name: 'Select language' }).click()
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click()
  await expect(page.locator('html')).toHaveAttribute('lang', 'fa')
  await expect(field).toHaveValue('۱۴۰۵/۱۰/۱۰ ۱۴:۰۵')

  await field.click()
  await expect(menu).toBeVisible()
  await expect(menu).toContainText('دی ۱۴۰۵')
  await menu.locator('.tara-date-picker__day:not(.is-outside)').filter({ hasText: /^۱۵$/ }).click()
  await expect(field).toHaveValue('۱۴۰۵/۱۰/۱۵ ۱۴:۰۵')
  await context.close()
})
