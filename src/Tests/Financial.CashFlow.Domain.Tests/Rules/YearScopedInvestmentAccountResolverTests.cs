using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class YearScopedInvestmentAccountResolverTests
{
    [Fact]
    public void ResolveForYear_CurrentYear_ReturnsOnlyActiveAccounts()
    {
        var active = InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false);
        var disabled = InvestmentAccount.Create("EverydaySaver", isActive: false, isLiability: false);
        var accounts = new[] { active, disabled };
        var snapshots = Array.Empty<InvestmentSnapshot>();

        var result = YearScopedInvestmentAccountResolver.ResolveForYear(accounts, snapshots, year: 2026, currentYear: 2026);

        result.Should().ContainSingle().Which.Should().Be(active);
    }

    [Fact]
    public void ResolveForYear_PastYear_ReturnsOnlyAccountsWithASnapshotThatYear()
    {
        var withSnapshot = InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false);
        var withoutSnapshot = InvestmentAccount.Create("Trading212Invested", isActive: true, isLiability: false);
        var accounts = new[] { withSnapshot, withoutSnapshot };
        var snapshots = new[] { InvestmentSnapshot.Create(withSnapshot, 2023, 5, 100m) };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear(accounts, snapshots, year: 2023, currentYear: 2026);

        result.Should().ContainSingle().Which.Should().Be(withSnapshot);
    }

    [Fact]
    public void ResolveForYear_PastYear_DisabledAccountWithSnapshotThatYear_StillIncluded()
    {
        var disabledButPresent = InvestmentAccount.Create("EverydaySaver", isActive: false, isLiability: false);
        var accounts = new[] { disabledButPresent };
        var snapshots = new[] { InvestmentSnapshot.Create(disabledButPresent, 2020, 3, 50m) };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear(accounts, snapshots, year: 2020, currentYear: 2026);

        result.Should().ContainSingle().Which.Should().Be(disabledButPresent);
    }

    [Fact]
    public void ResolveForYear_PastYear_ActiveAccountWithNoSnapshotThatYear_IsExcluded()
    {
        var openedLater = InvestmentAccount.Create("Trading212Invested", isActive: true, isLiability: false);
        var accounts = new[] { openedLater };
        var snapshots = new[] { InvestmentSnapshot.Create(openedLater, 2026, 1, 100m) };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear(accounts, snapshots, year: 2018, currentYear: 2026);

        result.Should().BeEmpty();
    }

    [Fact]
    public void ResolveForYear_PastYear_AccountWithANonZeroValueTheDecemberBefore_IsIncluded()
    {
        var emptiedInJanuary = InvestmentAccount.Create("EverydaySaver", isActive: false, isLiability: false);
        var snapshots = new[] { InvestmentSnapshot.Create(emptiedInJanuary, 2022, 12, 500m) };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear([emptiedInJanuary], snapshots, year: 2023, currentYear: 2026);

        result.Should().ContainSingle().Which.Should().Be(emptiedInJanuary);
    }

    [Theory]
    [InlineData(2022, 12, 0)]
    [InlineData(2022, 11, 500)]
    [InlineData(2021, 12, 500)]
    public void ResolveForYear_PastYear_AccountThatEndedTheYearBeforeAtZeroOrUnrecorded_IsExcluded(int snapshotYear, int snapshotMonth, int value)
    {
        var account = InvestmentAccount.Create("EverydaySaver", isActive: true, isLiability: false);
        var snapshots = new[] { InvestmentSnapshot.Create(account, snapshotYear, snapshotMonth, value) };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear([account], snapshots, year: 2023, currentYear: 2026);

        result.Should().BeEmpty();
    }

    [Fact]
    public void ResolveForYear_FutureYear_TreatedLikeCurrentYear()
    {
        var active = InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false);
        var disabled = InvestmentAccount.Create("EverydaySaver", isActive: false, isLiability: false);
        var accounts = new[] { active, disabled };

        var result = YearScopedInvestmentAccountResolver.ResolveForYear(accounts, Array.Empty<InvestmentSnapshot>(), year: 2027, currentYear: 2026);

        result.Should().ContainSingle().Which.Should().Be(active);
    }
}
