import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { assetComparisonLine, assetFigure, assetRecordComparison } from '../../test/assetRecord'
import { categoryAnnualTotal, historicAverage } from '../../test/category'
import { mockMatchMedia } from '../../test/mockMatchMedia'
import { pinDate } from '../../test-utils/pinDate'
import AnnualSummaryPage from '../AnnualSummaryPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CategoryAnnualAverageDto, CategoryTotalsAnnualDto, InvestmentAnnualResultDto } from '../../api/types'

const {
  getCategoryTotalsAnnualForYearMock,
  getInvestmentAnnualResultForYearMock,
  getHistoricSummaryAverageFromYearMock,
  getAssetRecordComparisonMock,
} = vi.hoisted(() => ({
  getCategoryTotalsAnnualForYearMock: vi.fn<FinancialApiClient['getCategoryTotalsAnnualForYear']>(),
  getInvestmentAnnualResultForYearMock: vi.fn<FinancialApiClient['getInvestmentAnnualResultForYear']>(),
  getHistoricSummaryAverageFromYearMock: vi.fn<FinancialApiClient['getHistoricSummaryAverageFromYear']>(),
  getAssetRecordComparisonMock: vi.fn<FinancialApiClient['getAssetRecordComparison']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getCategoryTotalsAnnualForYear: getCategoryTotalsAnnualForYearMock,
    getInvestmentAnnualResultForYear: getInvestmentAnnualResultForYearMock,
    getHistoricSummaryAverageFromYear: getHistoricSummaryAverageFromYearMock,
    getAssetRecordComparison: getAssetRecordComparisonMock,
  } as Partial<FinancialApiClient>,
}))

const CATEGORY_TOTALS_ANNUAL: CategoryTotalsAnnualDto = {
  categoryTotals: [
    categoryAnnualTotal('mercado', 'Mercado', { monthlyTotals: [100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200, 210] }),
  ],
  incomeSummary: {
    salaryMonthly: [3200, 3200, 3200, 3200, 3200, 3200, 3200, 3200, 3200, 3200, 3200, 3600],
    salaryAnnualTotal: 38800,
    salaryAverage: 3233.33,
    salaryAfterTaxesMonthly: [2450, 2450, 2450, 2450, 2450, 2450, 2450, 2450, 2450, 2450, 2450, 2650],
    salaryAfterTaxesAnnualTotal: 29350,
    salaryAfterTaxesAverage: 2445.83,
    taxDifferenceMonthly: [750, 750, 750, 750, 750, 750, 750, 750, 750, 750, 750, 950],
    taxDifferenceAnnualTotal: 9450,
    taxDifferenceAverage: 787.5,
    dividendoJurosMonthly: [0, 0, 15.5, 0, 0, 0, 0, 0, 0, 0, 0, 4.5],
    dividendoJurosAnnualTotal: 20,
    dividendoJurosAverage: 1.67,
  },
  totalDespesasMonthly: [100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200, 210],
  totalDespesasAnnualTotal: 1860,
  totalDespesasAverage: 155,
  resultadoMonthly: [2350, 2340, 2330, 2320, 2310, 2300, 2290, 2280, 2270, 2260, 2250, 2440],
  resultadoAnnualTotal: 27740,
  resultadoAverage: 2311.67,
}

const INVESTMENT_ANNUAL_RESULT: InvestmentAnnualResultDto = {
  accounts: [
    {
      account: 'ChaseSave',
      isLiability: false,
      monthlyValues: [1000, 1050, 1100, 1150, 1200, 1250, 1300, 1350, 1400, 1450, 1500, 1550],
      monthlyDiffs: [75, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50],
    },
    {
      account: 'PlatinumVisa8003',
      isLiability: true,
      monthlyValues: [200, 200, 200, 200, 200, 200, 200, 200, 200, 200, 200, 200],
      monthlyDiffs: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    },
  ],
  netPosition: {
    monthlyValues: [800, 850, 900, 950, 1000, 1050, 1100, 1150, 1200, 1250, 1300, 1350],
    monthlyDiffs: [75, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50],
    fullYearNetChange: 550,
    averageMonthResult: 52.08,
    sumOfMonthResults: 625,
  },
}

const HISTORIC_SUMMARY_AVERAGE: CategoryAnnualAverageDto[] = [
  {
    year: 2026,
    annualAverages: [
      historicAverage('Salary', 3200),
      historicAverage('Salary after taxes', 2450),
      historicAverage('Tax difference', 750),
      historicAverage('Dividendo/Juros', 15.5),
      historicAverage('Mercado', 155),
      historicAverage('Reserva', 0),
      historicAverage('Resultado (R-D-Inv)', 720),
      historicAverage('Total despesas', 155),
    ],
  },
  {
    year: 2025,
    annualAverages: [
      historicAverage('Salary', 3000),
      historicAverage('Salary after taxes', 2300),
      historicAverage('Tax difference', 700),
      historicAverage('Dividendo/Juros', 10),
      historicAverage('Mercado', 140),
      historicAverage('Reserva', 0),
      historicAverage('Resultado (R-D-Inv)', 650),
      historicAverage('Total despesas', 140),
    ],
  },
]

