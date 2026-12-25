using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Application.Tests.Validation;

[Trait("Category", "Unit")]
public class CashFlowReferenceResolverTests
{
    private readonly Account _reserva = TestAccounts.Pots("Reserva");
    private readonly Account[] _accounts;

    public CashFlowReferenceResolverTests()
    {
        _accounts = [TestAccounts.Bank("Barclays"), _reserva];
    }

    [Fact]
    public void ResolvePotsAccount_KnownId_ReturnsTheAccount()
    {
        var result = CashFlowReferenceResolver.ResolvePotsAccount(_accounts, _reserva.Id);

        result.Should().BeSameAs(_reserva);
    }

    [Fact]
    public void ResolvePotsAccount_NoId_ReturnsNull()
    {
        var result = CashFlowReferenceResolver.ResolvePotsAccount(_accounts, null);

        result.Should().BeNull();
    }

    [Fact]
    public void ResolvePotsAccount_UnknownId_Throws()
    {
        var unknownId = Guid.NewGuid();

        var act = () => CashFlowReferenceResolver.ResolvePotsAccount(_accounts, unknownId);

        act.Should().Throw<ArgumentException>().WithMessage($"Pots account '{unknownId}' is not recognized.");
    }

    [Fact]
    public void ResolveActiveCategory_SubLevelOfAnInactiveCategory_Throws()
    {
        var gleison = Category.Create("Gleison", isActive: false);
        var clothes = Category.Create("Clothes", parent: gleison);

        var act = () => CashFlowReferenceResolver.ResolveActiveCategory([gleison, clothes], clothes.Id);

        act.Should().Throw<ArgumentException>().WithMessage("Category 'Clothes' is inactive and cannot be used for new entries.");
    }

    [Fact]
    public void ResolveActiveCategory_SubLevelOfAnActiveCategory_ReturnsIt()
    {
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);

        var result = CashFlowReferenceResolver.ResolveActiveCategory([gleison, clothes], clothes.Id);

        result.Should().BeSameAs(clothes);
    }

    [Fact]
    public void ResolveActiveCategory_InactiveCategoryTheRecordAlreadyHolds_ReturnsIt()
    {
        var retired = Category.Create("Retired", isActive: false);

        var result = CashFlowReferenceResolver.ResolveActiveCategory([retired], retired.Id, currentCategoryId: retired.Id);

        result.Should().BeSameAs(retired);
    }

    [Fact]
    public void ResolveActiveCategory_DifferentInactiveCategoryThanTheRecordHolds_Throws()
    {
        var retired = Category.Create("Retired", isActive: false);
        var current = Category.Create("Current", isActive: false);

        var act = () => CashFlowReferenceResolver.ResolveActiveCategory([retired, current], retired.Id, currentCategoryId: current.Id);

        act.Should().Throw<ArgumentException>().WithMessage("Category 'Retired' is inactive and cannot be used for new entries.");
    }

    [Fact]
    public void ResolveActiveCategory_UnknownIdEqualToTheCurrentOne_Throws()
    {
        var unknownId = Guid.NewGuid();

        var act = () => CashFlowReferenceResolver.ResolveActiveCategory([Category.Create("Mercado")], unknownId, currentCategoryId: unknownId);

        act.Should().Throw<ArgumentException>().WithMessage($"Category '{unknownId}' is not recognized.");
    }
}
