import { useEffect, useLayoutEffect, useRef } from 'react'
import { Button, MessageBar, MessageBarActions, MessageBarBody, Skeleton, SkeletonItem, Spinner, Tab, Text } from '@fluentui/react-components'
import { Link, useNavigate } from 'react-router-dom'
import type { AccountDetailDto, AccountTransactionDto, AccountTransactionOperationDto } from '../api/types'
import PageTabList from '../components/PageTabList'
import { useTabPanel } from '../hooks/useTabPanel'
import AccountActionBar from '../components/AccountActionBar'
import ActionErrorAlert from '../components/ActionErrorAlert'
import { canTransfer, deleteConfirmation, deletedMessage, formActionsOf, isCreditRefund, isTransferAction, needsFormOptions, operationDeleteConfirmation, operationPath, opensOnScreen, recordNoun, rowKey, type PotOperationNoun } from '../components/accountActions'
import AccountHeader from '../components/AccountHeader'
import AccountTransactionsGrid from '../components/AccountTransactionsGrid'
import AllAccountTransactionsGrid from '../components/AllAccountTransactionsGrid'
import CardBreakdownPanel from '../components/CardBreakdownPanel'
import CardCreditRefundForm from '../components/CardCreditRefundForm'
import ExternalPaymentForm from '../components/ExternalPaymentForm'
import CardStatementsTab from '../components/CardStatementsTab'
import type { MinimumPaymentRule } from '../components/statementColumns'
import BalanceAdjustmentForm from '../components/BalanceAdjustmentForm'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import DiscardChangesDialog from '../components/DiscardChangesDialog'
import EditMovementForm from '../components/EditMovementForm'
import ErrorState from '../components/ErrorState'
import ExpenseForm from '../components/ExpenseForm'
import IncomeForm from '../components/IncomeForm'
import ManagePotsDialog from '../components/ManagePotsDialog'
import MoveChargeForm from '../components/MoveChargeForm'
import PayCardStatementForm from '../components/PayCardStatementForm'
import PayRecurringBillForm from '../components/PayRecurringBillForm'
import PotDepositForm from '../components/PotDepositForm'
import PotWithdrawalForm from '../components/PotWithdrawalForm'
import PotsTab from '../components/PotsTab'
import RecordCardPaymentForm from '../components/RecordCardPaymentForm'
import RefundApplicationPanel from '../components/RefundApplicationPanel'
import SettlementEntryForm from '../components/SettlementEntryForm'
import TransferForm from '../components/TransferForm'
import { useAccountActionForms } from '../hooks/useAccountActionForms'
import { FORM_OPTIONS_LOAD_ERROR, useAccountFormOptions } from '../hooks/useAccountFormOptions'
import { useAccountRowDelete } from '../hooks/useAccountRowDelete'
import { ACCOUNT_LOAD_ERROR, useAccountScreen, type AccountScreenTab } from '../hooks/useAccountScreen'
import { useCanSave } from '../context/AccessContext'
import { useAllAccountTransactions } from '../hooks/useAllAccountTransactions'
import { useCardBreakdown } from '../hooks/useCardBreakdown'
import { useCardStatements } from '../hooks/useCardStatements'
import { useConfirmCharge } from '../hooks/useConfirmCharge'
import { OPERATION_LOAD_ERROR, OPERATION_NOT_FOUND, useOperationRoute } from '../hooks/useOperationRoute'
import { POTS_LOAD_ERROR, usePots } from '../hooks/usePots'
import { useRowEditRoute } from '../hooks/useRowEditRoute'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { useSuccessToast } from '../hooks/useSuccessToast'
import { formatLongMonthYear } from '../utils/formatters'
import { settlementCounterparty } from '../utils/settlementBalance'
import './AccountScreenPage.css'

const FORM_AREA_ID = 'account-screen-form'
const EDITED_ROW_UNAVAILABLE = 'This transaction is no longer in this month or can no longer be edited.'