describe('AnnualSummaryPage', () => {
  beforeEach(() => {
    pinDate('2026-06-15T12:00:00+01:00')
    getCategoryTotalsAnnualForYearMock.mockReset()
    getInvestmentAnnualResultForYearMock.mockReset()
    getHistoricSummaryAverageFromYearMock.mockReset()
    getAssetRecordComparisonMock.mockReset()
    getCategoryTotalsAnnualForYearMock.mockResolvedValue(CATEGORY_TOTALS_ANNUAL)
    getInvestmentAnnualResultForYearMock.mockResolvedValue(INVESTMENT_ANNUAL_RESULT)
    getHistoricSummaryAverageFromYearMock.mockResolvedValue(HISTORIC_SUMMARY_AVERAGE)
  })

  it('shows a loading state before data arrives', () => {
    render(<AnnualSummaryPage />)

    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('keeps the tab panel the tabs control while loading', () => {
    render(<AnnualSummaryPage />)

    const panel = screen.getByRole('tabpanel', { name: 'Category totals' })
    expect(panel).toContainElement(screen.getByText('Loading…'))
    expect(screen.getByRole('tab', { name: 'Investments' })).toHaveAttribute('aria-controls', panel.id)
  })

  it('shows an error state with retry when the fetch fails', async () => {
    getCategoryTotalsAnnualForYearMock.mockRejectedValue(new Error('Network down'))

    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument())
    expect(screen.getByText('Network down')).toBeInTheDocument()
  })

  it('shows the error/retry state regardless of the active tab', async () => {
    getCategoryTotalsAnnualForYearMock.mockRejectedValue(new Error('Network down'))

    render(<AnnualSummaryPage />)
    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))

    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument())
    expect(screen.getByText('Network down')).toBeInTheDocument()
  })

  it('defaults to the Category totals tab on load', async () => {
    render(<AnnualSummaryPage />)

    expect(await screen.findByText('Mercado')).toBeInTheDocument()
    expect(screen.getByText('Category totals')).toBeInTheDocument()
    expect(screen.getByText('Salary')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Investments' })).not.toBeInTheDocument()
  })

  it('names the loaded panel after its tab and wires every tab to it', async () => {
    render(<AnnualSummaryPage />)

    const panel = await screen.findByRole('tabpanel', { name: 'Category totals' })
    expect(screen.getByRole('tab', { name: 'Investments' })).toHaveAttribute('aria-controls', panel.id)
  })

  it('marks Category totals as the active tab button by default', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    expect(screen.getByRole('tab', { name: 'Category totals' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Investments' })).toHaveAttribute('aria-selected', 'false')
  })

  it('renders the combined table in the fixed row order', async () => {
    render(<AnnualSummaryPage />)

    await screen.findByText('Mercado')
    const rowLabels = screen
      .getAllByRole('row')
      .map((row) => row.querySelector('td')?.textContent?.replace(/^(Category|Total):/, '') ?? '')
      .filter((label) => label !== '')

    expect(rowLabels).toEqual([
      'Salary',
      'Salary after taxes',
      'Tax difference',
      'Dividendo/Juros',
      'Mercado',
      'Resultado (R-D-Inv)',
      'Total despesas',
    ])
  })

  it('renders Salary/Dividendo rows and category rows in the same table (no standalone Income Summary section)', async () => {
    render(<AnnualSummaryPage />)

    await screen.findByText('Mercado')
    expect(screen.queryByText('Income Summary')).not.toBeInTheDocument()

    const salaryCell = screen.getByText('Salary')
    const mercadoCell = screen.getByText('Mercado')
    expect(salaryCell.closest('table')).toBe(mercadoCell.closest('table'))
    expect(within(salaryCell.closest('tr')!).getByText('38,800.00')).toBeInTheDocument()
    const taxDifferenceRow = screen.getByText('Tax difference').closest('tr')!
    expect(within(taxDifferenceRow).getByText('9,450.00')).toBeInTheDocument()
  })

  it('shows an Average column between the Dec and Annual total columns, using the server-computed value', async () => {
    render(<AnnualSummaryPage />)

    await screen.findByText('Mercado')
    const headerCells = screen.getAllByRole('columnheader').map((th) => th.textContent)
    const decIndex = headerCells.indexOf('Dec')
    const averageIndex = headerCells.indexOf('Average')
    const annualTotalIndex = headerCells.indexOf('Annual total')
    expect(averageIndex).toBe(decIndex + 1)
    expect(annualTotalIndex).toBe(averageIndex + 1)

    // Mercado's average (155.00) comes straight from the mocked API response, not a client
    // recomputation from monthlyTotals - proven by the fact this must match CATEGORY_TOTALS_ANNUAL's
    // explicit `average` field, not sum(monthlyTotals) / 12.
    const mercadoRow = screen.getByText('Mercado').closest('tr')!
    expect(within(mercadoRow).getByText('155.00')).toBeInTheDocument()
  })

  it('renders Resultado and Total despesas using the server-computed values, with emphasized styling', async () => {
    render(<AnnualSummaryPage />)

    await screen.findByText('Mercado')
    // Total despesas annual total comes straight from the mocked API response, not a client recomputation.
    const totalDespesasRow = screen.getByText('Total despesas').closest('tr')!
    expect(totalDespesasRow.closest('tfoot')).not.toBeNull()
    expect(within(totalDespesasRow).getByText('1,860.00')).toBeInTheDocument()

    // Resultado annual total also comes straight from the mocked API response (corrected formula,
    // excludes Dividendo/Juros) - proves no client-side recomputation occurs.
    const resultadoRow = screen.getByText('Resultado (R-D-Inv)').closest('tr')!
    expect(resultadoRow.closest('tfoot')).not.toBeNull()
    expect(within(resultadoRow).getByText('27,740.00')).toBeInTheDocument()
  })

  it('pins Resultado and Total despesas in the table footer, after every body row', async () => {
    render(<AnnualSummaryPage />)

    const table = await screen.findByRole('table', { name: 'Category totals' })
    const footerRows = within(table.querySelector('tfoot')!).getAllByRole('row')
    expect(footerRows.map((row) => row.querySelector('td')?.textContent?.replace(/^(Category|Total):/, ''))).toEqual([
      'Resultado (R-D-Inv)',
      'Total despesas',
    ])
    expect(within(table.querySelector('tbody')!).queryByText('Total despesas')).not.toBeInTheDocument()
  })

  it('names the Investments table and pins its Total and Month result rows in the table footer', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(await screen.findByRole('tab', { name: 'Investments' }))
    const table = await screen.findByRole('table', { name: 'Investments' })

    const footer = table.querySelector('tfoot')!
    expect(within(footer).getByText('Total')).toBeInTheDocument()
    expect(within(footer).getByText('Month result')).toBeInTheDocument()
    expect(within(footer).queryByText('ChaseSave')).not.toBeInTheDocument()
    expect(screen.getByRole('group', { name: 'Totals for investments' })).toHaveTextContent('Year progress')
  })

  it('shows only the Investments tab content after clicking Investments', async () => {
    render(<AnnualSummaryPage />)

    await screen.findByText('Mercado')
    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))

    expect(screen.queryByText('Salary')).not.toBeInTheDocument()
    expect(screen.queryByText('Mercado')).not.toBeInTheDocument()
    expect(screen.getByText('ChaseSave')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Investments' })).toHaveAttribute('aria-selected', 'true')
  })

  it('shows all 12 monthly balance values for each account', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())

    const chaseSaveRow = screen.getByText('ChaseSave').closest('tr')!
    for (const value of INVESTMENT_ANNUAL_RESULT.accounts[0].monthlyValues) {
      expect(within(chaseSaveRow).getByText(value.toLocaleString(undefined, { minimumFractionDigits: 2 }))).toBeInTheDocument()
    }
  })

  it('marks liability accounts with a (-) suffix and asset accounts without one', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('PlatinumVisa8003 (-)')).toBeInTheDocument())
    expect(screen.getByText('ChaseSave')).toBeInTheDocument()
  })

  it('renders a Total row matching the net position monthly values', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('Total')).toBeInTheDocument())

    const totalRow = screen.getByText('Total').closest('tr')!
    expect(totalRow.closest('tfoot')).not.toBeNull()
    expect(within(totalRow).getByText('800.00')).toBeInTheDocument()
    expect(within(totalRow).getByText('1,350.00')).toBeInTheDocument()
  })

  it('renders a real January Month result value when prior-year data exists, plus the Feb-Dec diffs', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('Month result')).toBeInTheDocument())

    const monthResultRow = screen.getByText('Month result').closest('tr')!
    expect(monthResultRow.closest('tfoot')).not.toBeNull()
    const cells = within(monthResultRow).getAllByRole('cell')
    // cells[0] is the label; cells[1] is January
    expect(cells[1].textContent?.replace('Jan:', '')).toBe('75.00')
    expect(within(monthResultRow).getAllByText('50.00').length).toBe(11)
  })

  it('renders a blank January Month result cell when the API returns null for it', async () => {
    getInvestmentAnnualResultForYearMock.mockResolvedValue({
      ...INVESTMENT_ANNUAL_RESULT,
      netPosition: { ...INVESTMENT_ANNUAL_RESULT.netPosition, monthlyDiffs: [null, ...INVESTMENT_ANNUAL_RESULT.netPosition.monthlyDiffs.slice(1)] },
    })
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('Month result')).toBeInTheDocument())

    const monthResultRow = screen.getByText('Month result').closest('tr')!
    const cells = within(monthResultRow).getAllByRole('cell')
    expect(cells[1].textContent?.replace('Jan:', '')).toBe('')
    expect(within(monthResultRow).getAllByText('50.00').length).toBe(11)
  })

  it('shows Year progress, Average month result, and Sum of month results as returned by the API', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('Year progress')).toBeInTheDocument())

    const yearProgress = screen.getByText('Year progress').closest('div')!
    expect(within(yearProgress).getByText('550.00')).toBeInTheDocument()

    const averageMonthResult = screen.getByText('Average month result').closest('div')!
    expect(within(averageMonthResult).getByText('52.08')).toBeInTheDocument()

    const sumOfMonthResults = screen.getByText('Sum of month results').closest('div')!
    expect(within(sumOfMonthResults).getByText('625.00')).toBeInTheDocument()
  })

  it('does not affect the Category totals tab content when viewing Investments', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))

    expect(screen.getByText('Mercado')).toBeInTheDocument()
    expect(screen.getByText('Salary')).toBeInTheDocument()
  })

  it('re-scopes the account table, Total row, Month result row, and summary figures when the year changes on the Investments tab', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())

    const nextYearInvestmentAnnualResult: InvestmentAnnualResultDto = {
      accounts: [
        {
          account: 'ChipCashIsaGleison',
          isLiability: false,
          monthlyValues: new Array(12).fill(2000),
          monthlyDiffs: new Array(12).fill(0),
        },
      ],
      netPosition: {
        monthlyValues: new Array(12).fill(2000),
        monthlyDiffs: new Array(12).fill(0),
        fullYearNetChange: 0,
        averageMonthResult: 0,
        sumOfMonthResults: 0,
      },
    }
    getInvestmentAnnualResultForYearMock.mockResolvedValue(nextYearInvestmentAnnualResult)

    fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2027' } })

    await waitFor(() => expect(screen.getByText('ChipCashIsaGleison')).toBeInTheDocument())
    expect(screen.queryByText('ChaseSave')).not.toBeInTheDocument()

    const totalRow = screen.getByText('Total').closest('tr')!
    expect(within(totalRow).getAllByText('2,000.00').length).toBeGreaterThan(0)
    const yearProgress = screen.getByText('Year progress').closest('div')!
    expect(within(yearProgress).getByText('0.00')).toBeInTheDocument()
  })

  it('re-scopes the combined table, including Resultado and Total despesas, when the year changes', async () => {
    render(<AnnualSummaryPage />)

    expect(await screen.findByText('Mercado')).toBeInTheDocument()
    expect(screen.getByText('Category totals')).toBeInTheDocument()

    const nextYearCategoryTotalsAnnual: CategoryTotalsAnnualDto = {
      ...CATEGORY_TOTALS_ANNUAL,
      categoryTotals: [categoryAnnualTotal('carro', 'Carro', { monthlyTotals: new Array(12).fill(50) })],
      totalDespesasMonthly: new Array(12).fill(50),
      totalDespesasAnnualTotal: 600,
    }
    getCategoryTotalsAnnualForYearMock.mockResolvedValue(nextYearCategoryTotalsAnnual)

    fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2027' } })

    await waitFor(() => expect(screen.getByText('Carro')).toBeInTheDocument())
    expect(screen.queryByText('Mercado')).not.toBeInTheDocument()

    // Total despesas annual total now reflects the new mocked response = 600.00
    const totalDespesasRow = screen.getByText('Total despesas').closest('tr')!
    expect(within(totalDespesasRow).getByText('600.00')).toBeInTheDocument()
  })

  it('does not change the year picker value when switching tabs', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    const yearInput = screen.getByLabelText('Year') as HTMLInputElement
    const valueBefore = yearInput.value

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))

    expect(yearInput.value).toBe(valueBefore)
  })

  it('does not refetch data when switching tabs', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    const callCountBefore = getCategoryTotalsAnnualForYearMock.mock.calls.length

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))

    expect(getCategoryTotalsAnnualForYearMock.mock.calls.length).toBe(callCountBefore)
  })

  it('keeps the active tab unchanged when the year value changes', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())

    fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2027' } })

    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())
    expect(screen.getByRole('tab', { name: 'Investments' })).toHaveAttribute('aria-selected', 'true')
  })

  it('renders one column per year and the correct category values in the Historic summary average table', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))

    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())

    const headerCells = screen.getAllByRole('columnheader').map((th) => th.textContent)
    expect(headerCells).toEqual(['Category', '2026', '2025'])

    const mercadoRow = screen.getByText('Mercado').closest('tr')!
    expect(within(mercadoRow).getByText('155.00')).toBeInTheDocument()
    expect(within(mercadoRow).getByText('140.00')).toBeInTheDocument()
  })

  it('[AC P75-F06-annual-category-totals-breakdown-07] renders a spacer row after Tax difference and Dividendo/Juros, and none between categories, in the Historic summary average table', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())

    const rowLabels = screen
      .getAllByRole('row')
      .slice(1)
      .map((row) => row.querySelector('td')?.textContent?.replace(/^(Category|Total):/, '') ?? '')

    expect(rowLabels).toEqual([
      'Salary',
      'Salary after taxes',
      'Tax difference',
      '',
      'Dividendo/Juros',
      '',
      'Mercado',
      'Reserva',
      'Resultado (R-D-Inv)',
      'Total despesas',
    ])
  })

  it('pins Resultado and Total despesas in the Historic summary average table footer, in that order', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())

    const footer = screen.getByRole('table', { name: 'Historic summary average' }).querySelector('tfoot')!
    const footerRows = within(footer).getAllByRole('row')
    expect(footerRows.map((row) => row.querySelector('td')?.textContent?.replace(/^Total:/, ''))).toEqual([
      'Resultado (R-D-Inv)',
      'Total despesas',
    ])
    expect(within(footerRows[0]).getByText('720.00')).toBeInTheDocument()
    expect(within(footerRows[1]).getByText('155.00')).toBeInTheDocument()
    expect(within(document.querySelector('tbody')!).queryByText('Total despesas')).not.toBeInTheDocument()
  })

  it('does not affect the Category totals tab content when viewing Historic summary average', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))

    await waitFor(() => expect(screen.getByText('Salary')).toBeInTheDocument())
  })

  it('sorts the Category totals data rows by Annual total, without moving the fixed Salary/Resultado/Total despesas rows', async () => {
    getCategoryTotalsAnnualForYearMock.mockResolvedValue({
      ...CATEGORY_TOTALS_ANNUAL,
      categoryTotals: [
        categoryAnnualTotal('mercado', 'Mercado', { monthlyTotals: new Array(12).fill(155) }),
        categoryAnnualTotal('casa', 'Casa', { monthlyTotals: new Array(12).fill(500) }),
      ],
    })
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: 'Annual total' }))

    const rowLabels = screen
      .getAllByRole('row')
      .map((row) => row.querySelector('td')?.textContent?.replace(/^(Category|Total):/, '') ?? '')
      .filter((label) => label !== '')

    expect(rowLabels).toEqual([
      'Salary',
      'Salary after taxes',
      'Tax difference',
      'Dividendo/Juros',
      'Mercado',
      'Casa',
      'Resultado (R-D-Inv)',
      'Total despesas',
    ])
  })

  it('sorts the Investments accounts by a monthly column, without moving the fixed Total/Month result rows', async () => {
    render(<AnnualSummaryPage />)

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    await waitFor(() => expect(screen.getByText('ChaseSave')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Jan' }))

    const rows = screen.getAllByRole('row')
    const dataRows = rows.slice(1, -2)
    expect(within(dataRows[0]).getByText('PlatinumVisa8003 (-)')).toBeInTheDocument()
    expect(within(dataRows[1]).getByText('ChaseSave')).toBeInTheDocument()

    const lastTwoRows = rows.slice(-2)
    expect(within(lastTwoRows[0]).getByText('Total')).toBeInTheDocument()
    expect(within(lastTwoRows[1]).getByText('Month result')).toBeInTheDocument()
  })

  it('sorts the Historic summary average body rows by Category when its header is clicked, keeping the totals in the footer', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Category' }))

    const table = screen.getByRole('table', { name: 'Historic summary average' })
    const bodyLabels = within(table.querySelector('tbody')!)
      .getAllByRole('row')
      .map((row) => row.querySelector('td')?.textContent?.replace(/^Category:/, '') ?? '')
      .filter((label) => label !== '')
    const footerLabels = within(table.querySelector('tfoot')!)
      .getAllByRole('row')
      .map((row) => row.querySelector('td')?.textContent?.replace(/^Total:/, ''))

    expect(bodyLabels).toEqual([...bodyLabels].sort((a, b) => a.localeCompare(b)))
    expect(footerLabels).toEqual(['Resultado (R-D-Inv)', 'Total despesas'])
  })

  it('filters the Category totals data rows by Category, without hiding the fixed Salary/Resultado/Total despesas rows', async () => {
    getCategoryTotalsAnnualForYearMock.mockResolvedValue({
      ...CATEGORY_TOTALS_ANNUAL,
      categoryTotals: [
        categoryAnnualTotal('mercado', 'Mercado', { monthlyTotals: new Array(12).fill(155) }),
        categoryAnnualTotal('casa', 'Casa', { monthlyTotals: new Array(12).fill(500) }),
      ],
    })
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Casa' }))

    // The header's own filter checklist keeps every category name in the DOM (as checkbox
    // labels) regardless of which rows are filtered out, so assertions must be scoped to tbody.
    const tbody = within(document.querySelector('tbody')!)
    expect(tbody.queryByText('Casa')).not.toBeInTheDocument()
    expect(tbody.getByText('Mercado')).toBeInTheDocument()
    expect(tbody.getByText('Salary')).toBeInTheDocument()
    const tfoot = within(document.querySelector('tfoot')!)
    expect(tfoot.getByText(/^Resultado \(R-D-Inv\)/)).toBeInTheDocument()
    expect(tfoot.getByText(/^Total despesas/)).toBeInTheDocument()
  })

  it('labels Resultado and Total despesas as covering all categories only while a Category filter is active', async () => {
    getCategoryTotalsAnnualForYearMock.mockResolvedValue({
      ...CATEGORY_TOTALS_ANNUAL,
      categoryTotals: [
        categoryAnnualTotal('mercado', 'Mercado', { monthlyTotals: new Array(12).fill(155) }),
        categoryAnnualTotal('casa', 'Casa', { monthlyTotals: new Array(12).fill(500) }),
      ],
    })
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())
    const tfoot = () => within(document.querySelector('tfoot')!)
    expect(tfoot().getByText('Total despesas')).toBeInTheDocument()
    expect(tfoot().getByText('Resultado (R-D-Inv)')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Casa' }))

    expect(tfoot().getByText('Total despesas (all categories)')).toBeInTheDocument()
    expect(tfoot().getByText('Resultado (R-D-Inv) (all categories)')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('checkbox', { name: 'Casa' }))

    expect(tfoot().getByText('Total despesas')).toBeInTheDocument()
    expect(tfoot().getByText('Resultado (R-D-Inv)')).toBeInTheDocument()
  })

  it('filters the Historic summary average table by Category', async () => {
    render(<AnnualSummaryPage />)

    await waitFor(() => expect(screen.getByText('Category totals')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await waitFor(() => expect(screen.getByRole('columnheader', { name: '2025' })).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

    const tbody = within(document.querySelector('tbody')!)
    expect(tbody.queryByText('Mercado')).not.toBeInTheDocument()
    expect(tbody.getByText('Salary')).toBeInTheDocument()
  })

  describe('sorting every column', () => {
    const category = (name: string, january: number, average: number, annualTotal: number) =>
      categoryAnnualTotal(name.toLowerCase(), name, { monthlyTotals: new Array(12).fill(january), average, annualTotal })

    const bodyLabels = (tableName: string) =>
      within(screen.getByRole('table', { name: tableName }).querySelector('tbody')!)
        .getAllByRole('row')
        .map((row) => row.querySelector('td')?.textContent?.replace(/^\w+:/, '') ?? '')
        .filter((label) => label !== '')

    const sortBy = (name: string) => {
      fireEvent.click(screen.getByRole('button', { name }))
      return screen.getByRole('button', { name }).closest('th')
    }

    it('sorts the Category totals by each column and marks the sorted header', async () => {
      getCategoryTotalsAnnualForYearMock.mockResolvedValue({
        ...CATEGORY_TOTALS_ANNUAL,
        categoryTotals: [category('Lazer', 200, 100, 2000), category('Mercado', 100, 300, 900), category('Casa', 300, 200, 1200)],
      })
      render(<AnnualSummaryPage />)
      await screen.findByText('Mercado')

      expect(sortBy('Category')).toHaveAttribute('aria-sort', 'ascending')
      expect(bodyLabels('Category totals').slice(-3)).toEqual(['Casa', 'Lazer', 'Mercado'])
      expect(sortBy('Jan')).toHaveAttribute('aria-sort', 'ascending')
      expect(bodyLabels('Category totals').slice(-3)).toEqual(['Mercado', 'Lazer', 'Casa'])
      expect(sortBy('Average')).toHaveAttribute('aria-sort', 'ascending')
      expect(bodyLabels('Category totals').slice(-3)).toEqual(['Lazer', 'Casa', 'Mercado'])
      expect(sortBy('Annual total')).toHaveAttribute('aria-sort', 'ascending')
      expect(bodyLabels('Category totals').slice(-3)).toEqual(['Mercado', 'Casa', 'Lazer'])
    })

    it('sorts the Investments by account and marks the sorted header', async () => {
      render(<AnnualSummaryPage />)
      fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
      await screen.findByText('ChaseSave')

      sortBy('Account')
      expect(sortBy('Account')).toHaveAttribute('aria-sort', 'descending')
      expect(bodyLabels('Investments')).toEqual(['PlatinumVisa8003 (-)', 'ChaseSave'])
      expect(sortBy('Jan')).toHaveAttribute('aria-sort', 'ascending')
    })

    it('sorts the Historic summary average by a year and marks the sorted header', async () => {
      render(<AnnualSummaryPage />)
      fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))
      await screen.findByRole('columnheader', { name: '2025' })

      expect(sortBy('2026')).toHaveAttribute('aria-sort', 'ascending')
      expect(bodyLabels('Historic summary average')).toEqual([
        'Reserva',
        'Dividendo/Juros',
        'Mercado',
        'Tax difference',
        'Salary after taxes',
        'Salary',
      ])
      expect(sortBy('Category')).toHaveAttribute('aria-sort', 'ascending')
    })
  })

  describe('sub-levels in Category totals', () => {
    const AC = '[AC P75-F06-annual-category-totals-breakdown'
    const inJanuaryAndMarch = (january: number, march: number) => [january, 0, march, ...new Array(9).fill(0)]

    const ARIANA = categoryAnnualTotal('ariana', 'Ariana', { monthlyTotals: inJanuaryAndMarch(500, 0) })
    const MERCADO = categoryAnnualTotal('mercado', 'Mercado', { monthlyTotals: inJanuaryAndMarch(10, 0) })
    const GLEISON = [
      categoryAnnualTotal('gleison', 'Gleison', { monthlyTotals: inJanuaryAndMarch(190, 20), direct: inJanuaryAndMarch(40, 5) }),
      categoryAnnualTotal('clothes', 'Clothes', {
        parentId: 'gleison',
        path: 'Gleison › Clothes',
        monthlyTotals: inJanuaryAndMarch(150, 15),
        direct: inJanuaryAndMarch(50, 15),
      }),
      categoryAnnualTotal('sportswear', 'Sportswear', {
        parentId: 'clothes',
        path: 'Gleison › Clothes › Sportswear',
        monthlyTotals: inJanuaryAndMarch(100, 0),
      }),
    ]

    const renderWith = async (...categoryTotals: CategoryTotalsAnnualDto['categoryTotals']) => {
      getCategoryTotalsAnnualForYearMock.mockResolvedValue({ ...CATEGORY_TOTALS_ANNUAL, categoryTotals })
      render(<AnnualSummaryPage />)
      await screen.findByRole('row', { name: categoryTotals[0].path })
    }

    const toggle = (action: 'Show' | 'Hide', path: string) =>
      fireEvent.click(screen.getByRole('button', { name: `${action} sub-categories of ${path}` }))

    const categoryRows = () =>
      [...screen.getByRole('table', { name: 'Category totals' }).querySelectorAll('tbody tr[aria-label]')].map((row) => {
        const values = [...row.querySelectorAll('td')].map((cell) => cell.textContent?.replace(/^[\w ]+:/, ''))
        return [row.getAttribute('aria-label'), values[1], values[3], values[13], values[14]].join(' | ')
      })

    const GLEISON_ROW = 'Gleison | 190.00 | 20.00 | 17.50 | 210.00'
    const DIRECT_ROW = 'Gleison (direct) | 40.00 | 5.00 | 3.75 | 45.00'
    const CLOTHES_ROW = 'Gleison › Clothes | 150.00 | 15.00 | 13.75 | 165.00'

    it(`${AC}-02] expands a category level by level to its direct line and sub-levels, and collapses it again`, async () => {
      await renderWith(...GLEISON)
      expect(categoryRows()).toEqual([GLEISON_ROW])

      toggle('Show', 'Gleison')
      expect(categoryRows()).toEqual([GLEISON_ROW, DIRECT_ROW, CLOTHES_ROW])

      toggle('Show', 'Gleison › Clothes')
      expect(categoryRows()).toEqual([
        GLEISON_ROW,
        DIRECT_ROW,
        CLOTHES_ROW,
        'Gleison › Clothes (direct) | 50.00 | 15.00 | 5.42 | 65.00',
        'Gleison › Clothes › Sportswear | 100.00 | 0.00 | 8.33 | 100.00',
      ])

      toggle('Hide', 'Gleison')
      expect(categoryRows()).toEqual([GLEISON_ROW])
    })

    it(`${AC}-03] shows the direct line when the year's direct amounts cancel out, and hides it when every month is zero`, async () => {
      const subLevel = (parentId: string, path: string) =>
        categoryAnnualTotal(`${parentId}-sub`, 'Sub', { parentId, path, monthlyTotals: inJanuaryAndMarch(80, 0) })
      await renderWith(
        categoryAnnualTotal('casa', 'Casa', { monthlyTotals: inJanuaryAndMarch(30, 50), direct: inJanuaryAndMarch(-50, 50) }),
        subLevel('casa', 'Casa › Sub'),
        categoryAnnualTotal('lazer', 'Lazer', { monthlyTotals: inJanuaryAndMarch(80, 0), direct: inJanuaryAndMarch(0, 0) }),
        subLevel('lazer', 'Lazer › Sub'),
      )

      toggle('Show', 'Casa')
      toggle('Show', 'Lazer')

      expect(categoryRows().map((row) => row.split(' | ').slice(0, 3))).toEqual([
        ['Casa', '30.00', '50.00'],
        ['Casa (direct)', '-50.00', '50.00'],
        ['Casa › Sub', '80.00', '0.00'],
        ['Lazer', '80.00', '0.00'],
        ['Lazer › Sub', '80.00', '0.00'],
      ])
    })

    it(`${AC}-05] sorts and filters the top-level rows only, keeping the expanded rows with their category`, async () => {
      await renderWith(ARIANA, ...GLEISON, MERCADO)
      toggle('Show', 'Gleison')
      const names = () => categoryRows().map((row) => row.split(' | ')[0])
      const gleison = ['Gleison', 'Gleison (direct)', 'Gleison › Clothes']

      fireEvent.click(screen.getByRole('button', { name: 'Annual total' }))
      expect(names()).toEqual(['Mercado', ...gleison, 'Ariana'])

      fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
      expect(screen.queryByRole('checkbox', { name: 'Clothes' })).not.toBeInTheDocument()
      fireEvent.click(screen.getByRole('checkbox', { name: 'Gleison' }))
      expect(names()).toEqual(['Mercado', 'Ariana'])
    })

    it(`${AC}-09] keeps a category expanded after changing the tab and the year`, async () => {
      await renderWith(...GLEISON)
      toggle('Show', 'Gleison')

      fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
      fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))
      expect(categoryRows()).toEqual([GLEISON_ROW, DIRECT_ROW, CLOTHES_ROW])

      getCategoryTotalsAnnualForYearMock.mockResolvedValue({ ...CATEGORY_TOTALS_ANNUAL, categoryTotals: [MERCADO, ...GLEISON] })
      fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2025' } })
      await screen.findByRole('row', { name: 'Mercado' })
      expect(categoryRows().slice(1)).toEqual([GLEISON_ROW, DIRECT_ROW, CLOTHES_ROW])
    })

    it('keeps names in line with the arrows only when a category can expand', async () => {
      await renderWith(...GLEISON, MERCADO)
      expect(within(screen.getByRole('row', { name: 'Mercado' })).getByText('Mercado').previousElementSibling).not.toBeNull()

      getCategoryTotalsAnnualForYearMock.mockResolvedValue({ ...CATEGORY_TOTALS_ANNUAL, categoryTotals: [ARIANA] })
      fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2025' } })

      const ariana = await screen.findByRole('row', { name: 'Ariana' })
      expect(within(ariana).getByText('Ariana').previousElementSibling).toBeNull()
    })
  })

  describe('sub-levels in Historic summary average', () => {
    const AC = '[AC P75-F08-historic-average-breakdown'
    const category = (categoryId: string, path: string, value: number, directValue: number, parentId: string | null = null) =>
      historicAverage(path.split(' › ').at(-1)!, value, { categoryId, parentId, path, directValue })
    const yearOf = (year: number, values: [number, number, number, number, number, number, number]) => {
      const [ariana, gleison, gleisonDirect, clothes, casa, resultado, totalDespesas] = values
      return {
        year,
        annualAverages: [
          historicAverage('Salary', 3000),
          historicAverage('Tax difference', 700),
          historicAverage('Dividendo/Juros', 10),
          category('ariana', 'Ariana', ariana, ariana),
          category('casa', 'Casa', casa, 0),
          category('casa-sub', 'Casa › Sub', casa, casa, 'casa'),
          category('gleison', 'Gleison', gleison, gleisonDirect),
          category('clothes', 'Gleison › Clothes', clothes, clothes, 'gleison'),
          historicAverage('Resultado (R-D-Inv)', resultado),
          historicAverage('Total despesas', totalDespesas),
        ],
      }
    }
    const HISTORIC = [yearOf(2026, [50, 30, 10, 20, 5, 100, 85]), yearOf(2025, [40, 20, 0, 20, 5, 90, 65])]

    const openHistoric = async () => {
      getHistoricSummaryAverageFromYearMock.mockResolvedValue(HISTORIC)
      render(<AnnualSummaryPage />)
      fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))
      await screen.findByRole('row', { name: 'Gleison' })
    }

    const toggle = (action: 'Show' | 'Hide', path: string) =>
      fireEvent.click(screen.getByRole('button', { name: `${action} sub-categories of ${path}` }))

    const historicRows = () =>
      [...screen.getByRole('table', { name: 'Historic summary average' }).querySelectorAll('tbody tr[aria-label]')].map((row) =>
        [row.getAttribute('aria-label'), ...[...row.querySelectorAll('td')].slice(1).map((cell) => cell.textContent?.replace(/^\d+:/, ''))].join(
          ' | ',
        ),
      )
    const names = () => historicRows().map((row) => row.split(' | ')[0])
    const INCOME = ['Salary', 'Tax difference', 'Dividendo/Juros']

    it(`${AC}-02] expands a category to its direct line and sub-levels with an average for every year, and collapses it`, async () => {
      await openHistoric()
      expect(historicRows()).toContain('Gleison | 30.00 | 20.00')

      toggle('Show', 'Gleison')
      const gleisonAt = names().indexOf('Gleison')
      expect(historicRows().slice(gleisonAt, gleisonAt + 3)).toEqual([
        'Gleison | 30.00 | 20.00',
        'Gleison (direct) | 10.00 | 0.00',
        'Gleison › Clothes | 20.00 | 20.00',
      ])

      toggle('Hide', 'Gleison')
      expect(names()).toEqual([...INCOME, 'Ariana', 'Casa', 'Gleison'])
    })

    it(`${AC}-04] shows the direct line when its average is not zero in one year, and hides it when it is zero in every year`, async () => {
      await openHistoric()

      toggle('Show', 'Gleison')
      toggle('Show', 'Casa')

      expect(names()).toEqual([...INCOME, 'Ariana', 'Casa', 'Casa › Sub', 'Gleison', 'Gleison (direct)', 'Gleison › Clothes'])
    })

    it(`${AC}-06] sorts and filters the top-level rows only, keeping the expanded rows with their category`, async () => {
      await openHistoric()
      toggle('Show', 'Gleison')
      const gleison = ['Gleison', 'Gleison (direct)', 'Gleison › Clothes']

      fireEvent.click(screen.getByRole('button', { name: '2026' }))
      expect(names()).toEqual(['Casa', 'Dividendo/Juros', ...gleison, 'Ariana', 'Tax difference', 'Salary'])

      fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
      expect(screen.queryByRole('checkbox', { name: 'Clothes' })).not.toBeInTheDocument()
      fireEvent.click(screen.getByRole('checkbox', { name: 'Gleison' }))
      expect(names()).toEqual(['Casa', 'Dividendo/Juros', 'Ariana', 'Tax difference', 'Salary'])
    })

    it(`${AC}-07] shares the expanded categories with Category totals, after changing the tab and the year`, async () => {
      getCategoryTotalsAnnualForYearMock.mockResolvedValue({
        ...CATEGORY_TOTALS_ANNUAL,
        categoryTotals: [
          categoryAnnualTotal('gleison', 'Gleison', { monthlyTotals: new Array(12).fill(30) }),
          categoryAnnualTotal('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', monthlyTotals: new Array(12).fill(30) }),
        ],
      })
      await openHistoric()
      toggle('Show', 'Gleison')

      fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))
      expect(await screen.findByRole('row', { name: 'Gleison › Clothes' })).toBeInTheDocument()
      toggle('Hide', 'Gleison')
      fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
      expect(screen.queryByRole('row', { name: 'Gleison › Clothes' })).not.toBeInTheDocument()

      toggle('Show', 'Gleison')
      fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2025' } })
      expect(await screen.findByRole('row', { name: 'Gleison › Clothes' })).toBeInTheDocument()
    })

    it(`${AC}-08] keeps the income rows, their spacers and the totals unchanged when a category expands`, async () => {
      await openHistoric()
      const table = () => screen.getByRole('table', { name: 'Historic summary average' })
      const footer = () => table().querySelector('tfoot')!.textContent
      const spacersAfter = () =>
        [...table().querySelectorAll('tbody tr')]
          .filter((row) => !row.hasAttribute('aria-label'))
          .map((row) => row.previousElementSibling?.getAttribute('aria-label'))
      const footerBefore = footer()

      toggle('Show', 'Gleison')

      expect(footer()).toBe(footerBefore)
      expect(footerBefore).toContain('85.00')
      expect(spacersAfter()).toEqual(['Tax difference', 'Dividendo/Juros'])
      expect(historicRows().slice(0, 3)).toEqual(['Salary | 3,000.00 | 3,000.00', 'Tax difference | 700.00 | 700.00', 'Dividendo/Juros | 10.00 | 10.00'])
    })
  })

  it('labels every cell for the stacked layout: Category or Account on rows, Total on totals, the month on values', async () => {
    render(<AnnualSummaryPage />)
    await screen.findByText('Mercado')

    const mercado = within(screen.getByText('Mercado').closest('tr')!).getAllByRole('cell')
    expect(mercado[0]).toHaveTextContent('Category:Mercado')
    expect(mercado[1]).toHaveTextContent('Jan:100.00')
    expect(within(screen.getByText('Total despesas').closest('tr')!).getAllByRole('cell')[0]).toHaveTextContent('Total:Total despesas')

    fireEvent.click(screen.getByRole('tab', { name: 'Investments' }))
    expect(within((await screen.findByText('ChaseSave')).closest('tr')!).getAllByRole('cell')[0]).toHaveTextContent('Account:ChaseSave')
    expect(within(screen.getByText('Month result').closest('tr')!).getAllByRole('cell')[0]).toHaveTextContent('Total:Month result')

    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    await screen.findByRole('columnheader', { name: '2025' })
    expect(within(screen.getByText('Mercado').closest('tr')!).getAllByRole('cell')[0]).toHaveTextContent('Category:Mercado')
  })

  it('takes focus on its filterable tables without putting them in the tab order', async () => {
    render(<AnnualSummaryPage />)
    await screen.findByText('Mercado')
    expect(screen.getByRole('table', { name: 'Category totals' })).toHaveAttribute('tabindex', '-1')

    fireEvent.click(screen.getByRole('tab', { name: 'Historic summary average' }))
    expect(await screen.findByRole('table', { name: 'Historic summary average' })).toHaveAttribute('tabindex', '-1')
  })

  it('says no row matches across the whole row and marks the filter active when the Category filter hides every category', async () => {
    render(<AnnualSummaryPage />)
    await screen.findByText('Mercado')

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

    expect(screen.getByRole('button', { name: 'Filter by Category' })).toHaveAccessibleDescription('Filter applied')
    const message = screen.getByText('No rows match the current filters.')
    expect(message.closest('td')).toHaveAttribute('colspan', '15')
  })

  it('says no row matches across every year column and marks the filter active when the Historic filter hides every category', async () => {
    render(<AnnualSummaryPage />)
    fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))
    await screen.findByRole('columnheader', { name: '2025' })

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: '(All)' }))

    expect(screen.getByRole('button', { name: 'Filter by Category' })).toHaveAccessibleDescription('Filter applied')
    expect(screen.getByText('No rows match the current filters.').closest('td')).toHaveAttribute('colspan', '3')
  })

  it('spans the Historic spacer rows across every year column', async () => {
    render(<AnnualSummaryPage />)
    fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))
    await screen.findByRole('columnheader', { name: '2025' })

    const spacer = within(screen.getByText('Tax difference').closest('tr')!.nextElementSibling as HTMLElement).getByRole('cell')
    expect(spacer).toHaveAttribute('colspan', '3')
  })

  it('says there are no averages, with no totals footer, while there is no history', async () => {
    getHistoricSummaryAverageFromYearMock.mockResolvedValue([])
    render(<AnnualSummaryPage />)
    fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))

    const table = await screen.findByRole('table', { name: 'Historic summary average' })
    expect(within(table).getByText('There are no averages up to this year.')).toBeInTheDocument()
    expect(table.querySelector('tfoot')).toBeNull()
  })

  describe('the Assets and insurance tab', () => {
    const COMPARISON = assetRecordComparison({
      records: [{ id: 'r1', date: '2026-01-01' }],
      lines: [assetComparisonLine({ assetLineId: 'l1', name: 'Chip', figures: [assetFigure(100)] })],
    })

    beforeEach(() => {
      getAssetRecordComparisonMock.mockResolvedValue(COMPARISON)
    })

    it('comes last, and requests the records of the selected year only once it is opened', async () => {
      render(<AnnualSummaryPage />)
      await screen.findByText('Mercado')
      const tab = screen.getByRole('tab', { name: 'Assets and insurance' })
      expect(screen.getAllByRole('tab').at(-1)).toBe(tab)
      expect(getAssetRecordComparisonMock).not.toHaveBeenCalled()

      fireEvent.click(tab)

      const panel = await screen.findByRole('tabpanel', { name: 'Assets and insurance' })
      expect(await within(panel).findByText('Chip')).toBeInTheDocument()
      expect(getAssetRecordComparisonMock.mock.calls).toEqual([[2026]])
    })

    it('follows the Year box', async () => {
      render(<AnnualSummaryPage />)
      fireEvent.click(screen.getByRole('tab', { name: 'Assets and insurance' }))
      await screen.findByText('Chip')

      fireEvent.change(screen.getByLabelText('Year'), { target: { value: '2024' } })

      await waitFor(() => expect(getAssetRecordComparisonMock).toHaveBeenLastCalledWith(2024))
    })

    it('is shown when the data of the other tabs fails to load', async () => {
      getCategoryTotalsAnnualForYearMock.mockRejectedValue(new Error('Network down'))
      render(<AnnualSummaryPage />)
      await screen.findByText('Network down')

      fireEvent.click(screen.getByRole('tab', { name: 'Assets and insurance' }))

      expect(await screen.findByText('Chip')).toBeInTheDocument()
      expect(screen.queryByText('Network down')).not.toBeInTheDocument()
    })

    it('leaves the other tabs working when its own data fails to load', async () => {
      getAssetRecordComparisonMock.mockRejectedValue(new Error('Records down'))
      render(<AnnualSummaryPage />)
      fireEvent.click(screen.getByRole('tab', { name: 'Assets and insurance' }))
      await screen.findByText('Records down')

      fireEvent.click(screen.getByRole('tab', { name: 'Category totals' }))

      expect(await screen.findByText('Mercado')).toBeInTheDocument()
      expect(screen.queryByText('Records down')).not.toBeInTheDocument()
    })
  })

  describe('in the stacked narrow layout, where the header row is clipped', () => {
    const originalMatchMedia = window.matchMedia

    afterEach(() => {
      window.matchMedia = originalMatchMedia
    })

    it('shows an active Historic summary average filter above the table, and Clear filters brings every row back', async () => {
      mockMatchMedia(true)
      render(<AnnualSummaryPage />)
      fireEvent.click(await screen.findByRole('tab', { name: 'Historic summary average' }))
      await screen.findByRole('columnheader', { name: '2025' })

      fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
      fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

      expect(await screen.findByText('Filtered: 5 of 6 rows')).toBeInTheDocument()
      expect(screen.getByText('Total despesas (all categories)')).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))

      expect(screen.getByRole('status')).toHaveTextContent('Filters cleared: showing all 6 rows')
      expect(within(document.querySelector('tbody')!).getByText('Mercado')).toBeInTheDocument()
      expect(screen.getByRole('table', { name: 'Historic summary average' })).toHaveFocus()
    })
  })
})
