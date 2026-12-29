using Financial.CashFlow.Domain.Entities;

namespace Financial.TestUtilities;

public static class TestCardStatements
{
    public static CardStatement MarkLegacyPaid(this CardStatement statement)
    {
        typeof(CardStatement).GetProperty(nameof(CardStatement.IsPaid))!.SetValue(statement, true);
        return statement;
    }

    public static CardStatement MarkLegacySettled(this CardStatement statement, DateOnly settledOn)
    {
        typeof(CardStatement).GetProperty(nameof(CardStatement.SettledOn))!.SetValue(statement, settledOn);
        return statement;
    }
}
