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
        PendingPotCharges(expenses, OpenPotCharges(card, expenses, statements)).Sum(expense => expense.Value);

    public static IEnumerable<Expense> OpenPotCharges(Account card, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements) =>
        expenses.Where(expense => expense.IsPotWithdrawalCharge && expense.IsUnpaidChargeOn(card) && !IsOnPaidStatement(expense, statements));

    public static decimal PotLinkedOnStatement(Account card, IEnumerable<Expense> expenses, int year, int month) =>
        PendingPotCharges(
                expenses, ChargesFor(expenses, card, year, month).Where(expense => expense.IsPotWithdrawalCharge && expense.IsUnpaidChargeOn(card)))
            .Sum(expense => expense.Value);

    private static IEnumerable<Expense> PendingPotCharges(IEnumerable<Expense> expenses, IEnumerable<Expense> potCharges)
    {
        var recorded = expenses.Where(PotOperation.IsLinkedBankEntry).Select(expense => expense.OperationId).ToHashSet();
        return potCharges.Where(charge => !recorded.Contains(charge.OperationId));
    }

    public static decimal TotalOwed(Account card, IEnumerable<IAccountTransaction> records) =>
        -AccountBalanceRule.Balance(card, DateOnly.MaxValue, records);

    public static decimal Credit(Account card, IEnumerable<IAccountTransaction> records) =>
        CreditOf(TotalOwed(card, records));

    public static decimal CreditOf(decimal totalOwed) => Math.Max(0m, -totalOwed);

    public static bool IsStatementPaid(IEnumerable<CardStatement> statements, Account card, int year, int month) =>
        statements.Any(statement => statement.IsClosed && statement.IsFor(card.Id, year, month));
}
