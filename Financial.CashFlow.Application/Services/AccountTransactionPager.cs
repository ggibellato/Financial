using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Services;

internal static class AccountTransactionPager
{
    private const int PageSize = 50;
    private const string InterestType = "Interest";
    private const string BlankOperationDescription = "Deposit from an income";

    internal static AccountTransactionPageDTO PageOf(IReadOnlyList<AccountTransactionDTO> rows, AccountTransactionSearchDTO search)
    {
        var after = search.Cursor is null ? null : AccountTransactionCursor.Parse(search.Cursor);
        var matching = Matching(rows, search);
        var remaining = matching
            .Select(row => (Position: AccountTransactionCursor.Of(row), Row: row))
            .Where(candidate => after is null || candidate.Position.CompareTo(after) > 0)
            .OrderBy(candidate => candidate.Position)
            .Take(PageSize + 1)
            .ToList();
        var page = remaining.Take(PageSize).ToList();

        return new AccountTransactionPageDTO
        {
            Transactions = page.Select(candidate => candidate.Row).ToList(),
            NextCursor = remaining.Count > PageSize ? page[^1].Position.ToString() : null,
            MatchingCount = matching.Count,
            TotalCount = rows.Count,
            AvailableTypes = rows.Select(TypeOf).Distinct().Order(StringComparer.Ordinal).ToList(),
            AvailableCategoryPaths = rows.Select(row => row.CategoryPath).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList()
        };
    }

    private static List<AccountTransactionDTO> Matching(IReadOnlyList<AccountTransactionDTO> rows, AccountTransactionSearchDTO search)
    {
        var types = search.Types?.ToHashSet();
        var categoryPaths = search.CategoryPaths?.ToHashSet();
        var description = search.Description?.Trim() ?? string.Empty;
        return rows
            .Where(row => types is null || types.Contains(TypeOf(row)))
            .Where(row => categoryPaths is null || (row.CategoryPath is { } path && categoryPaths.Contains(path)))
            .Where(row => description.Length == 0 || ShownDescription(row).Contains(description, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static string TypeOf(AccountTransactionDTO row) => row.IsInterest ? InterestType : row.Kind;

    private static string ShownDescription(AccountTransactionDTO row)
    {
        if (!string.IsNullOrEmpty(row.Description))
            return row.Description;

        return row.Operation is null ? string.Empty : BlankOperationDescription;
    }
}
