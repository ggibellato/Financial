using System.Globalization;
using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Services;

internal sealed record AccountTransactionCursor(DateOnly Date, Guid Id, string Kind) : IComparable<AccountTransactionCursor>
{
    private const string DateFormat = "yyyy-MM-dd";
    private const char Separator = '_';
    private const int PartCount = 3;

    internal static AccountTransactionCursor Of(AccountTransactionDTO row) => new(row.Date, row.Id, row.Kind);

    internal static AccountTransactionCursor Parse(string text)
    {
        var parts = text.Split(Separator);
        return parts.Length == PartCount
            && DateOnly.TryParseExact(parts[0], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && Guid.TryParse(parts[1], out var id)
                ? new(date, id, parts[2])
                : throw new ArgumentException("The position in the transaction list is not valid.");
    }

    public int CompareTo(AccountTransactionCursor? other)
    {
        if (other is null)
            return 1;

        var newestFirst = other.Date.CompareTo(Date);
        if (newestFirst != 0)
            return newestFirst;

        var byId = Id.CompareTo(other.Id);
        return byId != 0 ? byId : string.CompareOrdinal(Kind, other.Kind);
    }

    public override string ToString() =>
        string.Join(Separator, Date.ToString(DateFormat, CultureInfo.InvariantCulture), Id, Kind);
}
