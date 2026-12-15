import { useEffect, useRef } from 'react'
import {
  Button,
  makeStyles,
  tokens,
  Field,
  Input,
  MessageBar,
  MessageBarActions,
  MessageBarBody,
  Select,
  Skeleton,
  SkeletonItem,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableRow,
  Text,
} from '@fluentui/react-components'
import type { AccountStatementDto } from '../api/types'
import type { ShowLinkedRow } from '../hooks/useAccountScreen'
import { isStoredStatement, type CardStatements, type PayForm, type PayFormKind } from '../hooks/useCardStatements'
import { useSortableRows, type SortState } from '../hooks/useSortableRows'
import { formatCurrency, todayIsoDate, sumPence } from '../utils/formatters'
import ActionErrorAlert from './ActionErrorAlert'
import ConfirmDialog from './ConfirmDialog'
import ErrorState from './ErrorState'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import DataTableCell from './grid/DataTableCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import ReadOnlyInput from './ReadOnlyInput'
import {
  monthOf,
  statementTableFor,
  trackedDashMeanings,
  type MinimumPaymentRule,
  type StatementRowContext,
} from './statementColumns'
import DashLegend from './DashLegend'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'
import StatementDueDateForm from './StatementDueDateForm'
import StatementMinimumPaymentForm from './StatementMinimumPaymentForm'
import StatementPotWithdrawalsNote from './StatementPotWithdrawalsNote'
import { canSettleStatement, isClosedStatement, isSettledStatement, UNPAID_STATEMENT_STATUS } from '../utils/owedBalance'
import { selectableBanks } from '../utils/selectableBanks'
import ActionsColumnHeader from './grid/ActionsColumnHeader'

const useStyles = makeStyles({
  badgeTrigger: {
    display: 'inline-flex',
    borderRadius: tokens.borderRadiusMedium,
    ':focus-visible': {
      outline: `${tokens.strokeWidthThick} solid ${tokens.colorStrokeFocus2}`,
      outlineOffset: '1px',
    },
  },
})

const STALE_STATEMENTS_MESSAGE = 'Couldn’t refresh the statements, so the list below may be out of date.'

const INACTIVE_CARD_MESSAGE = "This card is inactive, so its statements can't be paid, settled, unmarked or given a due date here."

const INACTIVE_TRACKED_CARD_MESSAGE = "This card is inactive, so its statements can't be unmarked or given a due date or minimum here."

const UNMARK_BLOCKED_REASON =
  "This statement has pot withdrawals, and this card tracks part payments, so their investment withdrawals couldn't be recorded again. Turn tracking off before unmarking it, which needs the card to have no 0% offers or part payments."

const MONTH_DESC_SORT: SortState = { columnKey: 'month', direction: 'descending' }

interface CardStatementsTabProps {
  cardStatements: CardStatements
  viewedYear: number
  viewedMonth: number
  currency: string
  tracksPartPayments: boolean
  minimumPaymentRule: MinimumPaymentRule | null
  canAct: boolean
  linkKey: string | null
  showLinkedRow: ShowLinkedRow | null
  guardChange: (change: () => void) => void
}

function scrollRowIntoTable(tableArea: HTMLElement, row: HTMLTableRowElement) {
  const area = tableArea.getBoundingClientRect()
  const { top, bottom } = row.getBoundingClientRect()
  const stickyHeaderHeight = tableArea.querySelector('thead')?.getBoundingClientRect().height ?? 0
  const hiddenAbove = area.top + stickyHeaderHeight - top
  const hiddenBelow = bottom - area.bottom
  if (hiddenAbove > 0) tableArea.scrollTop -= hiddenAbove
  else if (hiddenBelow > 0) tableArea.scrollTop += hiddenBelow
}

function investmentWithdrawalsText(statement: AccountStatementDto): string {
  const count = statement.potWithdrawals.length
  return `${count} investment withdrawal${count === 1 ? '' : 's'}`
}

function unmarkText(statement: AccountStatementDto, tracksPartPayments: boolean): { title: string; message: string; confirmLabel?: string } {
  const month = monthOf(statement)
  if (tracksPartPayments && statement.potWithdrawals.length > 0) {
    return { title: isSettledStatement(statement) ? 'Unmark settled statement' : 'Unmark statement', message: UNMARK_BLOCKED_REASON }
  }
  if (isSettledStatement(statement)) {
    return {
      title: 'Unmark settled statement',
      message: `Unmark ${month} as settled? This removes its ${investmentWithdrawalsText(statement)} and it goes back to Nothing due.`,
      confirmLabel: 'Unmark settled',
    }
  }
  const withdrawals = statement.potWithdrawals.length === 0 ? [] : [`This also removes ${investmentWithdrawalsText(statement)}.`]
  return { title: 'Unmark statement', message: [`Unmark ${month} as paid? The payment will be deleted.`, ...withdrawals].join(' '), confirmLabel: 'Unmark' }
}

