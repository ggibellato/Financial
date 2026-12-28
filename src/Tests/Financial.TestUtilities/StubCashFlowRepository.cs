using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Sync;

namespace Financial.TestUtilities;

/// <summary>
/// Shared in-memory <see cref="ICashFlowRepository"/> test double. Every collection is backed by a
/// real list so CRUD operations behave correctly regardless of which entity a given test exercises;
/// nothing is seeded by default. Adding a new member to <see cref="ICashFlowRepository"/> only
/// requires updating this one class instead of every service test file.
/// </summary>
public sealed class StubCashFlowRepository : ICashFlowRepository
{
    public List<Expense> Expenses { get; } = new();
    public List<PotTransaction> PotTransactions { get; } = new();
    public List<CardStatement> CardStatements { get; } = new();
    public List<RecurringBill> RecurringBills { get; } = new();
    public List<SettlementTransaction> SettlementTransactions { get; } = new();
    public List<InvestmentSnapshot> InvestmentSnapshots { get; } = new();
    public List<InvestmentAccount> InvestmentAccounts { get; } = new();
    public List<Account> Accounts { get; } = new();
    public List<IncomeSource> IncomeSources { get; } = new();
    public IReadOnlyList<Pot> ReservaPots => ReservaAccount.Find(Accounts)?.Pots ?? [];
    public IReadOnlyList<Account> CardAccounts => Accounts.Where(account => account.Has(Capability.HasStatements)).ToList();
    public List<Category> Categories { get; } = new();
    public List<Income> Incomes { get; } = new();
    public List<Transfer> Transfers { get; } = new();
    public List<BalanceAdjustment> BalanceAdjustments { get; } = new();
    public List<ExternalPayment> ExternalPayments { get; } = new();
    private readonly CashFlowData _assetData = CashFlowData.Create();
    public IReadOnlyCollection<AssetLine> AssetLines => _assetData.AssetLines;
    public IReadOnlyCollection<AssetRecord> AssetRecords => _assetData.AssetRecords;
    public List<TitheCarryForward> TitheCarryForwards { get; } = new();
    public DateOnly? TitheCarryForwardEffectiveFrom { get; set; }
    public DateOnly? TitheInvestmentIncomeIgnoredThrough { get; set; }

    public SyncStatus StatusToReturn { get; set; } = SyncStatus.Idle;

    public int SaveChangesCallCount { get; private set; }

    /// <summary>When true, the next <see cref="ApplyAndSaveAsync"/> that reaches the write throws
    /// once and resets to false.</summary>
    public bool ThrowOnNextSave { get; set; }

    /// <summary>When true, the next <see cref="GetRecurringBills"/> call throws once and resets to
    /// false, simulating a repository read failure.</summary>
    public bool ThrowOnNextGetRecurringBills { get; set; }

    /// <summary>When set, the next call to any read method wrapped with <see cref="CheckThrow{T}"/>
    /// throws this and resets to null - simulates an unexpected repository read failure so a
    /// caller's outer catch/rethrow can be exercised, without needing a dedicated flag per method.
    /// Set it immediately before the one call site under test, since it fires on whichever wrapped
    /// method the code under test reads from first.</summary>
    public Exception? ThrowOnNextRead { get; set; }

    private T CheckThrow<T>(T value)
    {
        if (ThrowOnNextRead is not null)
        {
            var ex = ThrowOnNextRead;
            ThrowOnNextRead = null;
            throw ex;
        }

        return value;
    }

    public StubCashFlowRepository(
        bool seedDefaultBanks = false, bool seedDefaultIncomeSources = false, bool seedDefaultPots = false,
        bool seedDefaultCreditCards = false, bool seedDefaultCategories = false)
    {
        if (seedDefaultBanks)
        {
            Accounts.AddRange(DefaultBanks());
        }

        if (seedDefaultIncomeSources)
        {
            IncomeSources.AddRange(DefaultIncomeSources(EnsureReserva()));
        }

        if (seedDefaultPots)
        {
            foreach (var pot in DefaultPots())
            {
                AddPot(pot);
            }
        }

        if (seedDefaultCreditCards)
        {
            Accounts.AddRange(DefaultCreditCards());
        }

        if (seedDefaultCategories)
        {
            Categories.AddRange(DefaultCategories());
        }
    }

    /// <summary>The 3 banks seeded in a real deployment by the CashFlowSpreadsheetImport migration tool.</summary>
    public static IEnumerable<Account> DefaultBanks() =>
    [
        TestAccounts.Bank("Barclays", roundUpEnabled: false),
        TestAccounts.Bank("Trading212", roundUpEnabled: true),
        TestAccounts.Bank("Chase", roundUpEnabled: true)
    ];

    /// <summary>The 4 income sources seeded in a real deployment by the CashFlowSpreadsheetImport migration tool.</summary>
    public static IEnumerable<IncomeSource> DefaultIncomeSources(Account reserva) =>
    [
        IncomeSource.Create("Gleison", IncomeGroup.Salary),
        IncomeSource.Create("Ariana", IncomeGroup.Salary, potsAccount: reserva),
        IncomeSource.Create("Lottery", IncomeGroup.NonReportable),
        IncomeSource.Create("DividendoJuros", IncomeGroup.DividendoJuros)
    ];

