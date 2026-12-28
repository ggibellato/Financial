using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Sync;

namespace Financial.CashFlow.Application.Interfaces;

public interface ICashFlowRepository : ISyncStatusProvider
{
    IEnumerable<Expense> GetExpenses();
    void AddExpense(Expense expense);
    void DeleteExpense(Guid id);

    IEnumerable<PotTransaction> GetPotTransactions();
    void AddPotTransaction(PotTransaction movement);
    void DeletePotTransaction(Guid id);

    IEnumerable<CardStatement> GetCardStatements();
    void AddCardStatement(CardStatement statement);

    IEnumerable<RecurringBill> GetRecurringBills();
    void AddRecurringBill(RecurringBill bill);
    void DeleteRecurringBill(Guid id);

    IEnumerable<SettlementTransaction> GetSettlementTransactions();
    void AddSettlementTransaction(SettlementTransaction entry);
    void DeleteSettlementTransaction(Guid id);

    IEnumerable<InvestmentSnapshot> GetInvestmentSnapshots();
    void AddInvestmentSnapshot(InvestmentSnapshot snapshot);

    IEnumerable<InvestmentAccount> GetInvestmentAccounts();
    void AddInvestmentAccount(InvestmentAccount account);
    void DeleteInvestmentAccount(Guid id);

    IEnumerable<Account> GetAccounts();
    void AddAccount(Account account);
    void DeleteAccount(Guid id);

    IEnumerable<IncomeSource> GetIncomeSources();
    void AddIncomeSource(IncomeSource incomeSource);
    void DeleteIncomeSource(Guid id);

    IEnumerable<Category> GetCategories();
    void AddCategory(Category category);
    void DeleteCategory(Guid id);

    IEnumerable<TitheCarryForward> GetTitheCarryForwards();
    void AddTitheCarryForward(TitheCarryForward decision);
    DateOnly? GetTitheCarryForwardEffectiveFrom();
    void SetTitheCarryForwardEffectiveFrom(DateOnly date);
    DateOnly? GetTitheInvestmentIncomeIgnoredThrough();
    void SetTitheInvestmentIncomeIgnoredThrough(DateOnly? month);

    IEnumerable<Income> GetIncomes();
    void AddIncome(Income income);
    void DeleteIncome(Guid id);

    IEnumerable<Transfer> GetTransfers();
    void AddTransfer(Transfer transfer);
    void UpdateTransfer(Transfer transfer);
    void DeleteTransfer(Guid id);

    IEnumerable<BalanceAdjustment> GetBalanceAdjustments();
    void AddBalanceAdjustment(BalanceAdjustment adjustment);
    void UpdateBalanceAdjustment(BalanceAdjustment adjustment);
    void DeleteBalanceAdjustment(Guid id);

    IEnumerable<ExternalPayment> GetExternalPayments();
    void AddExternalPayment(ExternalPayment payment);
    void UpdateExternalPayment(ExternalPayment payment);
    void DeleteExternalPayment(Guid id);

    IEnumerable<AssetLine> GetAssetLines();
    void AddAssetLine(AssetLine line);
    void UpdateAssetLine(
        Guid id,
        string name,
        AssetSection section,
        Currency currency,
        string? note,
        bool isActive,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null);
    bool MoveAssetLine(Guid id, MoveDirection direction);
    void DeleteAssetLine(Guid id);

    IEnumerable<AssetRecord> GetAssetRecords();
    void AddAssetRecord(AssetRecord record);
    void DeleteAssetRecord(Guid id);

    /// <summary>
    /// Runs <paramref name="applyChanges"/> with exclusive access to the in-memory data, then
    /// persists the whole document when it reports a change.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Saving re-serializes the entire object graph, so a mutation running on another thread part
    /// way through that walk breaks it. Handing the mutation in is what puts both under the same
    /// exclusion; mutating an entity first and saving afterwards does not.
    /// </para>
    /// <para>
    /// The delegate must be synchronous, and must not call back into this method: the exclusion is
    /// not reentrant, so a nested call deadlocks the process rather than throwing. Calling the
    /// plain mutators above from inside it is expected and safe - they are not gated themselves.
    /// </para>
    /// <para>
    /// If the delegate or the write throws, the in-memory document is replaced by a fresh copy of
    /// the last one persisted before the exception propagates, so no half-applied or unsaved change
    /// survives to be written by a later save. Entities read before the failure belong to the
    /// discarded copy: read them again through this repository.
    /// </para>
    /// </remarks>
    /// <param name="applyChanges">
    /// Applies the change and returns true when something changed and must be persisted. Returning
    /// false means nothing changed: nothing is written.
    /// </param>
    /// <returns>What <paramref name="applyChanges"/> reported: true when the document was written.</returns>
    Task<bool> ApplyAndSaveAsync(Func<bool> applyChanges);
}