function potWithdrawalsTotal(statement: AccountStatementDto): number {
  return sumPence(statement.potWithdrawals, (withdrawal) => withdrawal.amount) / 100
}

const BANK_FORM_TEXT: Record<PayFormKind, { title: (month: string) => string; amountLabel: string; saveLabel: string }> = {
  pay: { title: (month) => `Pay ${month} statement`, amountLabel: 'Amount', saveLabel: 'Pay statement' },
  settle: { title: (month) => `Settle ${month} pot withdrawals`, amountLabel: 'Total from pots', saveLabel: 'Settle pot withdrawals' },
}

interface StatementBankFormProps {
  payForm: PayForm
  cardStatements: CardStatements
  currency: string
  onCancel: () => void
}

function StatementBankForm({ payForm, cardStatements, currency, onCancel }: StatementBankFormProps) {
  const styles = useFormPanelStyles()
  const bankRef = useRef<HTMLSelectElement | null>(null)
  const dateRef = useRef<HTMLInputElement | null>(null)
  const { payers, isLoadingPayers, payersError, retryPayers, failedSubmit, setPayField, submitPayForm } = cardStatements
  const text = BANK_FORM_TEXT[payForm.kind]
  const isSettling = payForm.kind === 'settle'
  const amount = isSettling ? potWithdrawalsTotal(payForm.statement) : payForm.statement.outstandingTotal

  useEffect(() => {
    bankRef.current?.focus()
  }, [])

  useEffect(() => {
    if (failedSubmit?.firstInvalidField === 'bankId') bankRef.current?.focus()
    else if (failedSubmit?.firstInvalidField === 'date') dateRef.current?.focus()
  }, [failedSubmit])

  return (
    <form
      className={styles.panel}
      noValidate
      aria-labelledby="pay-statement-title"
      onSubmit={(event) => {
        event.preventDefault()
        submitPayForm()
      }}
    >
      <fieldset disabled={payForm.isSaving} className={styles.savingFieldset} role="presentation">
        <Text as="h3" id="pay-statement-title" weight="semibold" size={400}>
          {text.title(monthOf(payForm.statement))}
        </Text>
        <ActionErrorAlert message={payForm.error} />
        {payersError && <ErrorState message={payersError} onRetry={retryPayers} />}
        <div className={styles.grid}>
          <Field
            label="Bank"
            required
            validationState={payForm.fieldErrors.bankId ? 'error' : 'none'}
            validationMessage={payForm.fieldErrors.bankId}
          >
            <Select
              ref={bankRef}
              value={payForm.bankId}
              disabled={isLoadingPayers}
              onChange={(event) => setPayField('bankId', event.target.value)}
            >
              <option value="">{isLoadingPayers ? 'Loading banks…' : 'Select a bank'}</option>
              {selectableBanks(payers, payForm.bankId).map((bank) => (
                <option key={bank.id} value={bank.id}>
                  {bank.name}
                </option>
              ))}
            </Select>
          </Field>
          <Field
            label="Date"
            required
            validationState={payForm.fieldErrors.date ? 'error' : 'none'}
            validationMessage={payForm.fieldErrors.date}
          >
            <Input
              ref={dateRef}
              type="date"
              max={todayIsoDate()}
              value={payForm.date}
              onChange={(event) => setPayField('date', event.target.value)}
            />
          </Field>
          <Field label={text.amountLabel}>
            <ReadOnlyInput value={formatCurrency(amount, currency)} />
          </Field>
        </div>
        <StatementPotWithdrawalsNote
          withdrawals={payForm.statement.potWithdrawals}
          bankName={payers.find((bank) => bank.id === payForm.bankId)?.name}
          currency={currency}
          withCardPayment={!isSettling}
        />
      </fieldset>
      <FormSaveActions saveLabel={text.saveLabel} isSaving={payForm.isSaving} onCancel={onCancel} />
    </form>
  )
}

interface StatementRowActionsProps {
  statement: AccountStatementDto
  cardStatements: CardStatements
  canPay: boolean
  disabled: boolean
  openFormFrom: (button: HTMLButtonElement, openForm: () => void) => void
}

