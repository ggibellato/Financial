using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;

namespace Financial.CashFlow.Domain.Rules;

public static class CardChargeFilter
{
    public static IEnumerable<Expense> ChargesFor(IEnumerable<Expense> expenses, Account card, int year, int month) =>
        expenses.Where(expense => expense.CreditCard?.Id == card.Id
            && expense.InvoiceDate is { } invoiceDate
            && invoiceDate.Year == year
            && invoiceDate.Month == month);

    public static IEnumerable<Expense> SettledChargesFor(IEnumerable<Expense> expenses, Account card, int year, int month) =>
        ChargesFor(expenses, card, year, month).Where(expense => expense.PaymentStatus == ExpensePaymentStatus.CreditCardSettled);

    public static bool IsPaid(Expense expense, IEnumerable<CardStatement> statements) =>
        expense.PaymentStatus == ExpensePaymentStatus.CreditCardSettled || IsPaidThroughStatement(expense, statements);

    public static bool IsOnPaidStatement(Expense expense, IEnumerable<CardStatement> statements) =>
        expense is { CreditCard: { } card, InvoiceDate: { } invoiceDate }
        && IsStatementPaid(statements, card, invoiceDate.Year, invoiceDate.Month);

    public static bool IsPaidThroughStatement(Expense expense, IEnumerable<CardStatement> statements) =>
        expense is { PaymentStatus: ExpensePaymentStatus.CreditCardCharge, HasZeroPercentOffer: false } && IsOnPaidStatement(expense, statements);

    public static decimal PotLinkedOwed(Account card, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements) =>
        PendingPotTotal(expenses, OpenPotCharges(card, expenses, statements));

    public static decimal PotLinkedOnStatement(Account card, IEnumerable<Expense> expenses, int year, int month) =>
        PendingPotTotal(expenses, UnpaidPotCharges(card, ChargesFor(expenses, card, year, month)));

    public static IEnumerable<Expense> OpenPotCharges(Account card, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements) =>
        UnpaidPotCharges(card, expenses).Where(charge => !IsOnPaidStatement(charge, statements));

    private static IEnumerable<Expense> UnpaidPotCharges(Account card, IEnumerable<Expense> charges) =>
        charges.Where(charge => charge.IsPotWithdrawalCharge && charge.IsUnpaidChargeOn(card));

    private static decimal PendingPotTotal(IEnumerable<Expense> expenses, IEnumerable<Expense> potCharges)
    {
        var recorded = expenses.Where(PotOperation.IsLinkedBankEntry).Select(entry => entry.OperationId).ToHashSet();
        return potCharges.Where(charge => !recorded.Contains(charge.OperationId)).Sum(charge => charge.Value);
    }

    public static decimal TotalOwed(Account card, IEnumerable<IAccountTransaction> records) =>
        -AccountBalanceRule.Balance(card, DateOnly.MaxValue, records);

    public static decimal Credit(Account card, IEnumerable<IAccountTransaction> records) =>
        CreditOf(TotalOwed(card, records));

    public static decimal CreditOf(decimal totalOwed) => Math.Max(0m, -totalOwed);

    public static bool IsStatementPaid(IEnumerable<CardStatement> statements, Account card, int year, int month) =>
        statements.Any(statement => statement.IsClosed && statement.IsFor(card.Id, year, month));
}