function minimumPaymentRuleOf(account: AccountDetailDto | null): MinimumPaymentRule | null {
  if (account?.lowestMinimumPayment == null) return null
  return { percentage: account.minimumPaymentPercentage ?? null, lowestAmount: account.lowestMinimumPayment }
}

export default function AccountScreenPage() {
  const screen = useAccountScreen()
  const navigate = useNavigate()
  const { account, hasPots, hasParticipants, supportsRoundUp, supportsCashback } = screen
  const canSave = useCanSave()
  const allowedActions = canSave ? (account?.allowedActions ?? []) : []
  const openedOperationId = canSave ? screen.operationId : null
  const usesFormOptions = openedOperationId !== null || formActionsOf(allowedActions).some(needsFormOptions)
  const formOptions = useAccountFormOptions(usesFormOptions, account && canTransfer(allowedActions) ? account.id : null)
  const { showSuccess } = useSuccessToast()
  const isRefreshAfterSavePending = useRef(false)
  const pots = usePots(hasPots ? screen.accountId : null, screen.year, screen.month)
  const showsAllTransactions = screen.tab === 'all'
  const allTransactions = useAllAccountTransactions(showsAllTransactions ? screen.accountId : null)
  const isShownListLoading = showsAllTransactions ? allTransactions.isLoading : screen.isLoading
  const shownRows = showsAllTransactions ? allTransactions.rows : screen.transactions
  const isTrackedCard = account?.tracksPartPayments ?? false
  const cardBreakdown = useCardBreakdown(account?.tracksPartPayments ? account.id : null)
  const showLinkedRow = cardBreakdown.isLoading ? null : screen.showLinkedRow
  const notifySaved = (message: string) => {
    isRefreshAfterSavePending.current = true
    const refreshed = Promise.all([screen.refreshSilently(), allTransactions.refresh()])
    void pots.refresh()
    void cardBreakdown.refresh()
    showSuccess(message)
    return refreshed.then(() => {})
  }
  const isCard = account?.hasStatements ?? false
  const isAccountActive = account?.isActive ?? false
  const hasTabs = screen.tabs.length > 0
  const keepsGridHeight = isTrackedCard || showsAllTransactions || (!isCard && !hasPots)
  const activeTab = screen.tab
  const tabPanel = useTabPanel(activeTab)
  const cardStatements = useCardStatements(isCard && activeTab === 'statements' ? screen.accountId : null, notifySaved)
  const forms = useAccountActionForms(
    screen.accountId,
    account,
    formOptions.options,
    { year: screen.year, month: screen.month },
    (message) => {
      notifySaved(message)
      cardStatements.retry()
    },
    { isDirty: cardStatements.isFormDirty, close: cardStatements.closeForms },
    { accounts: screen.accounts, hasPots },
  )
  const {
    expenseForm,
    incomeForm,
    adjustmentForm,
    transferForm,
    payBillForm,
    payStatementForm,
    recordPaymentForm,
    creditRefundForm,
    moveForm,
    potTransactionForm,
    depositForm,
    withdrawalForm,
    settlementEntryForm,
    paymentForm,
    refundApplication,
    operationDelete,
    isManagePotsOpen,
    closeManagePots,
    discardPrompt,
    lockedBank,
    lockedCard,
    isAccountCurrent,
    activeAction,
    formAreaRef,
    openAction,
    openRowEdit,
    openRowMove,
    openRowRefund,
    closeActiveForm,
    closeFormsOf,
    closeFormOfRemovedRow,
    guardChange,
  } = forms
  const followLink = (path: string) => guardChange(() => screen.followLink(path))
  const operationRoute = useOperationRoute(
    openedOperationId,
    hasPots ? screen.accountId : null,
    isAccountCurrent && formOptions.isReady,
    forms.isOperationFormOpen,
    forms.openOperation,
    screen.clearOperation,
  )
  const isRowEditDisabled = (row: AccountTransactionDto) =>
    !isAccountCurrent || (!row.settlement && !row.operation && (row.movement ? pots.data === null : !formOptions.isReady))
  const rowEditRoute = useRowEditRoute({
    rows: screen.transactions,
    keyOf: rowKey,
    isLoaded: isAccountCurrent && !screen.isLoading,
    isEditable: (row) => row.canEdit,
    isEditDisabled: isRowEditDisabled,
    open: (row) => openRowEdit(row, null),
  })
  const transactionsHeadingRef = useRef<HTMLHeadingElement | null>(null)
  const focusedLinkRef = useRef<string | null>(null)
  const transactionsRegionRef = useRef<HTMLElement | null>(null)
  // Must run before the post-save effect below, or a deleted row's focus goes to the heading instead of its neighbour.
  const recordRowFocus = useRowFocusRecovery(transactionsRegionRef, transactionsHeadingRef, isShownListLoading)
  const rowDelete = useAccountRowDelete((row) => {
    closeFormsOf(row)
    if (isCreditRefund(row)) payStatementForm.retry()
    notifySaved(deletedMessage(row))
  })
  const chargeConfirm = useConfirmCharge(showsAllTransactions ? allTransactions.firstBatch : activeTab === 'transactions' ? screen.transactions : null, () => notifySaved('Charge confirmed'))
  const deleteKind = rowDelete.row?.kind ?? ''
  const gridColumns =
    hasParticipants && account
      ? ({ columns: 'settlement', otherParticipant: settlementCounterparty(account), showsConverted: account.currentBalances.length > 1 } as const)
      : hasPots
        ? ({ columns: 'pots' } as const)
        : ({ columns: 'account', showsRoundUp: supportsRoundUp, showsCashback: supportsCashback } as const)

  const columnsAndActions = {
    ...gridColumns,
    accountId: screen.accountId,
    dateHeader: isCard ? 'Purchased' : 'Date',
    isEditDisabled: isRowEditDisabled,
    onEdit: openRowEdit,
    onDelete: rowDelete.requestDelete,
    accountIsActive: isAccountActive,
    onMove: isCard ? openRowMove : undefined,
    isMoveDisabled: !isAccountCurrent,
    onApplyRefund: isTrackedCard ? openRowRefund : undefined,
    onConfirmCharge: lockedCard?.tracksPendingCharges ? (chargeId: string) => guardChange(() => chargeConfirm.confirm(chargeId)) : undefined,
    confirmingChargeId: chargeConfirm.confirmingId,
    onOpenStatement: followLink,
    onOpenOperation: (operation: AccountTransactionOperationDto, button: HTMLButtonElement) =>
      forms.followOperation(operation.operationId, button, () => {
        if (showsAllTransactions && opensOnScreen(operation, screen.accountId)) screen.openOperation(operation.operationId)
        else void navigate(operationPath(operation, screen.accountId))
      }),
    onDeleteOperation: ({ operationId }: AccountTransactionOperationDto, noun: PotOperationNoun) => operationDelete.request({ operationId, noun }),
  }

  useEffect(() => {
    if (!isRefreshAfterSavePending.current) return
    isRefreshAfterSavePending.current = false
    if (!showsAllTransactions) closeFormOfRemovedRow(screen.transactions)
    if (document.activeElement !== document.body) return
    if (transactionsHeadingRef.current) transactionsHeadingRef.current.focus()
    else forms.restoreFocus()
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs only when a refresh brings new rows
  }, [shownRows])

  // A layout effect, so the heading takes focus before the grid scrolls to the linked charge, not after.
  useLayoutEffect(() => {
    if (screen.linkKey === null || screen.linkKey === focusedLinkRef.current || !transactionsHeadingRef.current) return
    focusedLinkRef.current = screen.linkKey
    transactionsHeadingRef.current.focus()
  }, [screen.linkKey, screen.error, activeTab, isAccountCurrent])

  if (screen.isNotFound) {
    return (
      <div className="account-screen">
        <p role="alert">This account does not exist.</p>
        <Link to="/cashflow/accounts">Go to Accounts</Link>
      </div>
    )
  }

  if (screen.error && !account) {
    return (
      <div className="account-screen">
        <ErrorState message={ACCOUNT_LOAD_ERROR} onRetry={screen.retry} />
      </div>
    )
  }

  return (
    <div className="account-screen">
      {account ? (
        <AccountHeader
          account={account}
          hasParticipants={hasParticipants}
          accounts={screen.accounts}
          selectedAccountId={screen.accountId}
          monthInputValue={screen.monthInputValue}
          showsMonthPicker={!showsAllTransactions}
          isBusy={screen.isLoading}
          onMonthChange={(value) => guardChange(() => screen.setMonthInputValue(value))}
          onAccountSelect={(accountId) => guardChange(() => screen.selectAccount(accountId))}
        />
      ) : (
        <Skeleton aria-label="Loading account" className="account-screen__header-skeleton">
          <SkeletonItem size={32} />
          <SkeletonItem size={16} />
        </Skeleton>
      )}

      {account && isTrackedCard && (
        <CardBreakdownPanel
          resource={cardBreakdown}
          accountId={account.id}
          onFollowLink={followLink}
        />
      )}

      {account && (
        <AccountActionBar
          allowedActions={allowedActions}
          activeAction={activeAction}
          formAreaId={FORM_AREA_ID}
          disabledReasons={account.disabledActions}
          isActionDisabled={(action) =>
            !isAccountCurrent ||
            (needsFormOptions(action) && !formOptions.isReady) ||
            (isTransferAction(action) && !formOptions.areCounterpartsReady) ||
            (action === 'ManagePots' && pots.data === null)
          }
          onAction={openAction}
        />
      )}

      {formOptions.error && usesFormOptions && (
        <ErrorState message={FORM_OPTIONS_LOAD_ERROR} onRetry={formOptions.retry} />
      )}

      <div id={FORM_AREA_ID} ref={formAreaRef} className="account-screen__form-area">
        {operationRoute.isLoading && (
          <div role="status">
            <Spinner size="tiny" labelPosition="after" label="Loading the deposit or withdrawal…" />
          </div>
        )}
        {operationRoute.error && <ErrorState message={OPERATION_LOAD_ERROR} onRetry={operationRoute.retry} />}
        {(operationRoute.isNotFound || rowEditRoute.isUnavailable) && (
          <MessageBar role="alert" intent="error">
            <MessageBarBody>{operationRoute.isNotFound ? OPERATION_NOT_FOUND : EDITED_ROW_UNAVAILABLE}</MessageBarBody>
            <MessageBarActions>
              <Button
                appearance="primary"
                onClick={() => {
                  if (operationRoute.isNotFound) screen.clearOperation()
                  else rowEditRoute.dismiss()
                  forms.restoreFocus()
                }}
              >
                Dismiss
              </Button>
            </MessageBarActions>
          </MessageBar>
        )}
        {depositForm.isOpen && (
          <PotDepositForm
            form={depositForm}
            banks={formOptions.options.banks}
            incomeSources={formOptions.options.incomeSources}
            onFromIncome={forms.openDepositFromIncome}
            onDelete={() => depositForm.operationId && operationDelete.request({ operationId: depositForm.operationId, noun: 'deposit' })}
            onCancel={closeActiveForm}
          />
        )}
        {withdrawalForm.isOpen && (
          <PotWithdrawalForm
            form={withdrawalForm}
            banks={formOptions.options.banks}
            lockedBank={lockedBank}
            lockedCard={lockedCard}
            onDelete={() => withdrawalForm.operationId && operationDelete.request({ operationId: withdrawalForm.operationId, noun: 'withdrawal' })}
            onCancel={closeActiveForm}
          />
        )}
        {settlementEntryForm.isOpen && <SettlementEntryForm form={settlementEntryForm} onCancel={closeActiveForm} />}
        {expenseForm.isOpen && (
          <ExpenseForm
            isEditing={expenseForm.isEditing}
            date={expenseForm.date}
            description={expenseForm.description}
            value={expenseForm.value}
            categoryId={expenseForm.categoryId}
            paymentSource={expenseForm.paymentSource}
            creditCardId={expenseForm.creditCardId}
            creditCardName={expenseForm.creditCardName}
            invoiceDate={expenseForm.invoiceDate}
            invoiceMonthMovedFrom={expenseForm.invoiceMonthMovedFrom}
            roundUpAmount={expenseForm.roundUpAmount}
            cashbackAmount={expenseForm.cashbackAmount}
            cashbackRate={expenseForm.cashbackRate}
            showsCashbackField={expenseForm.showsCashbackField}
            countsAsTithe={expenseForm.countsAsTithe === 'true'}
            isPending={expenseForm.isPending}
            showsPendingCheckbox={expenseForm.showsPendingCheckbox}
            offer={expenseForm.offer}
            paymentMode={expenseForm.paymentMode}
            banks={formOptions.options.banks}
            categories={formOptions.options.categories}
            savedCategory={expenseForm.savedCategory}
            isRefund={expenseForm.isRefund}
            isSettled={expenseForm.isSettled}
            isSaving={expenseForm.isSaving}
            lockedBank={lockedBank}
            lockedCard={lockedCard}
            saveError={expenseForm.saveError}
            saveErrorFields={expenseForm.saveErrorFields}
            onFieldChange={expenseForm.setField}
            onSave={expenseForm.submit}
            onCancel={closeActiveForm}
          />
        )}
        {moveForm.isOpen && <MoveChargeForm moveForm={moveForm} onCancel={closeActiveForm} />}
        {potTransactionForm.edit && (
          <EditMovementForm
            title="Edit pot transaction"
            potLabel="Pot"
            bucketId={potTransactionForm.edit.values.editMovementBucketId}
            amount={potTransactionForm.edit.values.editMovementAmount}
            date={potTransactionForm.edit.values.editMovementDate}
            description={potTransactionForm.edit.values.editMovementDescription}
            currency={account?.currency ?? ''}
            buckets={pots.data?.pots ?? []}
            isSaving={potTransactionForm.edit.isSaving}
            error={potTransactionForm.edit.error}
            errorFields={potTransactionForm.edit.errorFields}
            onFieldChange={potTransactionForm.setField}
            onSave={potTransactionForm.submit}
            onCancel={closeActiveForm}
          />
        )}
        {incomeForm.isIncomeFormOpen && (
          <IncomeForm
            isEditing={incomeForm.isIncomeEditing}
            date={incomeForm.incomeDate}
            incomeSource={incomeForm.incomeSource}
            grossValue={incomeForm.incomeGrossValue}
            netValue={incomeForm.incomeNetValue}
            bank={incomeForm.incomeBank}
            description={incomeForm.incomeDescription}
            splitToReserve={incomeForm.incomeSplitToReserve === 'true'}
            potsAccountId={incomeForm.incomePotsAccountId}
            potsAccounts={incomeForm.potsAccounts}
            potsAccountsStatus={incomeForm.potsAccountsStatus}
            onRetryPotsAccounts={incomeForm.retryPotsAccounts}
            funding={incomeForm.incomeFunding}
            banks={formOptions.options.banks}
            incomeSources={incomeForm.incomeSourceChoices}
            isInterest={incomeForm.isInterestForm}
            isSaving={incomeForm.isSavingIncome}
            lockedBank={incomeForm.incomeLockedBank}
            saveError={incomeForm.saveIncomeError}
            saveErrorFields={incomeForm.saveIncomeErrorFields}
            onFieldChange={incomeForm.setIncomeField}
            onSave={incomeForm.submitIncome}
            onCancel={closeActiveForm}
          />
        )}
        {transferForm.isOpen && (
          <TransferForm
            isEditing={transferForm.isEditing}
            date={transferForm.date}
            sourceBank={transferForm.sourceBank}
            destinationBank={transferForm.destinationBank}
            amount={transferForm.amount}
            destinationAmount={transferForm.destinationAmount}
            sourceCurrency={transferForm.sourceCurrency}
            destinationCurrency={transferForm.destinationCurrency}
            note={transferForm.note}
            banks={transferForm.counterpartOptions}
            lockedSide={transferForm.lockedSide}
            isSaving={transferForm.isSaving}
            saveError={transferForm.saveError}
            saveErrorFields={transferForm.saveErrorFields}
            onFieldChange={transferForm.setField}
            onSave={transferForm.submit}
            onCancel={closeActiveForm}
          />
        )}
        {payBillForm.isOpen && lockedBank && (
          <PayRecurringBillForm
            bills={payBillForm.bills}
            isLoadingBills={payBillForm.isLoadingBills}
            billsError={payBillForm.billsError}
            billId={payBillForm.billId}
            values={payBillForm.values}
            categories={formOptions.options.categories}
            lockedBank={lockedBank}
            isSaving={payBillForm.isSaving}
            saveError={payBillForm.saveError}
            fieldErrors={payBillForm.fieldErrors}
            billError={payBillForm.billError}
            onRetryBills={payBillForm.retryBills}
            onSelectBill={payBillForm.selectBill}
            onFieldChange={payBillForm.setField}
            onSave={payBillForm.submit}
            onCancel={closeActiveForm}
          />
        )}
        {payStatementForm.isOpen && lockedBank && (
          <PayCardStatementForm payForm={payStatementForm} lockedBank={lockedBank} onCancel={closeActiveForm} />
        )}
        {recordPaymentForm.isOpen && <RecordCardPaymentForm paymentForm={recordPaymentForm} onCancel={closeActiveForm} />}
        {creditRefundForm.isOpen && <CardCreditRefundForm refundForm={creditRefundForm} onCancel={closeActiveForm} />}
        {paymentForm.isOpen && <ExternalPaymentForm form={paymentForm} onCancel={closeActiveForm} />}
        {refundApplication.isOpen && <RefundApplicationPanel panel={refundApplication} onClose={() => discardPrompt.confirmDiscard(closeActiveForm)} />}
        {adjustmentForm.isOpen && (
          <BalanceAdjustmentForm
            isEditing={adjustmentForm.isEditing}
            bankName={adjustmentForm.bankName}
            bankDisplayName={adjustmentForm.bankDisplayName}
            banks={formOptions.options.banks}
            currentBalance={adjustmentForm.currentBalance}
            date={adjustmentForm.date}
            targetBalance={adjustmentForm.targetBalance}
            note={adjustmentForm.note}
            isSaving={adjustmentForm.isSaving}
            saveError={adjustmentForm.saveError}
            saveErrorFields={adjustmentForm.saveErrorFields}
            savedDelta={adjustmentForm.savedDelta}
            isBankLocked
            currency={account?.currency}
            balanceLabel={`Balance at end of ${formatLongMonthYear(screen.year, screen.month)}`}
            onFieldChange={adjustmentForm.setField}
            onSave={adjustmentForm.submit}
            onCancel={closeActiveForm}
          />
        )}
      </div>

      {hasTabs && (
        <PageTabList
          aria-label={isCard ? 'Card views' : hasPots ? 'Pots views' : 'Account views'}
          selectedValue={activeTab}
          onTabSelect={(_, data) => guardChange(() => screen.setTab(data.value as AccountScreenTab))}
        >
          {screen.tabs.map((tab) => (
            <Tab key={tab.value} value={tab.value} {...tabPanel.tabProps(tab.value)}>
              {tab.label}
            </Tab>
          ))}
        </PageTabList>
      )}

      <section
        {...(hasTabs ? tabPanel.panelProps : { 'aria-labelledby': 'account-screen-transactions' })}
        ref={transactionsRegionRef}
        className={`account-screen__transactions${keepsGridHeight ? ' account-screen__transactions--keeps-height' : ''}`}
        onFocus={activeTab === 'statements' || activeTab === 'pots' ? undefined : recordRowFocus}
      >
        {!isAccountCurrent && !screen.error ? (
          <Skeleton aria-label="Loading account details" className="account-screen__grid-skeleton">
            <SkeletonItem />
            <SkeletonItem />
            <SkeletonItem />
          </Skeleton>
        ) : screen.error ? (
          <ErrorState message={ACCOUNT_LOAD_ERROR} onRetry={screen.retry} />
        ) : activeTab === 'statements' ? (
          <CardStatementsTab
            key={screen.accountId}
            cardStatements={cardStatements}
            viewedYear={screen.year}
            viewedMonth={screen.month}
            currency={account?.currency ?? 'GBP'}
            tracksPartPayments={isTrackedCard}
            minimumPaymentRule={minimumPaymentRuleOf(account)}
            canAct={isAccountActive}
            linkKey={screen.linkKey}
            showLinkedRow={showLinkedRow}
            guardChange={guardChange}
          />
        ) : activeTab === 'pots' ? (
          <PotsTab
            summary={pots.data}
            hasError={pots.error !== null}
            onRetry={pots.retry}
            year={screen.year}
            month={screen.month}
          />
        ) : (
          <>
            <Text as="h2" id="account-screen-transactions" ref={transactionsHeadingRef} tabIndex={-1} size={400} weight="semibold">
              {showsAllTransactions ? 'All transactions' : 'Transactions'}
            </Text>
            {pots.error && <ErrorState message={POTS_LOAD_ERROR} onRetry={pots.retry} />}
            <ActionErrorAlert message={chargeConfirm.error} />
            {showsAllTransactions ? (
              <AllAccountTransactionsGrid
                key={screen.accountId}
                {...columnsAndActions}
                allTransactions={allTransactions}
                emptyMessage="This account has no transactions."
              />
            ) : (
              <AccountTransactionsGrid
                key={`${screen.accountId}-${screen.lastLinkKey}`}
                {...columnsAndActions}
                transactions={screen.transactions}
                highlightedChargeId={screen.chargeId}
                showLinkedRow={showLinkedRow}
                isLoading={screen.isLoading}
                emptyMessage={`No transactions in ${formatLongMonthYear(screen.year, screen.month)}.`}
              />
            )}
          </>
        )}
      </section>

      <ConfirmDeleteDialog
        open={rowDelete.isOpen}
        entityLabel={recordNoun(deleteKind)}
        message={rowDelete.row ? deleteConfirmation(rowDelete.row) : ''}
        isBusy={rowDelete.isDeleting}
        error={rowDelete.error}
        onConfirm={rowDelete.confirm}
        onCancel={rowDelete.cancel}
      />

      <ConfirmDeleteDialog
        open={operationDelete.isOpen}
        entityLabel={operationDelete.target?.noun ?? ''}
        message={operationDelete.target ? operationDeleteConfirmation(operationDelete.target.noun) : ''}
        isBusy={operationDelete.isDeleting}
        error={operationDelete.error}
        onConfirm={operationDelete.confirm}
        onCancel={operationDelete.cancel}
      />

      {isManagePotsOpen && account && (
        <ManagePotsDialog
          potsAccountId={account.id}
          accountName={account.name}
          initialPots={pots.data?.pots ?? []}
          onSaved={() => {
            closeManagePots()
            notifySaved('Pots saved')
          }}
          onClose={closeManagePots}
        />
      )}

      <DiscardChangesDialog
        open={discardPrompt.isPromptOpen}
        onKeepEditing={discardPrompt.keepEditing}
        onDiscard={discardPrompt.discard}
      />
    </div>
  )
}
