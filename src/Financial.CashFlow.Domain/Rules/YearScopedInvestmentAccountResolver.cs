using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Rules;

/// <summary>
/// Determines which investment accounts apply to a given year. For the current, in-progress
/// year (or any later year), every active account applies, so a new month can still be tracked
/// by hand before it's ever been imported. For any past year, an account applies only if it has
/// at least one persisted snapshot that year, or a non-zero one the December before: without the
/// second case, an account emptied in January and never typed as zero would take its fall out of
/// the year's net position. The account's current active/disabled status does not matter.
/// </summary>
public static class YearScopedInvestmentAccountResolver
{
    private const int December = MonthlySeries.MonthsInYear;

    public static IReadOnlyList<InvestmentAccount> ResolveForYear(
        IReadOnlyCollection<InvestmentAccount> accounts,
        IReadOnlyCollection<InvestmentSnapshot> snapshots,
        int year,
        int currentYear)
    {
        if (year >= currentYear)
        {
            return accounts.Where(a => a.IsActive).ToList();
        }

        var idsInScope = snapshots
            .Where(s => s.Year == year || IsNonZeroClosingValueOf(year - 1, s))
            .Select(s => s.Account.Id)
            .ToHashSet();

        return accounts.Where(a => idsInScope.Contains(a.Id)).ToList();
    }

    private static bool IsNonZeroClosingValueOf(int year, InvestmentSnapshot snapshot) =>
        snapshot.Year == year && snapshot.Month == December && snapshot.Value != 0m;
}
