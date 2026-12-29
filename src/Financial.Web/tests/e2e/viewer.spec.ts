import type { Page } from '@playwright/test'
import { API_PATH, expect, test } from './fixtures'
import { headersOf, VIEWER } from './people'

const DESKTOP = { width: 1280, height: 800 }
const PHONE = { width: 390, height: 844 }
const SEARCH_PATH = /\/accounts\/[^/]+\/transactions\/search$/
const SAVE_CONTROL = /^(new|add|edit|delete|move|save|reset|suggest|transfer|pay|settle|adjust|apply|confirm|unmark|set the|manage|recalculate|use|status:)\b/i

const MENU = {
  Investments: ['Dashboard', 'Active investments', 'Historic investments', 'Shares dividend check', 'Read assets current values', 'Tax'],
  CashFlow: ['Accounts', 'Reports', 'Mensais', 'Investment snapshots'],
  Settings: ['Appearance'],
}
const PAGE_WITH_READING_ACTIONS = 'Tax'
const ACCOUNTS = ['Barclays', 'Reserva', 'Amex', 'Mãe', 'Chase Save']

test.describe.configure({ mode: 'parallel' })
test.use({ extraHTTPHeaders: headersOf(VIEWER), viewport: DESKTOP })

async function expectNothingToSave(page: Page, hasReadingActions = false) {
  await expect(page.getByText('Loading…')).toHaveCount(0)
  await expect(page.locator('main').getByRole('button', { name: SAVE_CONTROL })).toHaveCount(0)
  if (!hasReadingActions) await expect(page.getByRole('columnheader', { name: 'Actions' })).toHaveCount(0)
}

async function expectLabelOnBothWidths(page: Page) {
  const label = page.getByText('Read only', { exact: true })
  await expect(label).toBeInViewport({ ratio: 1 })
  await page.setViewportSize(PHONE)
  await expect(label).toBeInViewport({ ratio: 1 })
  await page.setViewportSize(DESKTOP)
}

async function checkEveryTab(page: Page) {
  const tabs = page.getByRole('main').getByRole('tab')
  for (let index = 0; index < (await tabs.count()); index += 1) {
    await tabs.nth(index).click()
    await expectNothingToSave(page)
  }
}

test('@smoke [AC P79-F03-read-only-screens-02] [AC P79-F03-read-only-screens-04] [AC P79-CF-cross-feature-02] a viewer opens every page of the menu and can save nothing', async ({ page, request }) => {
  const otherThanReads: string[] = []
  page.on('request', (sent) => {
    if (sent.method() !== 'GET' && !SEARCH_PATH.test(new URL(sent.url()).pathname)) otherThanReads.push(`${sent.method()} ${sent.url()}`)
  })
  await page.goto('/investments/dashboard')
  const menu = page.getByRole('navigation', { name: 'Main' })
  await expect(menu.getByRole('button', { name: 'Admin' })).toHaveCount(0)

  for (const [category, pages] of Object.entries(MENU)) {
    for (const name of pages) {
      await menu.getByRole('button', { name: category }).click()
      await menu.getByRole('link', { name, exact: true }).click()
      await expect(page.getByRole('navigation', { name: 'Breadcrumb' })).toContainText(name)
      await expectNothingToSave(page, name === PAGE_WITH_READING_ACTIONS)
      await expectLabelOnBothWidths(page)
      await checkEveryTab(page)
    }
  }

  const access = await request.get(`${API_PATH}/access`)
  expect(await access.json()).toMatchObject({ email: VIEWER, canSave: false })
  const save = await request.post(`${API_PATH}/categories`, { data: { name: 'Saved by a viewer' } })
  expect(save.status()).toBe(403)
  expect(otherThanReads).toEqual([])
})

test('@smoke [AC P79-F03-read-only-screens-02] [AC P79-F03-read-only-screens-03] a viewer reads every account and a holding, and can save nothing', async ({ page }) => {
  for (const name of ACCOUNTS) {
    await page.goto('/cashflow/accounts')
    await page.getByRole('link', { name, exact: true }).click()
    await expect(page.getByRole('heading', { level: 1, name })).toBeVisible()
    await expectNothingToSave(page)
    await checkEveryTab(page)
  }

  await page.goto('/investments/active-investments')
  await page.getByRole('treeitem', { name: /XPI/ }).click()
  await page.getByRole('treeitem', { name: /Default/ }).click()
  await page.getByRole('treeitem', { name: /BCIA11/ }).click()
  await expect(page.getByText('TESTISIN')).toBeVisible()
  await checkEveryTab(page)
})

test('[AC P79-F03-read-only-screens-05] a viewer who opens an Admin address sees why it is not shown', async ({ page }) => {
  await page.goto('/admin/cashflow/categories')

  await expect(page.getByRole('heading', { name: 'This page is only for changing data.' })).toBeVisible()
  await page.getByRole('link', { name: 'Go to the dashboard' }).click()
  await expect(page).toHaveURL(/\/investments\/dashboard$/)
})
