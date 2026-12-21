import type { Locator, Page } from '@playwright/test'
import { expect, test } from './fixtures'

const OCTOBER = '2026-10'
const SEPTEMBER = '2026-09'

async function openFromSideMenu(page: Page, name: string, shown: Locator) {
  const sideMenu = page.getByRole('navigation', { name: 'Main' })
  await sideMenu.getByRole('button', { name: 'CashFlow' }).click()
  await sideMenu.getByRole('link', { name, exact: true }).click()
  await expect(shown).toBeVisible()
}

function accountsHeading(page: Page) {
  return page.getByRole('heading', { level: 1, name: 'Accounts' })
}

async function openAccount(page: Page, name: string) {
  await page.getByRole('link', { name, exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible()
}

test('[AC P71-F03-remembered-cashflow-month-01] [AC P71-F03-remembered-cashflow-month-02] [AC P71-F03-remembered-cashflow-month-03] keeps the picked month across accounts, the side menu and Investment snapshots', async ({ page }) => {
  await page.goto('/cashflow/accounts')
  await openAccount(page, 'Barclays')
  await page.getByLabel('Month').fill(OCTOBER)
  await expect(page).toHaveURL(/month=2026-10/)

  await page.getByRole('combobox', { name: 'Account' }).click()
  await page.getByRole('option', { name: 'Amex' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Amex' })).toBeVisible()
  await expect(page.getByLabel('Month')).toHaveValue(OCTOBER)

  await openFromSideMenu(page, 'Accounts', accountsHeading(page))
  await expect(page).toHaveURL(/month=2026-10/)
  await expect(page.getByLabel('Month')).toHaveValue(OCTOBER)

  await openFromSideMenu(page, 'Investment snapshots', page.getByRole('table', { name: 'Investment snapshots' }))
  await expect(page.getByLabel('Month')).toHaveValue(OCTOBER)
  await page.getByLabel('Month').fill(SEPTEMBER)

  await openFromSideMenu(page, 'Accounts', accountsHeading(page))
  await expect(page).toHaveURL(/month=2026-09/)
})

test('[AC P71-CF-cross-feature-02] a new expense on an account opened from the side menu opens on the remembered CashFlow date', async ({ page, runId }, testInfo) => {
  const description = `e2e-date-${runId}-${testInfo.retry}`
  await page.goto(`/cashflow/accounts?month=${OCTOBER}`)
  await openAccount(page, 'Barclays')
  await page.getByRole('button', { name: 'New expense', exact: true }).click()
  await page.getByLabel(/^Description/).fill(description)
  await page.getByLabel('Value').fill('1.00')
  await page.getByRole('combobox', { name: /^Category/ }).click()
  await page.getByRole('option', { name: 'Extras', exact: true }).click()
  const form = page.getByRole('form', { name: 'New expense' })
  await form.getByLabel('Date').fill('2026-10-20')
  await form.getByRole('button', { name: 'Add expense', exact: true }).click()
  await expect(page.getByRole('cell', { name: description, exact: true })).toBeVisible()

  await openFromSideMenu(page, 'Accounts', accountsHeading(page))
  await openAccount(page, 'Barclays')
  await page.getByRole('button', { name: 'New expense', exact: true }).click()

  await expect(page.getByRole('form', { name: 'New expense' }).getByLabel('Date')).toHaveValue('2026-10-20')
})
