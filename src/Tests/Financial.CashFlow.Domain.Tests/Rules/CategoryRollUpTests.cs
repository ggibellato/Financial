using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CategoryRollUpTests
{
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _gleison = Category.Create("Gleison");
    private readonly Category _clothes;
    private readonly Category _sportswear;

    public CategoryRollUpTests()
    {
        _clothes = Category.Create("Clothes", parent: _gleison);
        _sportswear = Category.Create("Sportswear", parent: _clothes);
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-01")]
    public void For_ExpensesAtThreeLevels_GivesEachItsDirectAmountAndItsTotal()
    {
        var totals = CategoryRollUp.For([Spend(_sportswear, 100m), Spend(_gleison, 40m), Spend(_clothes, 30m), Spend(_clothes, 20m)]);

        totals.Should().Equal(
            new CategoryTotal(_gleison, 40m, 190m),
            new CategoryTotal(_clothes, 50m, 150m),
            new CategoryTotal(_sportswear, 100m, 100m));
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-05")]
    public void For_SameNameUnderDifferentParents_KeepsThemApart()
    {
        var ariana = Category.Create("Ariana");
        var arianaClothes = Category.Create("Clothes", parent: ariana);

        var totals = CategoryRollUp.For([Spend(_clothes, 150m), Spend(arianaClothes, 60m)]);

        totals.Should().Equal(
            new CategoryTotal(ariana, 0m, 60m),
            new CategoryTotal(arianaClothes, 60m, 60m),
            new CategoryTotal(_gleison, 0m, 150m),
            new CategoryTotal(_clothes, 150m, 150m));
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-07")]
    public void For_RefundOnASubLevel_ReducesItAndItsAncestors()
    {
        var totals = CategoryRollUp.For([Spend(_clothes, 150m), Spend(_clothes, -30m), Spend(_gleison, 40m)]);

        totals.Should().Equal(new CategoryTotal(_gleison, 40m, 160m), new CategoryTotal(_clothes, 120m, 120m));
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-08")]
    public void For_AmountsThatCancelOut_KeepTheCategoryAtZero()
    {
        var totals = CategoryRollUp.For([Spend(_gleison, -50m), Spend(_clothes, 50m)]);

        totals.Should().Equal(new CategoryTotal(_gleison, -50m, 0m), new CategoryTotal(_clothes, 50m, 50m));
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-09")]
    public void For_TopLevelCategoriesOnly_GivesOneRowEachByName()
    {
        var mercado = Category.Create("Mercado");
        var casa = Category.Create("Casa");

        var totals = CategoryRollUp.For([Spend(mercado, 10m), Spend(casa, 20m), Spend(mercado, 5m)]);

        totals.Should().Equal(new CategoryTotal(casa, 20m, 20m), new CategoryTotal(mercado, 15m, 15m));
    }

    private Expense Spend(Category category, decimal value) =>
        Expense.Create(new DateOnly(2026, 9, 10), "Test expense", value, category, _barclays, null);
}
