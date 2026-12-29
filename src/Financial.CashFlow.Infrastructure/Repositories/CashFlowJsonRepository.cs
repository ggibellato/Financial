using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Infrastructure.Persistence;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;

namespace Financial.CashFlow.Infrastructure.Repositories;

public sealed class CashFlowJsonRepository : ICashFlowRepository
{
    private readonly IJsonStorage _storage;
    private readonly ICashFlowSerializer _serializer;
    private readonly ISavePermission? _savePermission;
    private CashFlowData _data;
    private string _lastPersistedJson;

    /// <summary>Serializing the document walks every collection in the graph, so one writer at a
    /// time. A semaphore rather than a lock because the critical section awaits the storage.</summary>
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public CashFlowJsonRepository(
        CashFlowData data, IJsonStorage storage, ICashFlowSerializer serializer, ISavePermission? savePermission = null)
        : this(data, storage, serializer, savePermission, lastPersistedJson: null)
    {
    }

    private CashFlowJsonRepository(
        CashFlowData data, IJsonStorage storage, ICashFlowSerializer serializer, ISavePermission? savePermission, string? lastPersistedJson)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _savePermission = savePermission;
        _lastPersistedJson = lastPersistedJson ?? _serializer.Serialize(_data);
    }

    public static CashFlowJsonRepository Load(
        IJsonStorage storage, ICashFlowSerializer serializer, ISavePermission? savePermission = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(serializer);
        var (data, persistedJson) = CashFlowLoader.LoadWithPersistedJsonSync(storage, serializer);
        return new CashFlowJsonRepository(data, storage, serializer, savePermission, persistedJson);
    }

    public IEnumerable<Expense> GetExpenses() => _data.Expenses;
    public void AddExpense(Expense expense) => _data.AddExpense(expense);
    public void DeleteExpense(Guid id) => _data.RemoveExpense(id);

    public IEnumerable<PotTransaction> GetPotTransactions() => _data.PotTransactions;
    public void AddPotTransaction(PotTransaction movement) => _data.AddPotTransaction(movement);
    public void DeletePotTransaction(Guid id) => _data.RemovePotTransaction(id);

    public IEnumerable<CardStatement> GetCardStatements() => _data.CardStatements;
    public void AddCardStatement(CardStatement statement) => _data.AddCardStatement(statement);

    public IEnumerable<RecurringBill> GetRecurringBills() => _data.RecurringBills;
    public void AddRecurringBill(RecurringBill bill) => _data.AddRecurringBill(bill);
    public void DeleteRecurringBill(Guid id) => _data.RemoveRecurringBill(id);

    public IEnumerable<SettlementTransaction> GetSettlementTransactions() => _data.SettlementTransactions;
    public void AddSettlementTransaction(SettlementTransaction entry) => _data.AddSettlementTransaction(entry);
    public void DeleteSettlementTransaction(Guid id) => _data.RemoveSettlementTransaction(id);

    public IEnumerable<InvestmentSnapshot> GetInvestmentSnapshots() => _data.InvestmentSnapshots;
    public void AddInvestmentSnapshot(InvestmentSnapshot snapshot) => _data.AddInvestmentSnapshot(snapshot);

    public IEnumerable<InvestmentAccount> GetInvestmentAccounts() => _data.InvestmentAccounts;
    public void AddInvestmentAccount(InvestmentAccount account) => _data.AddInvestmentAccount(account);
    public void DeleteInvestmentAccount(Guid id) => _data.RemoveInvestmentAccount(id);

    public IEnumerable<Account> GetAccounts() => _data.Accounts;
    public void AddAccount(Account account) => _data.AddAccount(account);
    public void DeleteAccount(Guid id) => _data.RemoveAccount(id);

    public IEnumerable<IncomeSource> GetIncomeSources() => _data.IncomeSources;
    public void AddIncomeSource(IncomeSource incomeSource) => _data.AddIncomeSource(incomeSource);
    public void DeleteIncomeSource(Guid id) => _data.RemoveIncomeSource(id);

    public IEnumerable<Category> GetCategories() => _data.Categories;
    public void AddCategory(Category category) => _data.AddCategory(category);
    public void DeleteCategory(Guid id) => _data.RemoveCategory(id);

    public IEnumerable<TitheCarryForward> GetTitheCarryForwards() => _data.TitheCarryForwards;
    public void AddTitheCarryForward(TitheCarryForward decision) => _data.AddTitheCarryForward(decision);
    public DateOnly? GetTitheCarryForwardEffectiveFrom() => _data.TitheCarryForwardEffectiveFrom;
    public void SetTitheCarryForwardEffectiveFrom(DateOnly date) => _data.SetTitheCarryForwardEffectiveFrom(date);
    public DateOnly? GetTitheInvestmentIncomeIgnoredThrough() => _data.TitheInvestmentIncomeIgnoredThrough;
    public void SetTitheInvestmentIncomeIgnoredThrough(DateOnly? month) => _data.SetTitheInvestmentIncomeIgnoredThrough(month);

    public IEnumerable<Income> GetIncomes() => _data.Incomes;
    public void AddIncome(Income income) => _data.AddIncome(income);
    public void DeleteIncome(Guid id) => _data.RemoveIncome(id);

    public IEnumerable<Transfer> GetTransfers() => _data.Transfers;
    public void AddTransfer(Transfer transfer) => _data.AddTransfer(transfer);
    public void UpdateTransfer(Transfer transfer) => _data.UpdateTransfer(transfer);
    public void DeleteTransfer(Guid id) => _data.RemoveTransfer(id);

    public IEnumerable<BalanceAdjustment> GetBalanceAdjustments() => _data.BalanceAdjustments;
    public void AddBalanceAdjustment(BalanceAdjustment adjustment) => _data.AddBalanceAdjustment(adjustment);
    public void UpdateBalanceAdjustment(BalanceAdjustment adjustment) => _data.UpdateBalanceAdjustment(adjustment);
    public void DeleteBalanceAdjustment(Guid id) => _data.RemoveBalanceAdjustment(id);
    public IEnumerable<ExternalPayment> GetExternalPayments() => _data.ExternalPayments;
    public void AddExternalPayment(ExternalPayment payment) => _data.AddExternalPayment(payment);
    public void UpdateExternalPayment(ExternalPayment payment) => _data.UpdateExternalPayment(payment);
    public void DeleteExternalPayment(Guid id) => _data.RemoveExternalPayment(id);

    public IEnumerable<AssetLine> GetAssetLines() => _data.AssetLines;
    public void AddAssetLine(AssetLine line) => _data.AddAssetLine(line);
    public void UpdateAssetLine(
        Guid id,
        string name,
        AssetSection section,
        Currency currency,
        string? note,
        bool isActive,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null) =>
        _data.UpdateAssetLine(id, name, section, currency, note, isActive, sourceAccount, sourceBroker);
    public bool MoveAssetLine(Guid id, MoveDirection direction) => _data.MoveAssetLine(id, direction);
    public void DeleteAssetLine(Guid id) => _data.RemoveAssetLine(id);

    public IEnumerable<AssetRecord> GetAssetRecords() => _data.AssetRecords;
    public void AddAssetRecord(AssetRecord record) => _data.AddAssetRecord(record);
    public void DeleteAssetRecord(Guid id) => _data.RemoveAssetRecord(id);

    public async Task<bool> ApplyAndSaveAsync(Func<bool> applyChanges)
    {
        ArgumentNullException.ThrowIfNull(applyChanges);

        if (_savePermission?.CanSave is false)
        {
            return false;
        }

        await _writeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!applyChanges())
            {
                return false;
            }

            // Serializing and writing stay together inside the gate. Splitting them would let a
            // thread holding an older document reach storage after one holding a newer document,
            // discarding the newer change with no error anywhere.
            var json = _serializer.Serialize(_data);
            await _storage.WriteAsync(json).ConfigureAwait(false);
            _lastPersistedJson = json;
            return true;
        }
        catch
        {
            _data = _serializer.Deserialize(_lastPersistedJson);
            throw;
        }
        finally
        {
            // Never conditional: skipping this on a storage failure would leave the singleton
            // repository permanently locked, hanging every later save instead of throwing.
            _writeGate.Release();
        }
    }

    public SyncStatus GetStatus() => _storage.GetStatus();

    public Task FlushAsync() => _storage.FlushAsync();
}