function StatementRowActions({ statement, cardStatements, canPay, disabled, openFormFrom }: StatementRowActionsProps) {
  const { openPayForm, openSettleForm, requestUnmark, dueDateForm, minimumPaymentForm } = cardStatements
  const month = monthOf(statement)
  if (isClosedStatement(statement)) {
    if (!isStoredStatement(statement)) return null
    const isSettled = isSettledStatement(statement)
    return (
      <Button
        appearance="primary"
        aria-label={isSettled ? `Unmark settled for ${month}` : `Unmark ${month} statement`}
        disabled={disabled}
        onClick={() => requestUnmark(statement)}
      >
        {isSettled ? 'Unmark settled' : 'Unmark'}
      </Button>
    )
  }
  const isClosedSinceTrackingStarted = statement.minimumPayment !== null
  return (
    <>
      {canPay && isStoredStatement(statement) && statement.status === UNPAID_STATEMENT_STATUS && (
        <Button
          appearance="primary"
          aria-label={`Pay ${month} statement`}
          disabled={disabled}
          onClick={(event) => openFormFrom(event.currentTarget, () => openPayForm(statement))}
        >
          Pay
        </Button>
      )}
      {canPay && isStoredStatement(statement) && canSettleStatement(statement) && (
        <Button
          appearance="primary"
          aria-label={`Settle pot withdrawals for ${month}`}
          disabled={disabled}
          onClick={(event) => openFormFrom(event.currentTarget, () => openSettleForm(statement))}
        >
          Settle pot withdrawals
        </Button>
      )}
      <Button
        appearance="primary"
        aria-label={`Set the ${month} due date`}
        disabled={disabled}
        onClick={(event) => openFormFrom(event.currentTarget, () => dueDateForm.open(statement))}
      >
        Due date
      </Button>
      {isClosedSinceTrackingStarted && (
        <Button
          appearance="primary"
          aria-label={`Set the ${month} minimum payment`}
          disabled={disabled}
          onClick={(event) => openFormFrom(event.currentTarget, () => minimumPaymentForm.open(statement))}
        >
          Minimum
        </Button>
      )}
    </>
  )
}

