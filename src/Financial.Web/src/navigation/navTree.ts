import { matchRoutes } from 'react-router-dom'

export interface NavDetail {
  label: string
  route: string
}

export interface NavChild {
  id: string
  label: string
  route: string
  detail?: NavDetail
  onlyForChanges?: boolean
}

export interface NavGroup {
  id: string
  label: string
  children: NavChild[]
}

export interface NavCategory {
  id: string
  label: string
  /** Leaves directly under this category. Mutually exclusive with `groups` — a category has one or the other. */
  children: NavChild[]
  /** Sub-groups nested under this category (3-level nav). Only the `admin` category uses this today. */
  groups?: NavGroup[]
  onlyForChanges?: boolean
}

export type NavMatch = 'page' | 'detail' | null

const opensRoute = (pathname: string, route: string) => matchRoutes([{ path: route }], pathname) !== null

export function matchNavChild(pathname: string, child: NavChild): NavMatch {
  if (opensRoute(pathname, child.route)) return 'page'
  return child.detail && opensRoute(pathname, child.detail.route) ? 'detail' : null
}

export const NAV_TREE: NavCategory[] = [
  {
    id: 'investments',
    label: 'Investments',
    children: [
      { id: 'dashboard', label: 'Dashboard', route: '/investments/dashboard' },
      { id: 'active-investments', label: 'Active investments', route: '/investments/active-investments' },
      { id: 'historic-investments', label: 'Historic investments', route: '/investments/historic-investments' },
      { id: 'dividend-check', label: 'Shares dividend check', route: '/investments/dividend-check' },
      { id: 'current-values', label: 'Read assets current values', route: '/investments/current-values' },
      { id: 'tax', label: 'Tax', route: '/investments/tax' },
    ],
  },
  {
    id: 'cashflow',
    label: 'CashFlow',
    children: [
      {
        id: 'accounts',
        label: 'Accounts',
        route: '/cashflow/accounts',
        detail: { label: 'Account', route: '/cashflow/accounts/:accountId' },
      },
      { id: 'annual-summary', label: 'Reports', route: '/cashflow/annual-summary' },
      { id: 'mensais', label: 'Mensais', route: '/cashflow/mensais' },
      { id: 'investment-snapshots', label: 'Investment snapshots', route: '/cashflow/investment-snapshots' },
      { id: 'assets-and-insurance', label: 'Assets and insurance', route: '/cashflow/assets-and-insurance', onlyForChanges: true },
    ],
  },
  {
    id: 'admin',
    label: 'Admin',
    onlyForChanges: true,
    children: [],
    groups: [
      {
        id: 'investment',
        label: 'Investment',
        children: [
          { id: 'assets', label: 'Assets', route: '/admin/investment/assets' },
          { id: 'brokers', label: 'Brokers', route: '/admin/investment/brokers' },
          { id: 'portfolios', label: 'Portfolios', route: '/admin/investment/portfolios' },
        ],
      },
      {
        id: 'cashflow',
        label: 'CashFlow',
        children: [
          { id: 'accounts', label: 'Accounts', route: '/admin/cashflow/accounts' },
          { id: 'asset-lines', label: 'Asset lines', route: '/admin/cashflow/asset-lines' },
          { id: 'categories', label: 'Categories', route: '/admin/cashflow/categories' },
          { id: 'income-sources', label: 'Income sources', route: '/admin/cashflow/income-sources' },
          { id: 'investment-accounts', label: 'Investment accounts', route: '/admin/cashflow/investment-accounts' },
          { id: 'recurring-bills', label: 'Recurring bills', route: '/admin/cashflow/recurring-bills' },
        ],
      },
    ],
  },
  {
    id: 'settings',
    label: 'Settings',
    children: [
      { id: 'appearance', label: 'Appearance', route: '/settings/appearance' },
      { id: 'reporting-currency', label: 'Reporting currency', route: '/settings/reporting-currency', onlyForChanges: true },
      { id: 'tithe', label: 'Tithe', route: '/settings/tithe', onlyForChanges: true },
      { id: 'integrations', label: 'Integrations', route: '/settings/integrations', onlyForChanges: true },
    ],
  },
]

const isForReading = ({ onlyForChanges }: NavCategory | NavChild) => !onlyForChanges

const READING_NAV_TREE: NavCategory[] = NAV_TREE.filter(isForReading).map((category) => ({
  ...category,
  children: category.children.filter(isForReading),
}))

export function navTreeFor(canSave: boolean): NavCategory[] {
  return canSave ? NAV_TREE : READING_NAV_TREE
}

export interface NavLocation {
  trail: string[]
  page: NavChild
  detail?: NavDetail
  onlyForChanges: boolean
}

export function findNavLocation(pathname: string): NavLocation | null {
  for (const category of NAV_TREE) {
    const sections = [
      { trail: [category.label], children: category.children },
      ...(category.groups ?? []).map((group) => ({ trail: [category.label, group.label], children: group.children })),
    ]
    for (const { trail, children } of sections) {
      for (const page of children) {
        const match = matchNavChild(pathname, page)
        if (!match) continue
        const onlyForChanges = !isForReading(category) || !isForReading(page)
        return { trail, page, detail: match === 'detail' ? page.detail : undefined, onlyForChanges }
      }
    }
  }
  return null
}
