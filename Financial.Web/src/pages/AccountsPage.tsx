import { useState, type ReactNode } from 'react'
import { Badge, Field, Input, MessageBar, MessageBarBody, Tab, Text } from '@fluentui/react-components'
import { useLocation } from 'react-router-dom'
import type { AccountGroupMemberDto, AccountNextStatementDto, AccountTemplateGroupDto, MonthTransactionDto } from '../api/types'
import AccountsSummaryTab from '../components/AccountsSummaryTab'
import ErrorState from '../components/ErrorState'
import IncomeTab from '../components/IncomeTab'
import LoadingState from '../components/LoadingState'
import MonthTransactionsGrid from '../components/MonthTransactionsGrid'
import PageTabList from '../components/PageTabList'
import TitheTab from '../components/TitheTab'
import TruncatedText from '../components/TruncatedText'
import TotalsGrid, { type ColumnTotalsRow } from '../components/TotalsGrid'
import { ACCOUNTS_LOAD_ERROR, useAccountTemplateGroups } from '../hooks/useAccountTemplateGroups'
import { useMonthTransactions } from '../hooks/useMonthTransactions'
import { useOverviewAddress } from '../hooks/useOverviewAddress'
import { useTabPanel } from '../hooks/useTabPanel'
import { type AccountGridColumns, type AccountTemplateGrid, accountTemplateGrid } from '../utils/accountTemplateLabel'
import { formatLongMonthYear, formatMonthInputValue, formatMonthYear, formatN2, formatPercentN2 } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import { formatLabelledBalance, formatOwedOrCredit } from '../utils/owedBalance'
import { settlementBalanceText, settlementCounterparty } from '../utils/settlementBalance'
import MissingValue from '../components/MissingValue'
import './AccountsOverview.css'
import './AccountsPage.css'

function nameColumn(renderName: (row: AccountGroupMemberDto) => ReactNode) {
  return {
    key: 'name',
    header: 'Account',
    render: (row: AccountGroupMemberDto) => (
      <span className="accounts-page__name">
        {renderName(row)}
        {!row.isActive && (
          <Badge className="accounts-page__inactive" appearance="outline" color="informative">
            Inactive
          </Badge>
        )}
      </span>
    ),
    sortAccessor: (row: AccountGroupMemberDto) => row.name,
  }
}

const currencyColumn = {
  key: 'currency',
  header: 'Currency',
  render: (row: AccountGroupMemberDto) => row.currency,
  sortAccessor: (row: AccountGroupMemberDto) => row.currency,
}

const balanceColumn = {
  key: 'balance',
  header: 'Balance',
  numeric: true,
  render: (row: AccountGroupMemberDto) => formatLabelledBalance(row.balance, row.balanceIsOwed),
  sortAccessor: (row: AccountGroupMemberDto) => row.balance,
}

const roundUpColumn = {
  key: 'roundUp',
  header: 'Round-up',
  numeric: true,
  render: (row: AccountGroupMemberDto) => orMissing(row.roundUpTotal, formatN2, 'None'),
  sortAccessor: (row: AccountGroupMemberDto) => row.roundUpTotal,
}

const cashbackColumn = {
  key: 'cashback',
  header: 'Cashback',
  numeric: true,
  render: (row: AccountGroupMemberDto) => orMissing(row.cashbackTotal, formatN2, 'None'),
  sortAccessor: (row: AccountGroupMemberDto) => row.cashbackTotal,
}

const annualRateColumn = {
  key: 'annualRate',
  header: 'AER',
  numeric: true,
  render: (row: AccountGroupMemberDto) => orMissing(row.annualRatePercent, formatPercentN2, 'No rate'),
  sortAccessor: (row: AccountGroupMemberDto) => row.annualRatePercent,
}

function statementColumn(year: number, month: number) {
  return {
    key: 'statement',
    header: `${formatMonthYear(new Date(year, month - 1, 1))} statement`,
    numeric: true,
    render: (row: AccountGroupMemberDto) =>
      orMissing(row.statement, (statement) => (statement.isPaid ? 'Paid' : formatN2(statement.outstandingTotal)), 'None'),
    sortAccessor: (row: AccountGroupMemberDto) => (row.statement?.isPaid ? null : row.statement?.outstandingTotal),
  }
}