export default function CardStatementsTab({
  cardStatements,
  viewedYear,
  viewedMonth,
  currency,
  tracksPartPayments,
  minimumPaymentRule,
  canAct,
  linkKey,
  showLinkedRow,
  guardChange,
}: CardStatementsTabProps) {
  const { statements, isLoading, error, retry, payForm, dueDateForm, minimumPaymentForm, savedCount, closeForms, unmark, cancelUnmark, confirmUnmark } =
    cardStatements
  const styles = useStyles()
  const hidden = useVisuallyHiddenStyles()
  const headingRef = useRef<HTMLHeadingElement | null>(null)
  const viewedRowRef = useRef<HTMLTableRowElement | null>(null)
  const tableAreaRef = useRef<HTMLDivElement | null>(null)
  const shownLinkRef = useRef<string | null>(null)
  const formOpenerRef = useRef<HTMLButtonElement | null>(null)
  const { columns, accessors } = statementTableFor(tracksPartPayments)
  const columnCount = columns.length + 1
  const { sortedRows, sortState, requestSort } = useSortableRows(statements, accessors, MONTH_DESC_SORT)
  const rowContext: Omit<StatementRowContext, 'isViewed'> = {
    currency,
    minimumPaymentRule,
    visuallyHiddenClassName: hidden.visuallyHidden,
    badgeTriggerClassName: styles.badgeTrigger,
  }

  useEffect(() => {
    if (linkKey !== null) headingRef.current?.focus()
  }, [linkKey])

  useEffect(() => {
    if (tableAreaRef.current && viewedRowRef.current) scrollRowIntoTable(tableAreaRef.current, viewedRowRef.current)
  }, [statements, viewedYear, viewedMonth])

  useEffect(() => {
    if (!showLinkedRow || linkKey === null || linkKey === shownLinkRef.current || !viewedRowRef.current) return
    shownLinkRef.current = linkKey
    showLinkedRow(viewedRowRef.current)
  }, [statements, viewedYear, viewedMonth, linkKey, showLinkedRow])

  useEffect(() => {
    if (savedCount > 0) headingRef.current?.focus()
  }, [savedCount])

  const cancelForm = () => {
    closeForms()
    if (formOpenerRef.current?.isConnected) formOpenerRef.current.focus()
  }

  const openFormFrom = (button: HTMLButtonElement, openForm: () => void) =>
    guardChange(() => {
      formOpenerRef.current = button
      openForm()
    })

  const isFormSaving =
    (payForm?.isSaving ?? false) || [dueDateForm, minimumPaymentForm].some((panel) => Boolean(panel.form?.pendingAction))

  const retryKeepingFocus = () => {
    headingRef.current?.focus()
    retry()
  }

  const unmarkDialog = unmark ? unmarkText(unmark.statement, tracksPartPayments) : null

  const isViewed = (statement: AccountStatementDto) => statement.year === viewedYear && statement.month === viewedMonth

  return (
    <>
      <Text as="h2" ref={headingRef} tabIndex={-1} size={400} weight="semibold">
        Statements
      </Text>
      {!canAct && (
        <MessageBar intent="info">
          <MessageBarBody>{tracksPartPayments ? INACTIVE_TRACKED_CARD_MESSAGE : INACTIVE_CARD_MESSAGE}</MessageBarBody>
        </MessageBar>
      )}
      {payForm && <StatementBankForm key={payForm.statement.id} payForm={payForm} cardStatements={cardStatements} currency={currency} onCancel={cancelForm} />}
      {dueDateForm.form && (
        <StatementDueDateForm
          key={`${dueDateForm.form.statement.year}-${dueDateForm.form.statement.month}`}
          form={dueDateForm.form}
          dueDateForm={dueDateForm}
          onCancel={cancelForm}
        />
      )}
      {minimumPaymentForm.form && (
        <StatementMinimumPaymentForm
          key={`${minimumPaymentForm.form.statement.year}-${minimumPaymentForm.form.statement.month}`}
          form={minimumPaymentForm.form}
          minimumPaymentForm={minimumPaymentForm}
          currency={currency}
          onCancel={cancelForm}
        />
      )}
      {error && statements.length === 0 ? (
        <ErrorState message={error} onRetry={retryKeepingFocus} />
      ) : (
        <>
          {error && (
            <MessageBar role="alert" intent="error">
              <MessageBarBody>{STALE_STATEMENTS_MESSAGE}</MessageBarBody>
              <MessageBarActions>
                <Button appearance="primary" aria-label="Try again to load the statements" onClick={retryKeepingFocus}>
                  Try again
                </Button>
              </MessageBarActions>
            </MessageBar>
          )}
          <div ref={tableAreaRef} className="account-screen__grid-scroll">
            <Table className={tracksPartPayments ? 'data-table data-table--fit-content' : 'data-table'} aria-label="Statements">
              <TableHeader>
                <TableRow>
                  {columns.map((column) => (
                    <SortableColumnHeader
                      key={column.key}
                      label={column.header}
                      columnKey={column.key}
                      numeric={column.numeric}
                      sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                      onSort={requestSort}
                    />
                  ))}
                  <ActionsColumnHeader className="data-table__col--action-wide" />
                </TableRow>
              </TableHeader>
              <TableBody>
                {isLoading ? (
                  <TableRow>
                    <TableCell colSpan={columnCount}>
                      <Skeleton aria-label="Loading statements" className="account-screen__grid-skeleton">
                        <SkeletonItem />
                        <SkeletonItem />
                        <SkeletonItem />
                      </Skeleton>
                    </TableCell>
                  </TableRow>
                ) : sortedRows.length === 0 ? (
                  <TableRow>
                    <TableCell className="data-table__cell--message" colSpan={columnCount}>
                      No statements yet.
                    </TableCell>
                  </TableRow>
                ) : (
                  sortedRows.map((statement) => {
                    const viewed = isViewed(statement)
                    return (
                      <TableRow
                        key={`${statement.year}-${statement.month}`}
                        ref={viewed ? viewedRowRef : undefined}
                        aria-current={viewed ? 'true' : undefined}
                        className={viewed ? 'account-screen__row--viewed' : undefined}
                      >
                        {columns.map((column) => (
                          <DataTableCell
                            key={column.key}
                            label={column.header}
                            className={column.numeric ? 'data-table__col--numeric' : undefined}
                          >
                            {column.render(statement, { ...rowContext, isViewed: viewed })}
                          </DataTableCell>
                        ))}
                        <TableCell className="data-table__col--action-wide">
                          {canAct && (
                            <div className="data-table__actions-cell">
                              <StatementRowActions
                                statement={statement}
                                cardStatements={cardStatements}
                                canPay={!tracksPartPayments}
                                disabled={isFormSaving}
                                openFormFrom={openFormFrom}
                              />
                            </div>
                          )}
                        </TableCell>
                      </TableRow>
                    )
                  })
                )}
              </TableBody>
            </Table>
          </div>
          {tracksPartPayments && !isLoading && <DashLegend meanings={trackedDashMeanings(statements)} />}
        </>
      )}
      <ConfirmDialog
        open={unmark !== null}
        title={unmarkDialog?.title ?? ''}
        message={unmarkDialog?.message ?? ''}
        confirmLabel={unmarkDialog?.confirmLabel}
        cancelLabel={unmarkDialog && !unmarkDialog.confirmLabel ? 'Close' : 'Cancel'}
        isBusy={unmark?.isBusy ?? false}
        error={unmark?.error}
        onConfirm={confirmUnmark}
        onCancel={cancelUnmark}
      />
    </>
  )
}
