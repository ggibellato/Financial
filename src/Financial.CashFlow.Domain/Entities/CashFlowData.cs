using Financial.CashFlow.Domain.Entities.Collections;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.Entities;

public class CashFlowData
{
    private readonly IdCollection<Expense> _expenses = new(i => i.Id);
    public IReadOnlyCollection<Expense> Expenses => _expenses;

    private readonly IdCollection<PotTransaction> _potTransactions = new(i => i.Id);
    public IReadOnlyCollection<PotTransaction> PotTransactions => _potTransactions;

    private readonly ItemCollection<CardStatement> _cardStatements = new();
    public IReadOnlyCollection<CardStatement> CardStatements => _cardStatements;

    private readonly IdCollection<RecurringBill> _recurringBills = new(i => i.Id);
    public IReadOnlyCollection<RecurringBill> RecurringBills => _recurringBills;

    private readonly IdCollection<SettlementTransaction> _settlementTransactions = new(i => i.Id);
    public IReadOnlyCollection<SettlementTransaction> SettlementTransactions => _settlementTransactions;

    private readonly ItemCollection<InvestmentSnapshot> _investmentSnapshots = new();
    public IReadOnlyCollection<InvestmentSnapshot> InvestmentSnapshots => _investmentSnapshots;

    private readonly IdCollection<Account> _accounts = new(i => i.Id);
    public IReadOnlyCollection<Account> Accounts => _accounts;

    private readonly IdCollection<IncomeSource> _incomeSources = new(i => i.Id);
    public IReadOnlyCollection<IncomeSource> IncomeSources => _incomeSources;

    private readonly IdCollection<InvestmentAccount> _investmentAccounts = new(i => i.Id);
    public IReadOnlyCollection<InvestmentAccount> InvestmentAccounts => _investmentAccounts;

    private readonly IdCollection<Income> _incomes = new(i => i.Id);
    public IReadOnlyCollection<Income> Incomes => _incomes;

    private readonly IdCollection<Transfer> _transfers = new(i => i.Id);
    public IReadOnlyCollection<Transfer> Transfers => _transfers;

    private readonly IdCollection<BalanceAdjustment> _balanceAdjustments = new(i => i.Id);
    public IReadOnlyCollection<BalanceAdjustment> BalanceAdjustments => _balanceAdjustments;
    private readonly IdCollection<ExternalPayment> _externalPayments = new(p => p.Id);
    public IReadOnlyCollection<ExternalPayment> ExternalPayments => _externalPayments;

    private readonly IdCollection<AssetLine> _assetLines = new(i => i.Id);
    public IReadOnlyCollection<AssetLine> AssetLines => _assetLines;

    private readonly IdCollection<AssetRecord> _assetRecords = new(i => i.Id);
    public IReadOnlyCollection<AssetRecord> AssetRecords => _assetRecords;

    private readonly IdCollection<Category> _categories = new(i => i.Id);
    public IReadOnlyCollection<Category> Categories => _categories;

    private readonly ItemCollection<TitheCarryForward> _titheCarryForwards = new();
    public IReadOnlyCollection<TitheCarryForward> TitheCarryForwards => _titheCarryForwards;

    public DateOnly? TitheCarryForwardEffectiveFrom { get; private set; }

    public DateOnly? TitheInvestmentIncomeIgnoredThrough { get; private set; }

    private CashFlowData() { }

    public static CashFlowData Create() => new();

    public void AddExpense(Expense expense) => _expenses.Add(expense);

    public void RemoveExpense(Guid id) => _expenses.RemoveById(id);

    public void AddPotTransaction(PotTransaction movement) => _potTransactions.Add(movement);

    public void RemovePotTransaction(Guid id) => _potTransactions.RemoveById(id);

    public void AddCardStatement(CardStatement statement) => _cardStatements.Add(statement);

    public void AddRecurringBill(RecurringBill bill) => _recurringBills.Add(bill);

    public void RemoveRecurringBill(Guid id) => _recurringBills.RemoveById(id);

    public void AddSettlementTransaction(SettlementTransaction entry) => _settlementTransactions.Add(entry);

    public void RemoveSettlementTransaction(Guid id) => _settlementTransactions.RemoveById(id);

    public void AddInvestmentSnapshot(InvestmentSnapshot snapshot) => _investmentSnapshots.Add(snapshot);

    public void AddAccount(Account account) => _accounts.Add(account);

    public void RemoveAccount(Guid id) => _accounts.RemoveById(id);

    public void AddIncomeSource(IncomeSource incomeSource) => _incomeSources.Add(incomeSource);

    public void RemoveIncomeSource(Guid id) => _incomeSources.RemoveById(id);

    public void AddInvestmentAccount(InvestmentAccount account) => _investmentAccounts.Add(account);

    public void RemoveInvestmentAccount(Guid id) => _investmentAccounts.RemoveById(id);

    public void AddCategory(Category category) => _categories.Add(category);

    public void RemoveCategory(Guid id) => _categories.RemoveById(id);

    public void AddTitheCarryForward(TitheCarryForward decision) => _titheCarryForwards.Add(decision);

    public void SetTitheCarryForwardEffectiveFrom(DateOnly date) => TitheCarryForwardEffectiveFrom = date;

    public void SetTitheInvestmentIncomeIgnoredThrough(DateOnly? month) =>
        TitheInvestmentIncomeIgnoredThrough = month is { } value ? new DateOnly(value.Year, value.Month, 1) : null;

    public void AddIncome(Income income) => _incomes.Add(income);

    public void RemoveIncome(Guid id) => _incomes.RemoveById(id);

    public void AddTransfer(Transfer transfer) => _transfers.Add(transfer);

    public void UpdateTransfer(Transfer transfer) => _transfers.Update(transfer);

    public void RemoveTransfer(Guid id) => _transfers.RemoveById(id);

    public void AddBalanceAdjustment(BalanceAdjustment adjustment) => _balanceAdjustments.Add(adjustment);

    public void UpdateBalanceAdjustment(BalanceAdjustment adjustment) => _balanceAdjustments.Update(adjustment);

    public void RemoveBalanceAdjustment(Guid id) => _balanceAdjustments.RemoveById(id);

    public void AddExternalPayment(ExternalPayment payment) => _externalPayments.Add(payment);

    public void UpdateExternalPayment(ExternalPayment payment) => _externalPayments.Update(payment);

    public void RemoveExternalPayment(Guid id) => _externalPayments.RemoveById(id);

    public void AddAssetLine(AssetLine line) => _assetLines.Add(line);

    public void RemoveAssetLine(Guid id) => _assetLines.RemoveById(id);

    public void UpdateAssetLine(
        Guid id,
        string name,
        AssetSection section,
        Currency currency,
        string? note,
        bool isActive,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null)
    {
        var line = _assetLines.First(candidate => candidate.Id == id);
        var changesSection = line.Section != section;
        line.Update(name, section, currency, note, isActive, AssetRecordLines.HasValue(_assetRecords, id), sourceAccount, sourceBroker);

        if (changesSection)
        {
            _assetLines.RemoveById(id);
            _assetLines.Add(line);
        }
    }

    public bool MoveAssetLine(Guid id, MoveDirection direction)
    {
        var line = _assetLines.First(candidate => candidate.Id == id);
        if (AssetLineOrder.NeighbourOf(_assetLines, line, direction) is not { } neighbour)
        {
            return false;
        }

        _assetLines.Swap(line, neighbour);
        return true;
    }

    public void AddAssetRecord(AssetRecord record) => _assetRecords.Add(record);

    public void RemoveAssetRecord(Guid id) => _assetRecords.RemoveById(id);
}
