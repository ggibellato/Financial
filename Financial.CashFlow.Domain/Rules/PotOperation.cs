using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;

namespace Financial.CashFlow.Domain.Rules;

public enum PotOperationKind
{
    Deposit,
    Withdrawal
}

public enum PotDepositTarget
{
    ActivePots,
    OnePot
}

public enum InvestmentWithdrawalStatus
{
    Pending,
    Done
}

public enum PotOperationLock
{
    PaidStatement,
    CardPayment
}

public sealed record InvestmentWithdrawalChanges(IReadOnlyList<Expense> ToAdd, IReadOnlyList<Expense> ToDelete);

public sealed record PotOperation(
    Guid OperationId, Account PotsAccount, IReadOnlyList<PotTransaction> Transactions, IReadOnlyList<Expense> Expenses)
{
    public const string PaidByCardPaymentMessage = "This pot withdrawal is paid. Change or delete its card payment first.";

    public PotOperationKind Kind => Transactions.Any(transaction => transaction.Amount < 0) ? PotOperationKind.Withdrawal : PotOperationKind.Deposit;
    public DateOnly Date => Transactions[0].Date;
    public string Description => Transactions[0].Description;
    public decimal Amount => Transactions.Sum(transaction => Math.Abs(transaction.Amount));
    public PotDepositTarget? Into => (Kind, Transactions.Count) switch
    {
        (PotOperationKind.Withdrawal, _) => null,
        (_, 1) => PotDepositTarget.OnePot,
        _ => PotDepositTarget.ActivePots
    };
    public Pot? Pot => Into == PotDepositTarget.ActivePots ? null : Transactions[0].Pot;
    public IReadOnlyList<PotFundingLine> FundingLines => Kind == PotOperationKind.Deposit
        ? Expenses
            .Where(expense => expense.Category.Id == PotsAccount.Category?.Id)
            .Select(expense => new PotFundingLine(expense.PaymentSourceAccount!, expense.Value))
            .ToList()
        : [];
    public Account? Bank => ChosenExpense?.PaymentSourceAccount;
    public Category? Category => ChosenExpense?.Category;
    public Account? CreditCard => ChosenExpense?.CreditCard;
    public DateOnly? StatementMonth => ChosenExpense?.InvoiceDate;
    public decimal? RoundUpAmount => ChosenExpense?.RoundUpAmount;
    public bool IsPending => ChosenExpense?.IsPending ?? false;
    public InvestmentWithdrawalStatus? InvestmentWithdrawal => CreditCard is null ? null
        : InvestmentWithdrawalExpense is null ? InvestmentWithdrawalStatus.Pending
        : InvestmentWithdrawalStatus.Done;
    public Expense? InvestmentWithdrawalExpense =>
        CreditCard is null ? null : Expenses.FirstOrDefault(IsLinkedBankEntry);
    public Guid? IncomeId => Transactions.Select(transaction => transaction.Income?.Id).FirstOrDefault(id => id is not null);

    private Expense? ChosenExpense =>
        Kind == PotOperationKind.Withdrawal ? Expenses.FirstOrDefault(expense => expense.Value > 0) : null;

    private bool IsOnPaidStatement(IEnumerable<CardStatement> statements) =>
        CreditCard is not null && Expenses.Any(expense => CardChargeFilter.IsOnPaidStatement(expense, statements));

    public PotOperationLock? LockOn(IEnumerable<CardStatement> statements) =>
        IsOnPaidStatement(statements) ? PotOperationLock.PaidStatement
        : InvestmentWithdrawal == InvestmentWithdrawalStatus.Done ? PotOperationLock.CardPayment
        : null;

    public bool ChangesLockedFields(
        Guid potId, decimal amount, DateOnly date, Guid? bankId, Guid? creditCardId, DateOnly? statementMonth, bool isPending) =>
        potId != Pot?.Id
        || isPending != IsPending
        || amount != Amount
        || date != Date
        || bankId is not null
        || creditCardId != CreditCard?.Id
        || (statementMonth ?? StatementMonth) != StatementMonth;

    public Expense WithdrawFromInvestment(Account bank, DateOnly date)
    {
        var charge = ChosenExpense is { CreditCard: not null } chosen
            ? chosen
            : throw new InvalidOperationException("Only a card-paid withdrawal is withdrawn from the investment at statement payment.");
        var potsCategory = PotsAccount.Category
            ?? throw new ArgumentException($"Set a category on {PotsAccount.Name} first.");

        return Expense.Create(
            date, charge.Description, -charge.Value, potsCategory, bank, creditCard: null, operationId: OperationId, reportingMonth: charge.InvoiceDate);
    }

    public static bool IsLinkedBankEntry(Expense expense) => expense is { OperationId: not null, PaymentSourceAccount: not null };

    public static InvestmentWithdrawalChanges ChangesToMatch(
        IReadOnlyList<CardPaymentAllocation> payments, IReadOnlyCollection<PotOperation> withdrawals)
    {
        var paymentOf = payments
            .SelectMany(allocation => allocation.CoveredWithdrawals.Select(charge => (charge.OperationId, allocation.Payment)))
            .ToDictionary(covered => covered.OperationId!.Value, covered => covered.Payment);
        var toAdd = new List<Expense>();
        var toDelete = new List<Expense>();
        foreach (var withdrawal in withdrawals)
        {
            var payment = paymentOf.GetValueOrDefault(withdrawal.OperationId);
            var recorded = withdrawal.InvestmentWithdrawalExpense;
            if (payment is not null && recorded?.PaymentSourceAccount?.Id == payment.SourceAccount.Id && recorded.Date == payment.Date)
            {
                continue;
            }

            if (recorded is not null)
            {
                toDelete.Add(recorded);
            }

            if (payment is not null)
            {
                toAdd.Add(withdrawal.WithdrawFromInvestment(payment.SourceAccount, payment.Date));
            }
        }

        return new(toAdd, toDelete);
    }

    public void Relabel(string description, Category category)
    {
        foreach (var transaction in Transactions)
        {
            transaction.Update(PotsAccount, transaction.Pot, transaction.Amount, transaction.Date, description);
        }

        var chosen = ChosenExpense;
        foreach (var expense in Expenses)
        {
            expense.Relabel(description, expense == chosen ? category : expense.Category);
        }
    }

    public static IReadOnlyList<PotOperation> ReadOnStatement(
        Account card, int year, int month, IEnumerable<PotTransaction> transactions, IEnumerable<Expense> expenses, IEnumerable<Account> accounts) =>
        CardChargeFilter.ChargesFor(expenses, card, year, month)
            .Select(charge => charge.OperationId)
            .OfType<Guid>()
            .Distinct()
            .Select(operationId => Read(operationId, transactions, expenses, accounts))
            .OfType<PotOperation>()
            .ToList();

    public static PotOperation? Read(
        Guid operationId, IEnumerable<PotTransaction> transactions, IEnumerable<Expense> expenses, IEnumerable<Account> accounts)
    {
        var operationTransactions = transactions.Where(transaction => transaction.OperationId == operationId).ToList();
        var potsAccount = operationTransactions.Count == 0 ? null : operationTransactions[0].OwningAccount(accounts);
        if (potsAccount is null)
        {
            return null;
        }

        return new PotOperation(
            operationId, potsAccount, operationTransactions, expenses.Where(expense => expense.OperationId == operationId).ToList());
    }
}
