using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CategoryTreeOrderTests
{
    [Fact]
    public void Of_ReturnsParentsBeforeChildrenAndSiblingsByNameInAnyCase()
    {
        var zeta = Category.Create("Zeta");
        var clothes = Category.Create("Clothes", parent: zeta);

        var result = CategoryTreeOrder.Of(
            [zeta, clothes, Category.Create("Shoes", parent: clothes), Category.Create("Bags", parent: zeta), Category.Create("alpha")]);

        result.Select(c => c.Path).Should().Equal("alpha", "Zeta", "Zeta › Bags", "Zeta › Clothes", "Zeta › Clothes › Shoes");
    }
}