    public static IEnumerable<Pot> DefaultPots() =>
    [
        Pot.Create("Investimento", 33.33m),
        Pot.Create("HouseTreats", 33.33m),
        Pot.Create("Ariana", 16.67m),
        Pot.Create("Gleison", 16.67m)
    ];

    public static IEnumerable<Account> DefaultCreditCards() =>
    [
        TestAccounts.CreditCard("BarclaysPlatinumVisa8003"),
        TestAccounts.CreditCard("BarclaysPlatinumVisa6007"),
        TestAccounts.CreditCard("ChaseMaster4023"),
        TestAccounts.CreditCard("BaAmex"),
        TestAccounts.CreditCard("PaypalCredit")
    ];

    /// <summary>The 14 categories seeded in a real deployment by the CashFlowSpreadsheetImport migration tool.</summary>
    public static IEnumerable<Category> DefaultCategories() =>
    [
        Category.Create("Ariana"),
        Category.Create("Carro"),
        Category.Create("Casa"),
        Category.Create("Estudo"),
        Category.Create("Extras"),
        Category.Create("Familia"),
        Category.Create("Gleison"),
        Category.Create("Mercado"),
        Category.Create("Samuel"),
        Category.Create("Saude"),
        Category.Create("Viagem"),
        Category.Create("Dizimo", isTithe: true),
        Category.Create("Investimento", isInvestment: true),
        Category.Create("Reserva")
    ];

    public void SetOpeningBalance(string bankName, decimal openingBalance, DateOnly openingBalanceDate) =>
        Accounts.First(b => b.Name == bankName).SetOpeningBalance(openingBalance, openingBalanceDate);

    public void SetCardDueDate(Account card, DateOnly? dueDate)
    {
        if (dueDate is not { } date)
        {
            foreach (var dated in CardStatements.Where(existing => existing.CreditCard.Id == card.Id))
            {
                dated.SetDueDate(null);
            }

            return;
        }

        var statement = CardStatements.FirstOrDefault(existing => existing.IsFor(card.Id, date.Year, date.Month));
        if (statement is null)
        {
            statement = CardStatement.Create(card, date.Year, date.Month);
            CardStatements.Add(statement);
        }

        CardDueDate.SetOn(card, CardStatements, statement, date);
    }

    public IEnumerable<Expense> GetExpenses() => CheckThrow(Expenses);
    public void AddExpense(Expense expense) => Expenses.Add(expense);
    public void DeleteExpense(Guid id) => Expenses.RemoveAll(e => e.Id == id);

    public IEnumerable<PotTransaction> GetPotTransactions() => CheckThrow(PotTransactions);
    public void AddPotTransaction(PotTransaction movement) => PotTransactions.Add(movement);
    public void DeletePotTransaction(Guid id) => PotTransactions.RemoveAll(m => m.Id == id);

    public IEnumerable<CardStatement> GetCardStatements() => CheckThrow(CardStatements);
    public void AddCardStatement(CardStatement statement) => CardStatements.Add(statement);

    public IEnumerable<RecurringBill> GetRecurringBills()
    {
        if (ThrowOnNextGetRecurringBills)
        {
            ThrowOnNextGetRecurringBills = false;
            throw new InvalidOperationException("Simulated read failure.");
        }

        return RecurringBills;
    }

    public void AddRecurringBill(RecurringBill bill) => RecurringBills.Add(bill);
    public void DeleteRecurringBill(Guid id) => RecurringBills.RemoveAll(b => b.Id == id);

    public IEnumerable<SettlementTransaction> GetSettlementTransactions() => CheckThrow(SettlementTransactions);
    public void AddSettlementTransaction(SettlementTransaction entry) => SettlementTransactions.Add(entry);
    public void DeleteSettlementTransaction(Guid id) => SettlementTransactions.RemoveAll(e => e.Id == id);

    public IEnumerable<InvestmentSnapshot> GetInvestmentSnapshots() => CheckThrow(InvestmentSnapshots);
    public void AddInvestmentSnapshot(InvestmentSnapshot snapshot) => InvestmentSnapshots.Add(snapshot);

    public IEnumerable<InvestmentAccount> GetInvestmentAccounts() => CheckThrow(InvestmentAccounts);
    public void AddInvestmentAccount(InvestmentAccount account) => InvestmentAccounts.Add(account);
    public void DeleteInvestmentAccount(Guid id) => InvestmentAccounts.RemoveAll(a => a.Id == id);

    public IEnumerable<Account> GetAccounts() => CheckThrow(Accounts);
    public void AddAccount(Account account) => Accounts.Add(account);
    public void DeleteAccount(Guid id) => Accounts.RemoveAll(a => a.Id == id);

