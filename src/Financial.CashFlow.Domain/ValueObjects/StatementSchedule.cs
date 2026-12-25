using System;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record StatementSchedule
{
    public const int MinClosingDay = 1;
    public const int MaxClosingDay = 28;
    public const int MinDueDays = 1;
    public const int MaxDueDays = 60;
    public const int DueDateWindowDays = 60;
    public const string ClosingDayRangeMessage = "Enter a day from 1 to 28.";
    public const string DueDaysRangeMessage = "Enter a number of days from 1 to 60.";
    public const string DueDaysWithoutClosingDayMessage = "Set the statement closing day before the due days.";

    public int ClosingDay { get; }
    public int? DueDays { get; }

    private StatementSchedule(int closingDay, int? dueDays)
    {
        ClosingDay = closingDay;
        DueDays = dueDays;
    }

    public static StatementSchedule? Create(int? closingDay, int? dueDays)
    {
        if (closingDay is not { } day)
        {
            return dueDays is null ? null : throw new ArgumentException(DueDaysWithoutClosingDayMessage);
        }

        if (day is < MinClosingDay or > MaxClosingDay)
        {
            throw new ArgumentException(ClosingDayRangeMessage);
        }

        if (dueDays is < MinDueDays or > MaxDueDays)
        {
            throw new ArgumentException(DueDaysRangeMessage);
        }

        return new(day, dueDays);
    }

    public DateOnly StatementMonthOf(DateOnly date)
    {
        var month = new DateOnly(date.Year, date.Month, 1);
        return date.Day <= ClosingDay ? month : month.AddMonths(1);
    }

    public DateOnly ClosingDate(int year, int month) => new(year, month, ClosingDay);

    public DateOnly? CalculatedDueDate(int year, int month) =>
        DueDays is { } days ? ClosingDate(year, month).AddDays(days) : null;

    public (DateOnly Earliest, DateOnly Latest) DueDateWindow(int year, int month)
    {
        var closing = ClosingDate(year, month);
        return (closing.AddDays(1), closing.AddDays(DueDateWindowDays));
    }
}
