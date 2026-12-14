using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Rules;

public enum CardDueDateSource
{
    FromStatement,
    Calculated
}

public sealed record ResolvedDueDate(DateOnly Date, CardDueDateSource Source);

public sealed record CardDueDateEntry(DateOnly StatementMonth, DateOnly DueDate);

public static class CardDueDate
{
    public static ResolvedDueDate? ResolveFor(Account card, int year, int month, CardStatement? storedStatement)
    {
        if (storedStatement?.DueDate is { } typed)
            return new(typed, CardDueDateSource.FromStatement);

        return card.StatementSchedule?.CalculatedDueDate(year, month) is { } calculated
            ? new(calculated, CardDueDateSource.Calculated)
            : null;
    }

    public static CardDueDateEntry? For(
        Account card, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements, IEnumerable<Transfer> transfers, DateOnly today)
    {
        var statementList = statements.ToList();
        if (card.StatementSchedule is not { DueDays: not null } schedule)
            return LatestTypedDueDate(card, statementList);

        var (year, month, stored) = OldestClosedStillOwing(card, schedule, expenses, statementList, transfers, today)
            ?? NextToClose(card, schedule, statementList, today);

        return ResolveFor(card, year, month, stored) is { } resolved ? new(new DateOnly(year, month, 1), resolved.Date) : null;
    }

    public static (DateOnly Earliest, DateOnly Latest) DueDateWindow(Account card, int year, int month)
    {
        if (card.StatementSchedule is { } schedule)
            return schedule.DueDateWindow(year, month);

        var first = new DateOnly(year, month, 1);
        return (first, first.AddMonths(1).AddDays(-1));
    }

    public static DateOnly? FirstOpenStatementMonth(Account card, IEnumerable<CardStatement> statements)
    {
        var statementList = statements.ToList();
        if (card.StatementSchedule is not null)
            return MonthAfterLatestClosed(card, statementList);

        if (LatestTypedDueDate(card, statementList) is not { } entry)
            return null;

        var month = entry.StatementMonth.AddMonths(1);
        while (CardChargeFilter.IsStatementPaid(statementList, card, month.Year, month.Month))
            month = month.AddMonths(1);

        return month;
    }

    public static void SetOn(Account card, IEnumerable<CardStatement> statements, CardStatement statement, DateOnly dueDate)
    {
        EnsureWithinWindow(card, statement.Year, statement.Month, dueDate);

        if (card.StatementSchedule?.DueDays is null)
        {
            foreach (var later in statements.Where(candidate => candidate.CreditCard.Id == card.Id && candidate.IsAfter(statement.Year, statement.Month)))
            {
                later.SetDueDate(null);
            }
        }

        statement.SetDueDate(dueDate);
    }

    public static void EnsureDueDateAllowed(Account card, CardStatementLedgerMonth month, DateOnly? newDueDate)
    {
        if (month.Status == CardStatementLedgerStatus.Paid)
        {
            throw new ArgumentException($"The {MonthLabel(month.Year, month.Month)} statement is paid, so its due date can't change.");
        }

        if (newDueDate is { } date)
        {
            EnsureWithinWindow(card, month.Year, month.Month, date);
        }
    }

    private static (int Year, int Month, CardStatement? Stored)? OldestClosedStillOwing(
        Account card,
        StatementSchedule schedule,
        IEnumerable<Expense> expenses,
        List<CardStatement> statements,
        IEnumerable<Transfer> transfers,
        DateOnly today)
    {
        if (card.TracksZeroPercentOffers)
        {
            return CardPaymentOrder.For(card, expenses, statements, transfers, today).Statements.FirstOrDefault(row => row.IsShort)
                is { } stillShort
                ? (stillShort.Year, stillShort.Month, stillShort.Statement)
                : null;
        }

        return CardStatementLedger.For(card, expenses, statements, transfers, today.Year, today.Month)
            .FirstOrDefault(row => row.IsUnpaid && schedule.ClosingDate(row.Year, row.Month) <= today) is { } unpaid
            ? (unpaid.Year, unpaid.Month, unpaid.Statement)
            : null;
    }

    private static (int Year, int Month, CardStatement? Stored) NextToClose(
        Account card, StatementSchedule schedule, IEnumerable<CardStatement> statements, DateOnly today)
    {
        var month = schedule.StatementMonthOf(today);
        return (month.Year, month.Month, statements.FirstOrDefault(statement => statement.IsFor(card.Id, month.Year, month.Month)));
    }

    private static CardDueDateEntry? LatestTypedDueDate(Account card, IEnumerable<CardStatement> statements) =>
        statements
            .Where(statement => statement.CreditCard.Id == card.Id && statement.DueDate is not null)
            .MaxBy(statement => (statement.Year, statement.Month)) is { } latest
            ? new(new DateOnly(latest.Year, latest.Month, 1), latest.DueDate!.Value)
            : null;

    private static DateOnly? MonthAfterLatestClosed(Account card, IEnumerable<CardStatement> statements) =>
        statements.Where(statement => statement.CreditCard.Id == card.Id && statement.IsClosed).MaxBy(statement => (statement.Year, statement.Month)) is { } latest
            ? new DateOnly(latest.Year, latest.Month, 1).AddMonths(1)
            : null;

    private static void EnsureWithinWindow(Account card, int year, int month, DateOnly dueDate)
    {
        var (earliest, latest) = DueDateWindow(card, year, month);
        if (dueDate >= earliest && dueDate <= latest)
            return;

        throw new ArgumentException(card.StatementSchedule is null
            ? $"The due date must be in {MonthLabel(year, month)}."
            : $"The due date must be between {DayLabel(earliest)} and {DayLabel(latest)}.");
    }

    private static string MonthLabel(int year, int month) =>
        new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    private static string DayLabel(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
