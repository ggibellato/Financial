using System;

namespace Financial.CashFlow.Domain.Rules;

public static class SnapshotAsOfDateResolver
{
    public static DateOnly LastDayOfPriorMonth(int year, int month) =>
        new DateOnly(year, month, 1).AddDays(-1);
}