function columnTotalsRows(grid: AccountTemplateGrid, group: AccountTemplateGroupDto): ColumnTotalsRow[] {
  if (!grid.footerLabel) return []
  return group.totals.map(({ currency, total, cashbackTotal, openStatementTotal, nextStatementPotLinkedTotal, potLinkedOwedTotal }) => ({
    label: `${grid.footerLabel} ${currency}`,
    values: {
      balance: formatN2(total),
      cashback: cashbackTotal == null ? undefined : formatN2(cashbackTotal),
      statement: openStatementTotal == null ? undefined : formatN2(openStatementTotal),
      totalOwed: formatOwedOrCredit(total),
      nextStatementPotLinked: nextStatementPotLinkedTotal == null ? undefined : formatN2(nextStatementPotLinkedTotal),
      potLinkedOwed: potLinkedOwedTotal == null ? undefined : formatN2(potLinkedOwedTotal),
    },
  }))
}

function nextStatementMonth({ nextStatement }: AccountGroupMemberDto): Date | null {
  return nextStatement ? new Date(nextStatement.year, nextStatement.month - 1, 1) : null
}

function nextStatementText(row: AccountGroupMemberDto, amount: (nextStatement: AccountNextStatementDto) => number): ReactNode {
  const month = nextStatementMonth(row)
  return month && row.nextStatement ? `${formatMonthYear(month)} · ${formatN2(amount(row.nextStatement))}` : <MissingValue label="None" />
}

const nextStatementColumn = {
  key: 'nextStatement',
  header: 'Next statement',
  render: (row: AccountGroupMemberDto) => nextStatementText(row, (nextStatement) => nextStatement.outstandingTotal),
  sortAccessor: nextStatementMonth,
}

const nextStatementPotLinkedColumn = {
  key: 'nextStatementPotLinked',
  header: 'Next from Pots',
  numeric: true,
  render: (row: AccountGroupMemberDto) => nextStatementText(row, (nextStatement) => nextStatement.potLinkedTotal),
  sortAccessor: (row: AccountGroupMemberDto) => row.nextStatement?.potLinkedTotal,
}

const totalOwedColumn = {
  key: 'totalOwed',
  header: 'Total owed',
  numeric: true,
  render: (row: AccountGroupMemberDto) => orMissing(row.totalOwed, formatOwedOrCredit),
  sortAccessor: (row: AccountGroupMemberDto) => row.totalOwed,
}

const potLinkedOwedColumn = {
  key: 'potLinkedOwed',
  header: 'Owed from Pots',
  numeric: true,
  render: (row: AccountGroupMemberDto) => orMissing(row.potLinkedOwed, formatN2),
  sortAccessor: (row: AccountGroupMemberDto) => row.potLinkedOwed,
}

const settlementBalanceColumn = {
  key: 'balance',
  header: 'Balance',
  render: (row: AccountGroupMemberDto) => settlementBalanceText(settlementCounterparty(row), row.currencyBalances),
  sortAccessor: (row: AccountGroupMemberDto) => row.balance,
}

function gridColumns(columns: AccountGridColumns, renderName: (row: AccountGroupMemberDto) => ReactNode, year: number, month: number) {
  if (columns === 'settlement') return [nameColumn(renderName), settlementBalanceColumn]
  const leading = [nameColumn(renderName), currencyColumn]
  if (columns === 'card') return [
      ...leading,
      statementColumn(year, month),
      nextStatementColumn,
      nextStatementPotLinkedColumn,
      totalOwedColumn,
      potLinkedOwedColumn,
    ]
  if (columns === 'bank') return [...leading, balanceColumn, roundUpColumn, cashbackColumn]
  if (columns === 'savings') return [...leading, balanceColumn, annualRateColumn]
  return [...leading, balanceColumn]
}

function AccountsTab({ year, month }: { year: number; month: number }) {
  const { data: groups, isLoading, error, retry } = useAccountTemplateGroups(year, month)
  const monthInputValue = formatMonthInputValue(year, month)

  return (
    <div className="accounts-page__template-groups">
      {isLoading ? (
        <LoadingState />
      ) : error || !groups ? (
        <ErrorState message={ACCOUNTS_LOAD_ERROR} onRetry={retry} />
      ) : groups.length === 0 ? (
        <Text>No accounts this month.</Text>
      ) : (
        groups.map((group) => {
          const grid = accountTemplateGrid(group.templateName)
          const tabParam = grid.rowLinkTab ? `&tab=${grid.rowLinkTab}` : ''
          const renderName = grid.linksRows
            ? (row: AccountGroupMemberDto) => <TruncatedText text={row.name} to={`/cashflow/accounts/${row.accountId}?month=${monthInputValue}${tabParam}`} />
            : (row: AccountGroupMemberDto) => <TruncatedText text={row.name} />
          return (
            <div key={group.templateName} className="accounts-page__group">
              <Text as="h2" weight="semibold" size={400}>
                {grid.heading}
              </Text>
              <TotalsGrid
                label={grid.heading}
                columns={gridColumns(grid.columns, renderName, year, month)}
                rows={group.members}
                rowKey={(row) => row.accountId}
                emptyMessage="No accounts this month."
                columnTotals={columnTotalsRows(grid, group)}
              />
            </div>
          )
        })
      )}
    </div>
  )
}

