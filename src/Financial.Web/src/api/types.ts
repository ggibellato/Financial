import type { components } from './generated/openapi'

type Schema<Name extends keyof components['schemas']> = DeepRequired<components['schemas'][Name]>

/**
 * The generated schema marks a property optional whenever the backend's OpenAPI generator didn't infer
 * it as required (mainly non-nullable value types - see OpenApiContractTests for why), even though every
 * DTO property is always present on the wire. `Required<T>` is shallow, so a plain alias would still leave
 * every nested object/array (e.g. AssetDetailsDto.transactions[*].quantity) optional one level down; this
 * recurses so the whole tree matches the "every key present, nullability via `| null`" shape this file
 * used before codegen.
 */
type DeepRequired<T> = T extends (infer Item)[]
  ? DeepRequired<Item>[]
  : T extends object
    ? { [Key in keyof T]-?: DeepRequired<T[Key]> }
    : T

export type NodeType = 'Asset' | 'Portfolio' | 'Broker'

export type BankOption = Pick<AccountDto, 'id' | 'name' | 'isActive' | 'roundUpEnabled'> &
  Partial<Pick<AccountDto, 'cashbackEnabled' | 'cashbackRatePercent'>>

export type PositionType = Schema<'PositionType'>

export type InvestmentScope = 'active' | 'historic'

export type Currency = 'BRL' | 'GBP' | 'USD'

export type BrokerCurrencyFilter = 'ALL' | Currency

export interface SelectedNode {
  nodeType: NodeType
  brokerName: string
  portfolioName?: string
  assetName?: string
  ticker?: string
  exchange?: string
  currency?: string
  positionType?: PositionType
  assetClass?: string
  isTrackedByBalance?: boolean
  /** For a portfolio: how many assets it holds, so an empty one can be offered for deletion. */
  assetCount?: number
}

export interface SelectedNodeContextValue {
  selectedNode: SelectedNode | null
  setSelectedNode: (node: SelectedNode | null) => void
  scope: InvestmentScope
  /** Re-fetches the navigation tree. The tree is built from a snapshot, so it does not observe a move. */
  reload: () => void
  /** Bumped by reload(); the tree re-fetches when it changes. */
  reloadToken: number
}

