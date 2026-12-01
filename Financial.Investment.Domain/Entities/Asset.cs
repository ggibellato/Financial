using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Financial.Investment.Domain.Exceptions;
using Financial.Investment.Domain.Rules;
using Financial.Investment.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Domain.Entities;

public class Asset
{
    public string Name { get; private set; } = string.Empty;

    public string ISIN { get; private set; } = string.Empty;

    public string Exchange { get; private set; } = string.Empty;

    public string Ticker { get; private set; } = string.Empty;

    public CountryCode Country { get; private set; } = CountryCode.Unknown;

    public string LocalTypeCode { get; private set; } = string.Empty;

    public GlobalAssetClass Class { get; private set; } = GlobalAssetClass.Unknown;

    public ValuationMethod ValuationMethod { get; private set; } = ValuationMethod.Unspecified;

    public IncomePolicy IncomePolicy { get; private set; } = IncomePolicy.Unknown;

    public ValuationRules ValuationRules => ValuationRules.For(ValuationMethod);

    public IEnumerable<DatedBalanceFlow> BalanceFlows => BalanceFlowsExcept(null);

    public IEnumerable<DatedBalanceFlow> BalanceFlowsExcept(Guid? transactionId) =>
        Transactions
            .Where(transaction => transaction.BalanceFlow != 0m && transaction.Id != transactionId)
            .Select(transaction => new DatedBalanceFlow(DateOnly.FromDateTime(transaction.Date), transaction.BalanceFlow));

    public bool IsTrackedByBalance => ValuationRules.ForBalanceHoldings;

    public bool IsPricedFromCvm => !IsTrackedByBalance && Class == GlobalAssetClass.Fund && Cnpj is not null;

    public const int QuotaQuantityDecimals = 8;

    public const string NotPricedFromCvmMessage = "This holding isn't priced from CVM, so its quotas can't be recalculated.";

    public const string HasSalesOrIncomeMessage = "This holding now has sales or income, so its quotas can't be recalculated.";

    public const string PurchasesChangedMessage = "The purchases of this holding changed after the preview opened. Close it and open it again.";

    public bool CanRecalculateQuotasFromCvm => IsPricedFromCvm && Transactions.Count > 0 && HasNoSalesOrIncome;

    private bool HasNoSalesOrIncome =>
        Transactions.All(transaction => transaction.Type == Transaction.TransactionType.Buy)
        && _credits.Count == 0
        && _corporateActions.Count == 0;

    public const string TrackingModeLockedMessage = "This holding now has transactions or prices, so how it is tracked can't be changed.";

    public const string TrackedByBalanceMessage = "This holding is tracked by balance. Record a deposit or withdrawal instead.";
    public const string AlreadyTrackedByBalanceMessage = "This holding is already tracked by balance.";
    public const string UnresolvedQuantityBasisMessage = "Some balance entries were entered after a later deposit. Choose which unit count to use.";

    public const string TrackedByQuantityMessage = "Deposits and withdrawals are only for holdings tracked by balance.";

    public bool HasRecords => Transactions.Count > 0 || _credits.Count > 0 || _corporateActions.Count > 0 || _priceSnapshots.Count > 0;

    public const int MaxSegmentLength = 40;

    public string? Segment { get; private set; }

    public PickSource? PickSource { get; private set; }

    public string? Cnpj { get; private set; }

    public string? AdministratorCnpj { get; private set; }

    public Transactions Transactions { get; private set; } = new();

    public decimal AveragePrice => Transactions.AveragePrice;

    public decimal Quantity => Transactions.Quantity;

    public decimal? AverageSellPrice => Transactions.AverageSellPrice;

    public decimal RealisedGainLoss => RealisedGainLossSharesOnly + Credits.Sum(c => c.Value);

    public decimal RealisedGainLossSharesOnly =>
        RealisedGains.Where(r => r.Status == RealisedGainStatus.Active).Sum(r => r.GainLoss);

    public decimal? RemainingInvested => IsTrackedByBalance ? Transactions.InvestedAmount : null;

    public decimal? RealisedGainGross =>
        IsTrackedByBalance
            ? RealisedGainLossSharesOnly + Transactions.Where(t => TransactionTypeEffects.For(t.Type).WithdrawsAmount).Sum(t => t.Withheld)
            : null;

    public PositionType PositionType => (RemainingInvested ?? Quantity) switch
    {
        > 0 => PositionType.Long,
        < 0 => PositionType.Short,
        _ => PositionType.Flat
    };