const NO_ROWS: MonthTransactionDto[] = []

function AllTransactionsTab({ year, month }: { year: number; month: number }) {
  const { data, isLoading, error, retry, refresh } = useMonthTransactions(year, month)
  return (
    <MonthTransactionsGrid
      year={year}
      month={month}
      rows={data ?? NO_ROWS}
      isLoading={isLoading}
      error={error}
      onRetry={retry}
      onDeleted={() => void refresh()}
    />
  )
}

const OVERVIEW_TABS = [
  { id: 'accounts', label: 'Accounts' },
  { id: 'summary', label: 'Summary' },
  { id: 'income', label: 'Income' },
  { id: 'tithe', label: 'Tithe' },
  { id: 'transactions', label: 'All transactions' },
] as const

type OverviewTabId = (typeof OVERVIEW_TABS)[number]['id']

const OVERVIEW_TAB_IDS = OVERVIEW_TABS.map((tab) => tab.id) as [OverviewTabId, ...OverviewTabId[]]

export default function AccountsPage() {
  const { year, month, monthInputValue, setMonthInputValue, tab, setTab } = useOverviewAddress(OVERVIEW_TAB_IDS)
  const tabPanel = useTabPanel(tab)
  const { state } = useLocation()
  const showMovedNotice = (state as { movedNotice?: boolean } | null)?.movedNotice === true
  const monthKey = `${year}-${month}`
  const [expandedCategoryIds, setExpandedCategoryIds] = useState<ReadonlySet<string>>(new Set())

  const toggleCategory = (categoryId: string) =>
    setExpandedCategoryIds((current) => {
      const next = new Set(current)
      if (!next.delete(categoryId)) next.add(categoryId)
      return next
    })

  return (
    <div className="accounts-page">
      <Text as="h1" size={600} weight="semibold">
        Accounts
      </Text>
      {showMovedNotice && (
        <MessageBar role="status" intent="info">
          <MessageBarBody>That page moved to the account screen.</MessageBarBody>
        </MessageBar>
      )}
      <div className="monthly-page__header">
        <Field label="Month">
          <Input type="month" value={monthInputValue} onChange={(_event, data) => setMonthInputValue(data.value)} />
        </Field>
        {tab === 'accounts' && <Text className="monthly-page__header-note">Balances at end of {formatLongMonthYear(year, month)}</Text>}
      </div>

      <PageTabList aria-label="Accounts views" selectedValue={tab} onTabSelect={(_event, data) => setTab(data.value as OverviewTabId)}>
        {OVERVIEW_TABS.map(({ id, label }) => (
          <Tab key={id} value={id} {...tabPanel.tabProps(id)}>
            {label}
          </Tab>
        ))}
      </PageTabList>

      <div className={tab === 'accounts' ? 'accounts-page__groups' : 'monthly-page__panel'} {...tabPanel.panelProps}>
        {tab === 'accounts' && <AccountsTab key={monthKey} year={year} month={month} />}
        {tab === 'summary' && (
          <AccountsSummaryTab
            key={monthKey}
            year={year}
            month={month}
            expandedCategoryIds={expandedCategoryIds}
            onToggleCategory={toggleCategory}
          />
        )}
        {tab === 'income' && (
          <div className="monthly-page__content">
            <IncomeTab key={monthKey} year={year} month={month} />
          </div>
        )}
        {tab === 'tithe' && <TitheTab key={year} year={year} month={month} onSelectMonth={setMonthInputValue} />}
        {tab === 'transactions' && (
          <div className="monthly-page__content">
            <AllTransactionsTab key={monthKey} year={year} month={month} />
          </div>
        )}
      </div>
    </div>
  )
}