export type TreeNodeDto = Schema<'TreeNodeDTO'>
export type BrokerDto = Schema<'BrokerDTO'>
export type BrokerCreateDto = Schema<'BrokerCreateDTO'>
export type SetCostBasisMethodRequestDto = Schema<'SetCostBasisMethodRequestDTO'>
export type BrokerUpdateDto = Schema<'BrokerUpdateDTO'>
export type PortfolioDto = Schema<'PortfolioDTO'>
export type PortfolioCreateDto = Schema<'PortfolioCreateDTO'>
export type PortfolioUpdateDto = Schema<'PortfolioUpdateDTO'>
export type TransactionDto = Schema<'TransactionDTO'>
export type TransactionSummaryItemDto = Schema<'TransactionSummaryItemDTO'>
export type CreditDto = Schema<'CreditDTO'>
export type FxRateSnapshotDto = Schema<'FxRateSnapshotDTO'>
export type ReportingCurrencySettingDto = Schema<'ReportingCurrencySettingDTO'>
export type SetReportingCurrencyEnabledRequestDto = Schema<'SetReportingCurrencyEnabledRequestDTO'>
export type AssetPriceSnapshotDto = Schema<'AssetPriceSnapshotDTO'>
export type AssetDetailsDto = Schema<'AssetDetailsDTO'>
export type CostBasisMethod = Schema<'CostBasisMethod'>
export type RealisedGainDto = Schema<'RealisedGainDTO'>
export type OpenLotDto = Schema<'OpenLotDTO'>
export type ArchiveAssetRequestDto = Schema<'ArchiveAssetRequestDTO'>
export type MoveAssetRequestDto = Schema<'MoveAssetRequestDTO'>
export type AssetAdminDto = Schema<'AssetAdminDTO'>
export type AssetAdminCreateDto = Schema<'AssetAdminCreateDTO'>
export type AssetAdminUpdateDto = Schema<'AssetAdminUpdateDTO'>
export type SpecificLotAllocationDto = Schema<'SpecificLotAllocationDTO'>
export type TransactionCreateDto = Schema<'TransactionCreateDTO'>
export type TransactionUpdateDto = Schema<'TransactionUpdateDTO'>
export type TransactionDeleteDto = Schema<'TransactionDeleteDTO'>
export type TransactionTypeEffectDto = Schema<'TransactionTypeEffectDTO'>
export type WithdrawalPreviewRequestDto = Schema<'WithdrawalPreviewRequestDTO'>
export type WithdrawalPreviewDto = Schema<'WithdrawalPreviewDTO'>
export type CreditCreateDto = Schema<'CreditCreateDTO'>
export type CreditUpdateDto = Schema<'CreditUpdateDTO'>
export type CreditDeleteDto = Schema<'CreditDeleteDTO'>
export type SetAssetPriceDto = Schema<'SetAssetPriceDTO'>
export type DeleteAssetPriceDto = Schema<'DeleteAssetPriceDTO'>
export type DividendHistoryItemDto = Schema<'DividendHistoryItemDTO'>
export type DividendYearTotalDto = Schema<'DividendYearTotalDTO'>
export type DividendSummaryDto = Schema<'DividendSummaryDTO'>
export type AssetPriceDto = Schema<'AssetPriceDTO'>
export type AssetPriceOnDateDto = Schema<'AssetPriceOnDateDTO'>
export type PriceLookupIssue = NonNullable<Schema<'PriceLookupIssue'>>
export type AssetPriceSeriesDto = Schema<'AssetPriceSeriesDTO'>
export type AssetPricePointDto = Schema<'AssetPricePointDTO'>
export type FundQuotaRecalculationDto = Schema<'FundQuotaRecalculationDTO'>
export type FundQuotaPurchaseDto = Schema<'FundQuotaPurchaseDTO'>
export type AggregatedSummaryDto = Schema<'AggregatedSummaryDTO'>
export type PortfolioBreakdownItemDto = Schema<'PortfolioBreakdownItemDTO'>
export type BrokerHoldingsDto = Schema<'BrokerHoldingsDTO'>
export type HoldingsGroupDto = Schema<'HoldingsGroupDTO'>
export type HoldingsSegmentDto = Schema<'HoldingsSegmentDTO'>
export type ArcaAllocationDto = Schema<'ArcaAllocationDTO'>
export type BrokerArcaDto = Schema<'BrokerArcaDTO'>
export type MonthStartColumnDto = Schema<'MonthStartColumnDTO'>
export type MonthStartValueDto = Schema<'MonthStartValueDTO'>
export type HoldingRowDto = Schema<'HoldingRowDTO'>
export type HoldingsTotalsDto = Schema<'HoldingsTotalsDTO'>
export type WatchlistItemDto = Schema<'WatchlistItemDTO'>
export type PriceCheckAssetDto = Schema<'PriceCheckAssetDTO'>
export type PriceCheckQuoteDto = Schema<'PriceCheckQuoteDTO'>
export type CheckedPriceDto = Schema<'CheckedPriceDTO'>
export type SaveCheckedPricesDto = Schema<'SaveCheckedPricesDTO'>
export type SaveCheckedPricesResultDto = Schema<'SaveCheckedPricesResultDTO'>
export type PortfolioAssetSummaryItemDto = Schema<'PortfolioAssetSummaryItemDTO'>
export type PortfolioDashboardDto = Schema<'PortfolioDashboardDTO'>
export type AllocationBreakdownDto = Schema<'AllocationBreakdownDTO'>
export type DataQualityReportDto = Schema<'DataQualityReportDTO'>
export type UpcomingIncomeDto = Schema<'UpcomingIncomeDTO'>
export type PotBalanceDto = Schema<'PotBalanceDTO'>
export type PotsSummaryDto = Schema<'PotsSummaryDTO'>
export type PotUpdateDto = Schema<'PotUpdateDTO'>
export type PotsUpdateDto = Schema<'PotsUpdateDTO'>
export type FundingLineDto = Schema<'FundingLineDTO'>
export type PotDepositRequestDto = Schema<'PotDepositRequestDTO'>
export type PotWithdrawalRequestDto = Schema<'PotWithdrawalRequestDTO'>
export type PotOperationDto = Schema<'PotOperationDTO'>
export type AccountTransactionOperationDto = Schema<'AccountTransactionOperationDTO'>
export type ReserveMovementDto = Schema<'ReserveMovementDTO'>
export type ReserveMovementUpdateDto = Schema<'ReserveMovementUpdateDTO'>
export type RecurringBillDto = Schema<'RecurringBillDTO'>
export type RecurringBillPaymentExpenseDto = Schema<'RecurringBillPaymentExpenseDTO'>
export type RecurringBillCreateDto = Schema<'RecurringBillCreateDTO'>
export type RecurringBillUpdateDto = Schema<'RecurringBillUpdateDTO'>
export type RecurringBillStatusUpdateDto = Schema<'RecurringBillStatusUpdateDTO'>
export type RecurringBillMarkPaidDto = Schema<'RecurringBillMarkPaidDTO'>
export type ExpenseDto = Schema<'ExpenseDTO'>
export type ExpenseCreateDto = Schema<'ExpenseCreateDTO'>
export type ExpenseUpdateDto = Schema<'ExpenseUpdateDTO'>
export type MoveChargeToStatementDto = Schema<'MoveChargeToStatementDTO'>
export type IncomeSourceDto = Schema<'IncomeSourceDTO'>
export type IncomeSourceCreateDto = Schema<'IncomeSourceCreateDTO'>
export type IncomeSourceUpdateDto = Schema<'IncomeSourceUpdateDTO'>
export type CategoryDto = Schema<'CategoryDTO'>
export type CategoryCreateDto = Schema<'CategoryCreateDTO'>
export type CategoryUpdateDto = Schema<'CategoryUpdateDTO'>
export type AccountDto = Schema<'AccountDTO'>
export type AccountTemplateDto = Schema<'AccountTemplateDTO'>
export type AccountCreateDto = Schema<'AccountCreateDTO'>
export type AccountUpdateDto = Schema<'AccountUpdateDTO'>
export type AccountDetailDto = Schema<'AccountDetailDTO'>
export type SavingsTermsDto = Schema<'SavingsTermsDTO'>
export type SavingsSummaryDto = Schema<'SavingsSummaryDTO'>
export type MoneyDestinationDto = Schema<'MoneyDestinationDTO'>
export type InterestRateDto = Schema<'InterestRateDTO'>
export type AccountTransactionDto = Schema<'AccountTransactionDTO'>
export type AccountTransactionPageDto = Schema<'AccountTransactionPageDTO'>
export type AccountTransactionSearchDto = Schema<'AccountTransactionSearchDTO'>
export type SettlementEntryDto = Schema<'SettlementEntryDTO'>
export type SettlementEntryCreateDto = Schema<'SettlementEntryCreateDTO'>
export type SettlementEntryUpdateDto = Schema<'SettlementEntryUpdateDTO'>
export type ExternalPaymentDto = Schema<'ExternalPaymentDTO'>
export type ExternalPaymentCreateDto = Schema<'ExternalPaymentCreateDTO'>
export type ExternalPaymentUpdateDto = Schema<'ExternalPaymentUpdateDTO'>
export type SettleRequestDto = Schema<'SettleRequestDTO'>
export type MonthTransactionDto = Schema<'MonthTransactionDTO'>
export type AccountStatementDto = Schema<'AccountStatementDTO'>
export type StatementDueDateUpdateDto = Schema<'StatementDueDateUpdateDTO'>
export type AccountTransactionStatementDto = Schema<'AccountTransactionStatementDTO'>
export type AccountTransactionRefundDto = Schema<'AccountTransactionRefundDTO'>
export type RefundApplicationDto = Schema<'RefundApplicationDTO'>
export type RefundApplicationTargetDto = Schema<'RefundApplicationTargetDTO'>
export type RefundApplicationUpdateDto = Schema<'RefundApplicationUpdateDTO'>
export type PayableStatementDto = Schema<'PayableStatementDTO'>
export type StatementPotWithdrawalDto = Schema<'StatementPotWithdrawalDTO'>
export type AccountTransferDto = Schema<'AccountTransferDTO'>
export type AccountTransferCreateDto = Schema<'AccountTransferCreateDTO'>
export type AccountTransferUpdateDto = Schema<'AccountTransferUpdateDTO'>
export type TransferAccountOptionDto = Schema<'TransferAccountOptionDTO'>
export type AccountGroupSummaryDto = Schema<'AccountGroupSummaryDTO'>
export type AccountGroupMemberDto = Schema<'AccountGroupMemberDTO'>
export type AccountNextStatementDto = Schema<'AccountNextStatementDTO'>
export type CurrencyTotalDto = Schema<'CurrencyTotalDTO'>
export type AccountTemplateGroupDto = Schema<'AccountTemplateGroupDTO'>
export type IncomeSourceTotalDto = Schema<'IncomeSourceTotalDTO'>
export type TitheSummaryDto = Schema<'TitheSummaryDTO'>
export type TitheMonthDto = Schema<'TitheMonthDTO'>
export type TitheCarryForwardUpdateDto = Schema<'TitheCarryForwardUpdateDTO'>
export type TitheSettingsDto = Schema<'TitheSettingsDTO'>
export type IncomeDto = Schema<'IncomeDTO'>
export type IncomeCreateDto = Schema<'IncomeCreateDTO'>
export type IncomeUpdateDto = Schema<'IncomeUpdateDTO'>
export type CategoryTotalDto = Schema<'CategoryTotalDTO'>
export type CardStatementDto = Schema<'CardStatementDTO'>
export type CardCreditDto = Schema<'CardCreditDTO'>
export type CardBreakdownDto = Schema<'CardBreakdownDTO'>
export type CardBreakdownLineDto = Schema<'CardBreakdownLineDTO'>
export type CardWarningDto = Schema<'CardWarningDTO'>
export type InvestmentAccountDto = Schema<'InvestmentAccountDTO'>
export type InvestmentAccountCreateDto = Schema<'InvestmentAccountCreateDTO'>
export type InvestmentAccountUpdateDto = Schema<'InvestmentAccountUpdateDTO'>
export type AssetLineDto = Schema<'AssetLineDTO'>
export type AssetLineCreateDto = Schema<'AssetLineCreateDTO'>
export type AssetLineUpdateDto = Schema<'AssetLineUpdateDTO'>
export type AssetLineMoveDto = Schema<'AssetLineMoveDTO'>
export type AssetLineBrokerDto = Schema<'AssetLineBrokerDTO'>
export type AssetLineSourceBrokerDto = Schema<'AssetLineSourceBrokerDTO'>
export type AssetRecordSummaryDto = Schema<'AssetRecordSummaryDTO'>
export type AssetRecordDto = Schema<'AssetRecordDTO'>
export type AssetRecordLineDto = Schema<'AssetRecordLineDTO'>
export type AssetRecordSaveDto = Schema<'AssetRecordSaveDTO'>
export type AssetRecordComparisonDto = Schema<'AssetRecordComparisonDTO'>
export type AssetComparisonLineDto = Schema<'AssetComparisonLineDTO'>
export type AssetFigureDto = Schema<'AssetFigureDTO'>
export type AssetSuggestionDto = Schema<'AssetSuggestionDTO'>
export type AssetSuggestionsDto = Schema<'AssetSuggestionsDTO'>
export type MarkCardStatementPaidDto = Schema<'MarkCardStatementPaidDTO'>
export type SettlePotWithdrawalsDto = Schema<'SettlePotWithdrawalsDTO'>
export type CategoryAnnualTotalDto = Schema<'CategoryAnnualTotalDTO'>
export type InvestmentAnnualResultDto = Schema<'InvestmentAnnualResultDTO'>
export type IncomeAnnualSummaryDto = Schema<'IncomeAnnualSummaryDTO'>
export type CategoryTotalsAnnualDto = Schema<'CategoryTotalsAnnualDTO'>
export type InvestmentSnapshotDto = Schema<'InvestmentSnapshotDTO'>
export type InvestmentSnapshotValueUpdateDto = Schema<'InvestmentSnapshotValueUpdateDTO'>
export type InvestmentSnapshotSuggestionDto = Schema<'InvestmentSnapshotSuggestionDTO'>
export type InvestmentSnapshotSuggestionSkippedDto = Schema<'InvestmentSnapshotSuggestionSkippedDTO'>
export type InvestmentSnapshotSuggestionsDto = Schema<'InvestmentSnapshotSuggestionsDTO'>
export type CategoryAnnualAverageDto = Schema<'CategoryAnnualAverageDTO'>
export type BalanceAdjustmentDto = Schema<'BalanceAdjustmentDTO'>
export type BalanceAdjustmentCreateDto = Schema<'BalanceAdjustmentCreateDTO'>
export type BalanceAdjustmentUpdateDto = Schema<'BalanceAdjustmentUpdateDTO'>
export type SyncStatusDto = Schema<'SyncStatusDTO'>
export type SyncStatusResponseDto = Schema<'SyncStatusResponseDTO'>
export type PaymentDueDto = Schema<'PaymentDueDTO'>
export type CalendarConnectionStatusDto = Schema<'CalendarConnectionStatusDTO'>
export type CalendarDisconnectResultDto = Schema<'CalendarDisconnectResultDTO'>
export type CreditCardCalendarSyncStatusDto = Schema<'CreditCardCalendarSyncStatusDTO'>
export type TaxWorkbookOptionDto = Schema<'TaxWorkbookOptionDTO'>
export type EventCategory = Schema<'EventCategory'>
export type TaxWorkbookEntryDto = Schema<'TaxWorkbookEntryDTO'>
export type TaxWorkbookAssetDto = Schema<'TaxWorkbookAssetDTO'>
export type TaxCategoryTotalDto = Schema<'TaxCategoryTotalDTO'>
export type TaxWorkbookDto = Schema<'TaxWorkbookDTO'>
export type FundPositionOnDateDto = Schema<'FundPositionOnDateDTO'>
export type BensEDireitosDto = Schema<'BensEDireitosDTO'>