    private List<RealisedGain> _realisedGains = new List<RealisedGain>();
    public IReadOnlyCollection<RealisedGain> RealisedGains
    {
        get => _realisedGains.AsReadOnly();
        private set => EntityGuard.ReplaceAll(_realisedGains, value);
    }

    private List<CorporateAction> _corporateActions = new List<CorporateAction>();
    public IReadOnlyCollection<CorporateAction> CorporateActions
    {
        get => _corporateActions.AsReadOnly();
        // Relinks Transactions' own corporate-action awareness on every set, not just the mutation
        // methods below - otherwise a JSON reload (Transactions deserializes as a sibling property,
        // never told about them) would replay position/quantity as if no split had ever happened.
        private set
        {
            EntityGuard.ReplaceAll(_corporateActions, value);
            SyncCorporateActionsWithTransactions();
        }
    }

    private void SyncCorporateActionsWithTransactions() => Transactions.SetCorporateActions(_corporateActions.ToList());

    private List<Credit> _credits = new List<Credit>();
    public IReadOnlyCollection<Credit> Credits { get => _credits.AsReadOnly(); private set => SetCredits(value); }
    private void SetCredits(IReadOnlyCollection<Credit> data)
    {
        _credits.Clear();
        foreach (var credit in data)
        {
            AddCreditWithoutClassification(credit);
        }
    }

    private List<TaxClassification> _taxClassifications = new List<TaxClassification>();
    public IReadOnlyCollection<TaxClassification> TaxClassifications
    {
        get => _taxClassifications.AsReadOnly();
        private set => EntityGuard.ReplaceAll(_taxClassifications, value);
    }

    private List<AssetPriceSnapshot> _priceSnapshots = new List<AssetPriceSnapshot>();
    public IReadOnlyCollection<AssetPriceSnapshot> PriceSnapshots
    {
        get => _priceSnapshots.AsReadOnly();
        private set => SetPriceSnapshots(value);
    }
    private void SetPriceSnapshots(IReadOnlyCollection<AssetPriceSnapshot> data)
    {
        var replacement = new List<AssetPriceSnapshot>(data.Count);
        foreach (var entry in data)
        {
            UpsertInto(replacement, entry);
        }

        _priceSnapshots = replacement;
    }

    private Asset() { }

    private Asset(string name, string isin, string exchange, string ticker, CountryCode country, string localTypeCode, GlobalAssetClass assetClass) : this()
    {
        Name = name;
        ISIN = isin;
        Exchange = exchange;
        Ticker = ticker;
        Country = country;
        LocalTypeCode = NormalizeLocalTypeCode(localTypeCode);
        Class = assetClass;
    }

    public static Asset Create(string name, string isin, string exchange, string ticker) =>
        new(name, isin, exchange, ticker, CountryCode.Unknown, string.Empty, GlobalAssetClass.Unknown);

    public static Asset Create(string name, string isin, string exchange, string ticker, CountryCode country, string localTypeCode)
    {
        var normalizedLocalTypeCode = NormalizeLocalTypeCode(localTypeCode);
        var assetClass = GlobalAssetClassMapping.Resolve(country, normalizedLocalTypeCode);
        return new Asset(name, isin, exchange, ticker, country, normalizedLocalTypeCode, assetClass);
    }

    public static Asset Create(
        string name,
        string isin,
        string exchange,
        string ticker,
        CountryCode country,
        string localTypeCode,
        GlobalAssetClass assetClass)
    {
        var normalizedLocalTypeCode = NormalizeLocalTypeCode(localTypeCode);
        return new Asset(name, isin, exchange, ticker, country, normalizedLocalTypeCode, assetClass);
    }

    /// <summary>
    /// Updates this asset's identity fields. Callable regardless of transaction history, since
    /// identity (what the asset is) is independent of position (how much of it is held).
    /// </summary>
    /// <remarks>Uniqueness within the parent portfolio is the caller's responsibility (<see cref="Portfolio.UpdateAssetIdentity"/>),
    /// the same division of ownership as <see cref="Broker.RenamePortfolio"/> uses for portfolio names.</remarks>
    public void UpdateIdentity(
        string name,
        string isin,
        string exchange,
        string ticker,
        CountryCode country,
        string localTypeCode,
        GlobalAssetClass assetClass)
    {
        Name = name;
        ISIN = isin;
        Exchange = exchange;
        Ticker = ticker;
        Country = country;
        LocalTypeCode = NormalizeLocalTypeCode(localTypeCode);
        Class = assetClass;
        ClearInapplicableIdentityFields();
    }