    public IEnumerable<IncomeSource> GetIncomeSources() => CheckThrow(IncomeSources);
    public void AddIncomeSource(IncomeSource incomeSource) => IncomeSources.Add(incomeSource);
    public void DeleteIncomeSource(Guid id) => IncomeSources.RemoveAll(s => s.Id == id);

    public void AddPot(Pot pot) => EnsureReserva().AddPot(pot);

    public Account EnsureReserva()
    {
        if (ReservaAccount.Find(Accounts) is { } reserva)
        {
            return reserva;
        }

        var created = TestAccounts.Pots("Reserva");
        Accounts.Add(created);
        return created;
    }

    public IEnumerable<Category> GetCategories() => CheckThrow(Categories);
    public void AddCategory(Category category) => Categories.Add(category);
    public void DeleteCategory(Guid id) => Categories.RemoveAll(c => c.Id == id);

    public IEnumerable<Income> GetIncomes() => CheckThrow(Incomes);
    public void AddIncome(Income income) => Incomes.Add(income);
    public void DeleteIncome(Guid id) => Incomes.RemoveAll(i => i.Id == id);

    public IEnumerable<Transfer> GetTransfers() => CheckThrow(Transfers);
    public void AddTransfer(Transfer transfer) => Transfers.Add(transfer);
    public void UpdateTransfer(Transfer transfer)
    {
        var index = Transfers.FindIndex(t => t.Id == transfer.Id);
        if (index >= 0)
        {
            Transfers[index] = transfer;
        }
    }
    public void DeleteTransfer(Guid id) => Transfers.RemoveAll(t => t.Id == id);

    public IEnumerable<BalanceAdjustment> GetBalanceAdjustments() => CheckThrow(BalanceAdjustments);
    public void AddBalanceAdjustment(BalanceAdjustment adjustment) => BalanceAdjustments.Add(adjustment);
    public void UpdateBalanceAdjustment(BalanceAdjustment adjustment)
    {
        var index = BalanceAdjustments.FindIndex(a => a.Id == adjustment.Id);
        if (index >= 0)
        {
            BalanceAdjustments[index] = adjustment;
        }
    }
    public void DeleteBalanceAdjustment(Guid id) => BalanceAdjustments.RemoveAll(a => a.Id == id);
    public IEnumerable<ExternalPayment> GetExternalPayments() => CheckThrow(ExternalPayments);
    public void AddExternalPayment(ExternalPayment payment) => ExternalPayments.Add(payment);
    public void UpdateExternalPayment(ExternalPayment payment) { }
    public void DeleteExternalPayment(Guid id) => ExternalPayments.RemoveAll(p => p.Id == id);

    public IEnumerable<AssetLine> GetAssetLines() => CheckThrow(AssetLines);
    public void AddAssetLine(AssetLine line) => _assetData.AddAssetLine(line);
    public void UpdateAssetLine(
        Guid id,
        string name,
        AssetSection section,
        Currency currency,
        string? note,
        bool isActive,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null) =>
        _assetData.UpdateAssetLine(id, name, section, currency, note, isActive, sourceAccount, sourceBroker);
    public bool MoveAssetLine(Guid id, MoveDirection direction) => _assetData.MoveAssetLine(id, direction);
    public void DeleteAssetLine(Guid id) => _assetData.RemoveAssetLine(id);

    public IEnumerable<AssetRecord> GetAssetRecords() => CheckThrow(AssetRecords);
    public void AddAssetRecord(AssetRecord record) => _assetData.AddAssetRecord(record);
    public void DeleteAssetRecord(Guid id) => _assetData.RemoveAssetRecord(id);

    public IEnumerable<TitheCarryForward> GetTitheCarryForwards() => TitheCarryForwards;
    public void AddTitheCarryForward(TitheCarryForward decision) => TitheCarryForwards.Add(decision);
    public DateOnly? GetTitheCarryForwardEffectiveFrom() => TitheCarryForwardEffectiveFrom;
    public void SetTitheCarryForwardEffectiveFrom(DateOnly date) => TitheCarryForwardEffectiveFrom = date;
    public DateOnly? GetTitheInvestmentIncomeIgnoredThrough() => TitheInvestmentIncomeIgnoredThrough;
    public void SetTitheInvestmentIncomeIgnoredThrough(DateOnly? month) => TitheInvestmentIncomeIgnoredThrough = month;

    /// <summary>Runs the mutation for real - the change lives in the delegate, so a stub that only
    /// counted would silently stop exercising it. Counts persisted writes, so a mutation that
    /// reports no change does not register as a save.</summary>
    public SyncStatus GetStatus() => StatusToReturn;

    public Task FlushAsync() => Task.CompletedTask;

    public Task<bool> ApplyAndSaveAsync(Func<bool> applyChanges)
    {
        if (!applyChanges())
        {
            return Task.FromResult(false);
        }

        SaveChangesCallCount++;
        if (ThrowOnNextSave)
        {
            ThrowOnNextSave = false;
            throw new InvalidOperationException("Simulated save failure.");
        }

        return Task.FromResult(true);
    }
}