    private void ClearInapplicableIdentityFields()
    {
        if (!HasSegments(Class))
        {
            Segment = null;
        }

        if (!AcceptsCnpj(Country))
        {
            Cnpj = null;
        }

        if (!AcceptsAdministratorCnpj(Country, Class))
        {
            AdministratorCnpj = null;
        }
    }

    public static bool HasSegments(GlobalAssetClass assetClass) =>
        assetClass is GlobalAssetClass.Equity or GlobalAssetClass.RealEstate;

    public static bool AcceptsCnpj(CountryCode country) => country == CountryCode.BR;

    public static bool AcceptsAdministratorCnpj(CountryCode country, GlobalAssetClass assetClass) =>
        country == CountryCode.BR && assetClass is (GlobalAssetClass.Fund or GlobalAssetClass.RealEstate or GlobalAssetClass.ETF);

    public void SetCnpj(string? cnpj)
    {
        var normalized = CnpjRules.Normalize(cnpj);
        Cnpj = AcceptsCnpj(Country) ? normalized : null;
    }

    public void SetAdministratorCnpj(string? cnpj)
    {
        var normalized = CnpjRules.Normalize(cnpj);
        AdministratorCnpj = AcceptsAdministratorCnpj(Country, Class) ? normalized : null;
    }

    public static string? NormalizeSegment(string? segment)
    {
        var trimmed = segment?.Trim();
        if (trimmed?.Length > MaxSegmentLength)
        {
            throw new ArgumentException($"Segment must be {MaxSegmentLength} characters or fewer.");
        }

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    public void SetSegment(string? segment)
    {
        var normalized = NormalizeSegment(segment);
        Segment = HasSegments(Class) ? normalized : null;
    }

    public void SetPickSource(PickSource? pickSource) => PickSource = pickSource;

    public void AddTransaction(Transaction transaction) => Transactions.Add(transaction);

    public void AddTransactions(IEnumerable<Transaction> transactions) => Transactions.AddRange(transactions);

    public bool UpdateTransaction(Transaction updatedTransaction) => Transactions.Update(updatedTransaction);

    public bool RemoveTransaction(Guid transactionId) => Transactions.RemoveById(transactionId);

    public void RecalculateBuyQuotas(IReadOnlyDictionary<Guid, decimal> quotaValueByBuyId)
    {
        ArgumentNullException.ThrowIfNull(quotaValueByBuyId);
        if (!IsPricedFromCvm)
        {
            throw new InvestmentRuleViolationException(NotPricedFromCvmMessage);
        }

        if (!HasNoSalesOrIncome)
        {
            throw new InvestmentRuleViolationException(HasSalesOrIncomeMessage);
        }

        var buys = Transactions.ToList();
        if (buys.Count == 0 || buys.Count != quotaValueByBuyId.Count || !buys.All(buy => quotaValueByBuyId.ContainsKey(buy.Id)))
        {
            throw new InvestmentRuleViolationException(PurchasesChangedMessage);
        }

        if (quotaValueByBuyId.Values.Any(quotaValue => quotaValue <= 0m))
        {
            throw new ArgumentException("Quota value must be greater than zero.", nameof(quotaValueByBuyId));
        }

        var recalculated = buys.Select(buy => RecalculatedBuy(buy, quotaValueByBuyId[buy.Id])).ToList();
        foreach (var buy in recalculated)
        {
            UpdateTransaction(buy);
        }
    }

    private static Transaction RecalculatedBuy(Transaction buy, decimal quotaValue)
    {
        var quotas = Math.Round(buy.Quantity * buy.UnitPrice / quotaValue, QuotaQuantityDecimals, MidpointRounding.AwayFromZero);
        return Transaction.CreateWithId(buy.Id, buy.Date, buy.Type, quotas, quotaValue, buy.Fees, buy.Withheld, buy.Currency, buy.FxRateSnapshot);
    }

    public BalanceHoldingConversionPlan ConvertToBalanceTracking(MigratedQuantityBasis? basis, DateOnly today, TimeZoneInfo zone)
    {
        if (IsTrackedByBalance)
        {
            throw new InvestmentRuleViolationException(AlreadyTrackedByBalanceMessage);
        }

        var plan = BalanceHoldingConversion.Plan(this, basis, today, zone);
        if (plan.Blockers.Any)
        {
            throw new InvestmentRuleViolationException(plan.Blockers.Describe());
        }

        if (plan.HasUnresolvedFlags)
        {
            throw new InvestmentRuleViolationException(UnresolvedQuantityBasisMessage);
        }

        var entries = plan.Entries
            .Select(entry => AssetPriceSnapshot.Create(
                entry.Date, entry.Value, ValuationMethod.ProviderValue, PriceSource.ProviderValuation, entry.Currency, entry.SourceReference, entry.RetrievedAt, today))
            .ToList();
        var deposits = new Transactions();
        deposits.AddRange(plan.Deposits);

        Transactions = deposits;
        SetPriceSnapshots(entries);
        ValuationMethod = ValuationMethod.ProviderValue;
        return plan;
    }

    public void RecordTransaction(
        Transaction transaction,
        DateTimeOffset createdAt,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        IReadOnlyList<SpecificLotAllocation>? allocation = null,
        Investments? investments = null)
    {
        EnsureAccepts(transaction);
        EnsureNoUncoveredSale([.. Transactions, transaction], transaction.Id, _corporateActions);
        var ledger = EnsureEveryWithdrawalHasADeposit([.. Transactions, transaction], transaction.Id);

        if (transaction.Date <= LatestActiveRealisedGainDate())
        {
            AddTransaction(transaction);
            try
            {
                RealisedGainRegenerator.RegenerateAsset(this, method, transaction.Date, createdAt, transaction.Id, allocation, investments);
            }
            catch
            {
                RemoveTransaction(transaction.Id);
                throw;
            }
            return;
        }

        var realisesGain = TransactionTypeEffects.For(transaction.Type).RealisesGain;
        if (realisesGain)
        {
            var precedingCorporateActions = _corporateActions.Where(ca => ca.EffectiveDate <= transaction.Date);
            var realisedGain = RealisedGainRegenerator.CalculateRealisedGain(
                transaction, ledger, Transactions, method, createdAt, allocation, precedingCorporateActions);
            _realisedGains.Add(realisedGain);
            if (investments is not null)
            {
                AppendTaxClassification(ClassifyRealisedGain(realisedGain, investments, createdAt));
            }
        }

        AddTransaction(transaction);

        if (realisesGain)
        {
            RefreshRealisedCapitalGain();
        }
    }

    private DateTime? LatestActiveRealisedGainDate()
    {
        var activeDates = _realisedGains.Where(r => r.Status == RealisedGainStatus.Active).Select(r => r.Date).ToList();
        return activeDates.Count == 0 ? null : activeDates.Max();
    }

    internal void AppendBackfilledRealisedGain(RealisedGain record)
    {
        _realisedGains.Add(record);
        RefreshRealisedCapitalGain();
    }

    internal void AppendTaxClassification(TaxClassification classification) => _taxClassifications.Add(classification);

    internal TaxClassification ClassifyRealisedGain(RealisedGain record, Investments investments, DateTimeOffset createdAt) =>
        IsTrackedByBalance
            ? TaxClassificationCalculator.CalculateUnclassifiedRealisedGain(record, createdAt)
            : TaxClassificationCalculator.CalculateForRealisedGain(record, investments, createdAt);

    public TaxClassification? FindTaxClassificationBySource(SourceType sourceType, Guid sourceId) =>
        _taxClassifications.FirstOrDefault(c => c.SourceType == sourceType && c.SourceId == sourceId && c.Status == TaxClassificationStatus.Active);

    internal void SupersedeTaxClassificationBySource(SourceType sourceType, Guid sourceId, Guid? supersededByClassificationId) =>
        FindTaxClassificationBySource(sourceType, sourceId)?.Supersede(supersededByClassificationId);

    internal bool RemoveTaxClassificationBySource(SourceType sourceType, Guid sourceId)
    {
        var classification = FindTaxClassificationBySource(sourceType, sourceId);
        if (classification is null)
        {
            return false;
        }

        return _taxClassifications.Remove(classification);
    }

    internal void RefreshRealisedCapitalGain() =>
        Transactions.SetRealisedCapitalGain(_realisedGains.Where(r => r.Status == RealisedGainStatus.Active).Sum(r => r.GainLoss));

    public bool ReviseTransaction(Transaction updatedTransaction, DateTimeOffset createdAt, CostBasisMethod method = CostBasisMethod.AverageCost, Investments? investments = null)
    {
        var previous = Transactions.FirstOrDefault(t => t.Id == updatedTransaction.Id);
        if (previous is null)
        {
            return false;
        }

        EnsureAccepts(updatedTransaction);
        var candidate = Transactions.Select(t => t.Id == updatedTransaction.Id ? updatedTransaction : t).ToList();
        EnsureNoUncoveredSale(candidate, updatedTransaction.Id, _corporateActions);
        EnsureEveryWithdrawalHasADeposit(candidate, updatedTransaction.Id);

        if (!UpdateTransaction(updatedTransaction))
        {
            return false;
        }

        var anchor = previous.Date <= updatedTransaction.Date ? previous.Date : updatedTransaction.Date;
        if (anchor <= LatestActiveRealisedGainDate())
        {
            try
            {
                RealisedGainRegenerator.RegenerateAsset(this, method, anchor, createdAt, investments: investments);
            }
            catch
            {
                UpdateTransaction(previous);
                throw;
            }
        }

        return true;
    }

    public bool RetractTransaction(Guid transactionId, DateTimeOffset createdAt, CostBasisMethod method = CostBasisMethod.AverageCost, Investments? investments = null)
    {
        var removed = Transactions.FirstOrDefault(t => t.Id == transactionId);
        if (removed is null)
        {
            return false;
        }

        var candidate = Transactions.Where(t => t.Id != transactionId).ToList();
        EnsureNoUncoveredSale(candidate, subjectTransactionId: null, _corporateActions);
        EnsureEveryWithdrawalHasADeposit(candidate, subjectTransactionId: null);

        if (!RemoveTransaction(transactionId))
        {
            return false;
        }

        if (removed.Date <= LatestActiveRealisedGainDate())
        {
            try
            {
                RealisedGainRegenerator.RegenerateAsset(this, method, removed.Date, createdAt, investments: investments);
            }
            catch
            {
                AddTransaction(removed);
                throw;
            }
        }

        return true;
    }

    public WithdrawalPreview PreviewWithdrawal(DateTime date, Guid? withdrawalId, decimal? amount, decimal? withheld, decimal? balanceBefore, DateOnly today)
    {
        if (!IsTrackedByBalance)
        {
            throw new InvestmentRuleViolationException(TrackedByQuantityMessage);
        }

        var day = DateOnly.FromDateTime(date);
        var entry = GetPriceAsOf(day);
        decimal? balanceOnDate = entry is null ? null : ValuationRules.ValueOn(this, entry, day, withdrawalId);
        var preview = new WithdrawalPreview(balanceOnDate, entry?.Date, null, null, null);
        if (PreviewCandidate(date, withdrawalId, amount, withheld, balanceBefore ?? balanceOnDate, today) is not { } candidate)
        {
            return preview;
        }

        var transactions = Transactions.Any(t => t.Id == candidate.Id)
            ? Transactions.Select(t => t.Id == candidate.Id ? candidate : t).ToList()
            : [.. Transactions, candidate];
        var ledger = ProportionalCostCalculator.Replay(transactions);
        if (ledger.FirstWithdrawalWithoutDeposit is not null)
        {
            return preview;
        }

        var cost = ledger.Withdrawals[candidate.Id].CostRemoved;
        return preview with { CostRemoved = cost, RealisedGain = candidate.Amount!.Value - cost, RealisedGainNet = candidate.NetCash - cost };
    }

    private static Transaction? PreviewCandidate(DateTime date, Guid? withdrawalId, decimal? amount, decimal? withheld, decimal? balanceBefore, DateOnly today)
    {
        if (amount is null || balanceBefore is null || withheld < 0m)
        {
            return null;
        }

        try
        {
            return Transaction.CreateBalanceFlow(
                withdrawalId ?? Guid.NewGuid(), date, Transaction.TransactionType.Withdrawal, amount.Value, 0m, withheld ?? 0m,
                balanceBefore, default, null, today);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void EnsureAccepts(Transaction transaction)
    {
        if (TransactionTypeEffects.For(transaction.Type).CarriesAmount != IsTrackedByBalance)
        {
            throw new InvestmentRuleViolationException(IsTrackedByBalance ? TrackedByBalanceMessage : TrackedByQuantityMessage);
        }
    }

    private void EnsureTrackedByQuantity()
    {
        if (IsTrackedByBalance)
        {
            throw new InvestmentRuleViolationException(TrackedByBalanceMessage);
        }
    }

    private ProportionalCostLedger? EnsureEveryWithdrawalHasADeposit(IReadOnlyList<Transaction> candidate, Guid? subjectTransactionId)
    {
        if (!IsTrackedByBalance)
        {
            return null;
        }

        var ledger = ProportionalCostCalculator.Replay(candidate);
        if (ledger.FirstWithdrawalWithoutDeposit is not { } orphan)
        {
            return ledger;
        }

        var date = orphan.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        throw new InvestmentRuleViolationException(orphan.Id == subjectTransactionId
            ? $"There's no deposit on or before {date} to withdraw from."
            : $"The withdrawal on {date} would have no deposit before it. Adjust that withdrawal first.");
    }

    private static void EnsureNoUncoveredSale(IEnumerable<Transaction> candidate, Guid? subjectTransactionId, IEnumerable<CorporateAction> corporateActions)
    {
        var violation = SaleCoverageRule.FindFirstUncoveredSale(candidate, corporateActions);
        if (violation is null)
        {
            return;
        }

        var heldQuantity = violation.QuantityHeld.ToString(CultureInfo.InvariantCulture);
        var message = violation.OffendingSale.Id == subjectTransactionId
            ? $"Cannot sell {violation.OffendingSale.Quantity.ToString(CultureInfo.InvariantCulture)} units on {violation.OffendingSale.Date:yyyy-MM-dd} — only {heldQuantity} were held on that date."
            : $"This change would leave the sale of {violation.OffendingSale.Quantity.ToString(CultureInfo.InvariantCulture)} units on {violation.OffendingSale.Date:yyyy-MM-dd} short by {violation.Shortfall.ToString(CultureInfo.InvariantCulture)} units — only {heldQuantity} would be held on that date.";

        throw new InvestmentRuleViolationException(message);
    }

    public void RecordCorporateAction(
        CorporateAction corporateAction,
        DateTimeOffset createdAt,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        Investments? investments = null,
        Currency? brokerCurrency = null)
    {
        if (corporateAction == null)
        {
            throw new ArgumentNullException(nameof(corporateAction));
        }

        EnsureTrackedByQuantity();

        EnsureNonZeroPositionAt(corporateAction, _corporateActions);

        _corporateActions.Add(corporateAction);
        SyncCorporateActionsWithTransactions();

        try
        {
            RealisedGainRegenerator.RegenerateAsset(this, method, corporateAction.EffectiveDate, createdAt, investments: investments);
            AppendCorporateActionTaxClassification(corporateAction, createdAt, investments, brokerCurrency);
        }
        catch
        {
            _corporateActions.Remove(corporateAction);
            SyncCorporateActionsWithTransactions();
            throw;
        }
    }

    public bool ReviseCorporateAction(
        CorporateAction updatedCorporateAction,
        DateTimeOffset createdAt,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        Investments? investments = null,
        Currency? brokerCurrency = null)
    {
        if (updatedCorporateAction == null)
        {
            throw new ArgumentNullException(nameof(updatedCorporateAction));
        }

        var index = _corporateActions.FindIndex(ca => ca.Id == updatedCorporateAction.Id);
        if (index < 0)
        {
            return false;
        }

        var previous = _corporateActions[index];
        var otherCorporateActions = _corporateActions.Where(ca => ca.Id != updatedCorporateAction.Id);
        EnsureNonZeroPositionAt(updatedCorporateAction, otherCorporateActions);

        _corporateActions[index] = updatedCorporateAction;
        SyncCorporateActionsWithTransactions();

        var anchor = previous.EffectiveDate <= updatedCorporateAction.EffectiveDate ? previous.EffectiveDate : updatedCorporateAction.EffectiveDate;

        try
        {
            RealisedGainRegenerator.RegenerateAsset(this, method, anchor, createdAt, investments: investments);
            ReviseCorporateActionTaxClassification(updatedCorporateAction, createdAt, investments, brokerCurrency);
        }
        catch
        {
            _corporateActions[index] = previous;
            SyncCorporateActionsWithTransactions();
            throw;
        }

        return true;
    }

    public bool RetractCorporateAction(Guid corporateActionId, DateTimeOffset createdAt, CostBasisMethod method = CostBasisMethod.AverageCost, Investments? investments = null)
    {
        var index = _corporateActions.FindIndex(ca => ca.Id == corporateActionId);
        if (index < 0)
        {
            return false;
        }

        var removed = _corporateActions[index];
        _corporateActions.RemoveAt(index);
        SyncCorporateActionsWithTransactions();

        try
        {
            RealisedGainRegenerator.RegenerateAsset(this, method, removed.EffectiveDate, createdAt, investments: investments);
            SupersedeCorporateActionTaxClassification(removed);
        }
        catch (Exception ex)
        {
            _corporateActions.Insert(index, removed);
            SyncCorporateActionsWithTransactions();

            if (ex is InvestmentRuleViolationException)
            {
                var message = removed.Type switch
                {
                    CorporateAction.CorporateActionType.Split => "Cannot delete: a later sale depends on lots created by this split.",
                    CorporateAction.CorporateActionType.Merger => "Cannot delete: a later sale depends on lots created by this merger.",
                    CorporateAction.CorporateActionType.SpinOff => "Cannot delete: a later sale depends on lots created by this spin-off.",
                    _ => throw new ArgumentOutOfRangeException(nameof(removed), removed.Type, "Unsupported corporate action type."),
                };
                throw new InvestmentRuleViolationException(message);
            }

            throw;
        }

        return true;
    }

    private static bool IsMergerSource(CorporateAction corporateAction) =>
        corporateAction.Type == CorporateAction.CorporateActionType.Merger && corporateAction.Role == CorporateAction.CorporateActionRole.Source;

    private static bool CanClassifyCorporateAction(CorporateAction corporateAction, Investments? investments, Currency? brokerCurrency) =>
        investments is not null && brokerCurrency is not null && corporateAction.IsReceivingRole;

    private void AppendCorporateActionTaxClassification(CorporateAction corporateAction, DateTimeOffset createdAt, Investments? investments, Currency? brokerCurrency)
    {
        if (!CanClassifyCorporateAction(corporateAction, investments, brokerCurrency))
        {
            return;
        }

        AppendTaxClassification(TaxClassificationCalculator.CalculateForCorporateAction(corporateAction, brokerCurrency!.Value, investments!, createdAt));
    }

    private void ReviseCorporateActionTaxClassification(CorporateAction updatedCorporateAction, DateTimeOffset createdAt, Investments? investments, Currency? brokerCurrency)
    {
        if (!CanClassifyCorporateAction(updatedCorporateAction, investments, brokerCurrency))
        {
            return;
        }

        var newClassification = TaxClassificationCalculator.CalculateForCorporateAction(updatedCorporateAction, brokerCurrency!.Value, investments!, createdAt);
        SupersedeTaxClassificationBySource(SourceType.CorporateAction, updatedCorporateAction.Id, newClassification.Id);
        AppendTaxClassification(newClassification);
    }

    private void SupersedeCorporateActionTaxClassification(CorporateAction removed)
    {
        if (removed.IsReceivingRole)
        {
            SupersedeTaxClassificationBySource(SourceType.CorporateAction, removed.Id, null);
        }
    }

    public (decimal Quantity, decimal AveragePrice) PositionAsOf(DateTime effectiveDate) =>
        PositionAsOf(effectiveDate, _corporateActions);

    public decimal QuantityHeldOn(DateOnly date) =>
        CorporateActionReplay.ReplayAveragePosition(
            Transactions, _corporateActions,
            stopBefore: step => DateOnly.FromDateTime(step.Date) > date).Quantity;

    private (decimal Quantity, decimal AveragePrice) PositionAsOf(DateTime effectiveDate, IEnumerable<CorporateAction> corporateActions) =>
        CorporateActionReplay.ReplayAveragePosition(
            Transactions, corporateActions,
            stopBefore: step => step.Date > effectiveDate || (step.Date == effectiveDate && step is TransactionReplayStep));

    private void EnsureNonZeroPositionAt(CorporateAction corporateAction, IEnumerable<CorporateAction> otherCorporateActions)
    {
        if (corporateAction.Type != CorporateAction.CorporateActionType.Split && !IsMergerSource(corporateAction))
        {
            return;
        }

        var (quantity, _) = PositionAsOf(corporateAction.EffectiveDate, otherCorporateActions);
        if (quantity == 0)
        {
            var message = corporateAction.Type == CorporateAction.CorporateActionType.Merger
                ? "This holding has no open position to convert."
                : "This holding has no open position to split.";
            throw new InvestmentRuleViolationException(message);
        }
    }

    public void AddCredit(Credit credit, DateTimeOffset createdAt, Investments? investments = null)
    {
        EnsureTrackedByQuantity();
        AddCreditWithoutClassification(credit);

        if (investments is not null)
        {
            AppendTaxClassification(TaxClassificationCalculator.CalculateForCredit(credit, investments, createdAt));
        }
    }

    public bool UpdateCredit(Credit updatedCredit, DateTimeOffset createdAt, Investments? investments = null)
    {
        EnsureTrackedByQuantity();
        if (updatedCredit == null)
        {
            throw new ArgumentNullException(nameof(updatedCredit));
        }

        EntityGuard.EnsureNotEmptyId(updatedCredit.Id, "Credit Id is required for update.", nameof(updatedCredit));

        var index = _credits.FindIndex(credit => credit.Id == updatedCredit.Id);
        if (index < 0)
        {
            return false;
        }

        _credits[index] = updatedCredit;

        RemoveTaxClassificationBySource(SourceType.Credit, updatedCredit.Id);
        if (investments is not null)
        {
            AppendTaxClassification(TaxClassificationCalculator.CalculateForCredit(updatedCredit, investments, createdAt));
        }

        return true;
    }

    public bool RemoveCredit(Guid creditId)
    {
        EntityGuard.EnsureNotEmptyId(creditId, "Credit Id is required for delete.", nameof(creditId));

        var index = _credits.FindIndex(credit => credit.Id == creditId);
        if (index < 0)
        {
            return false;
        }

        _credits.RemoveAt(index);
        RemoveTaxClassificationBySource(SourceType.Credit, creditId);
        return true;
    }
    public void AddCredits(IEnumerable<Credit> credits)
    {
        foreach (var credit in credits)
        {
            AddCreditWithoutClassification(credit);
        }
    }

    private void AddCreditWithoutClassification(Credit credit)
    {
        if (credit == null)
        {
            throw new ArgumentNullException(nameof(credit));
        }

        _credits.Add(credit);
    }

    public void SetValuationMethod(ValuationMethod valuationMethod)
    {
        if (ValuationRules.For(valuationMethod).ForBalanceHoldings != IsTrackedByBalance && HasRecords)
        {
            throw new InvestmentRuleViolationException(TrackingModeLockedMessage);
        }

        ValuationMethod = valuationMethod;
    }

    public void SetIncomePolicy(IncomePolicy incomePolicy) => IncomePolicy = incomePolicy;

    public void SetPrice(DateOnly date, decimal price, PriceSource source, string currency, string? sourceReference, DateTimeOffset retrievedAt, DateOnly today)
    {
        var entry = AssetPriceSnapshot.Create(date, price, ValuationMethod, source, currency, sourceReference, retrievedAt, today);
        UpsertPriceEntry(entry);
    }

    public AssetPriceSnapshot? GetPriceForDate(DateOnly date) =>
        _priceSnapshots.FirstOrDefault(entry => entry.Date == date);

    public AssetPriceSnapshot? GetMostRecentPrice() =>
        _priceSnapshots.OrderByDescending(entry => entry.Date).FirstOrDefault();

    public AssetPriceSnapshot? GetPriceAsOf(DateOnly date) =>
        _priceSnapshots.Where(entry => entry.Date <= date).MaxBy(entry => entry.Date);

    public bool RemovePrice(DateOnly date)
    {
        var current = _priceSnapshots;
        var index = current.FindIndex(entry => entry.Date == date);
        if (index < 0 || !current[index].IsManual)
        {
            return false;
        }

        var updated = new List<AssetPriceSnapshot>(current);
        updated.RemoveAt(index);
        _priceSnapshots = updated;
        return true;
    }

    /// <summary>
    /// Price history is replaced wholesale rather than edited in place. Recording a fetched price
    /// and reading the history happen concurrently — a portfolio grid prices every row at once
    /// while the asset page loads details for one of them — and an in-place Add or index
    /// assignment breaks an enumeration that is already running, which is what produced
    /// "Collection was modified" during a save. A published list is never touched again, so a
    /// reader keeps a stable view for as long as it needs one, and AssetPriceSnapshot is
    /// immutable so the entries can be shared between the old list and the new one.
    /// </summary>
    private void UpsertPriceEntry(AssetPriceSnapshot entry)
    {
        var updated = new List<AssetPriceSnapshot>(_priceSnapshots);
        UpsertInto(updated, entry);
        _priceSnapshots = updated;
    }

    private static void UpsertInto(List<AssetPriceSnapshot> entries, AssetPriceSnapshot entry)
    {
        var index = entries.FindIndex(existing => existing.Date == entry.Date);
        if (index >= 0)
        {
            entries[index] = entry;
        }
        else
        {
            entries.Add(entry);
        }
    }

    private static string NormalizeLocalTypeCode(string localTypeCode)
    {
        return string.IsNullOrWhiteSpace(localTypeCode) ? string.Empty : localTypeCode.Trim();
    }
}
