using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CategoryServiceTests
{
    private static readonly Microsoft.Extensions.Logging.ILogger<CategoryService> Logger = NullLogger<CategoryService>.Instance;

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly CategoryService _sut;

    public CategoryServiceTests()
    {
        _repository = new StubCashFlowRepository(seedDefaultCategories: true);
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    private CategoryService CreateService(StubCashFlowRepository? repository = null) =>
        new(repository ?? _repository, _tracer, Logger);

    [Fact]
    public void GetCategories_MapsEveryRepositoryCategoryToADto()
    {
        var result = _sut.GetCategories();

        result.Should().HaveCount(_repository.Categories.Count);
        result.Should().Contain(c => c.Name == "Mercado" && !c.IsInvestment && !c.IsTithe);
    }

    [Fact]
    public void GetCategories_RecordsSuccessfulSpan()
    {
        _sut.GetCategories();

        var span = _tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("CashFlow.CategoryService.GetCategories");
        span.Attributes[TelemetryAttributeKeys.BoundedContext].Should().Be("CashFlow");
        span.Attributes[TelemetryAttributeKeys.EntityType].Should().Be("Category");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }

    [Fact]
    public async Task CreateCategoryAsync_WithValidRequest_AddsAndSaves()
    {
        var repository = new StubCashFlowRepository();
        var sut = CreateService(repository);
        var request = new CategoryCreateDTO { Name = "Lazer", Active = true, IsInvestment = false, IsTithe = false };

        var result = await sut.CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            result.Name.Should().Be("Lazer");
            result.Active.Should().BeTrue();
            result.HasReferences.Should().BeFalse();
            repository.Categories.Should().ContainSingle(c => c.Name == "Lazer");
            repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.CategoryService.CreateCategory").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Fact]
    public async Task CreateCategoryAsync_BlankName_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var sut = CreateService(repository);
        var request = new CategoryCreateDTO { Name = "   ", Active = true, IsInvestment = false, IsTithe = false };

        var act = async () => await sut.CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>();
            repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.CategoryService.CreateCategory");
        }
    }

    [Theory]
    [InlineData("Mercado")]
    [InlineData("mercado")]
    [InlineData("MERCADO")]
    public async Task CreateCategoryAsync_WithDuplicateNameInAnyCase_ThrowsAndWritesNothing(string name)
    {
        var repository = new StubCashFlowRepository();
        repository.Categories.Add(Category.Create("Mercado"));
        var sut = CreateService(repository);
        var request = new CategoryCreateDTO { Name = name, Active = true, IsInvestment = false, IsTithe = false };

        var act = async () => await sut.CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage($"A category named \"{name}\" already exists.");
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_WithValidRequest_UpdatesAndSaves()
    {
        var repository = new StubCashFlowRepository();
        var category = Category.Create("Mercado");
        repository.Categories.Add(category);
        var sut = CreateService(repository);
        var request = new CategoryUpdateDTO { Name = "Casa", Active = false, IsInvestment = true, IsTithe = true };

        var result = await sut.UpdateCategoryAsync(category.Id, request);

        using (new AssertionScope())
        {
            result.Name.Should().Be("Casa");
            result.Active.Should().BeFalse();
            result.IsInvestment.Should().BeTrue();
            result.IsTithe.Should().BeTrue();
            repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.CategoryService.UpdateCategory").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(category.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var repository = new StubCashFlowRepository();
        var sut = CreateService(repository);
        var request = new CategoryUpdateDTO { Name = "Casa", Active = true, IsInvestment = false, IsTithe = false };

        var act = async () => await sut.UpdateCategoryAsync(Guid.NewGuid(), request);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.CategoryService.UpdateCategory");
    }

    [Theory]
    [InlineData("Casa")]
    [InlineData("casa")]
    [InlineData("CASA")]
    public async Task UpdateCategoryAsync_WithDuplicateNameInAnyCase_ThrowsAndWritesNothing(string name)
    {
        var repository = new StubCashFlowRepository();
        var mercado = Category.Create("Mercado");
        var casa = Category.Create("Casa");
        repository.Categories.Add(mercado);
        repository.Categories.Add(casa);
        var sut = CreateService(repository);
        var request = new CategoryUpdateDTO { Name = name, Active = true, IsInvestment = false, IsTithe = false };

        var act = async () => await sut.UpdateCategoryAsync(mercado.Id, request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage($"A category named \"{name}\" already exists.");
            mercado.Name.Should().Be("Mercado");
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_KeepingItsOwnNameInAnotherCase_Saves()
    {
        var repository = new StubCashFlowRepository();
        var mercado = Category.Create("mercado");
        repository.Categories.Add(mercado);
        var sut = CreateService(repository);
        var request = new CategoryUpdateDTO { Name = "Mercado", Active = true, IsInvestment = false, IsTithe = false };

        await sut.UpdateCategoryAsync(mercado.Id, request);

        using (new AssertionScope())
        {
            mercado.Name.Should().Be("Mercado");
            repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_WithNoReferences_RemovesAndSaves()
    {
        var repository = new StubCashFlowRepository();
        var category = Category.Create("Mercado");
        repository.Categories.Add(category);
        var sut = CreateService(repository);

        await sut.DeleteCategoryAsync(category.Id);

        using (new AssertionScope())
        {
            repository.Categories.Should().BeEmpty();
            repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.CategoryService.DeleteCategory").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(category.Id.ToString());
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var repository = new StubCashFlowRepository();
        var sut = CreateService(repository);

        var act = async () => await sut.DeleteCategoryAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task DeleteCategoryAsync_ReferencedByExpense_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var category = Category.Create("Mercado");
        var bank = TestAccounts.Bank("Barclays", roundUpEnabled: false);
        repository.Categories.Add(category);
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "Groceries", 50m, category, bank, null));
        var sut = CreateService(repository);

        var act = async () => await sut.DeleteCategoryAsync(category.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<EntityInUseException>();
            repository.Categories.Should().ContainSingle();
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_SetOnAPotsAccount_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var category = Category.Create("Reserva");
        repository.Categories.Add(category);
        repository.Accounts.Add(TestAccounts.Pots("Reserva", category: category));
        var sut = CreateService(repository);

        var act = async () => await sut.DeleteCategoryAsync(category.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<EntityInUseException>().WithMessage("Reserva is the category of the account Reserva. Choose another category for that account first.");
            repository.Categories.Should().ContainSingle();
            repository.SaveChangesCallCount.Should().Be(0);
        }

        _tracer.ShouldHaveFailedSpan<EntityInUseException>("CashFlow.CategoryService.DeleteCategory");
    }

    [Fact]
    public void GetCategories_SetOnAPotsAccount_HasReferencesIsTrueForItOnly()
    {
        var repository = new StubCashFlowRepository();
        var reserva = Category.Create("Reserva");
        repository.Categories.Add(reserva);
        repository.Categories.Add(Category.Create("Mercado"));
        repository.Accounts.Add(TestAccounts.Pots("Reserva", category: reserva));
        var sut = CreateService(repository);

        var result = sut.GetCategories();

        result.Select(c => (c.Name, c.HasReferences)).Should().BeEquivalentTo([("Reserva", true), ("Mercado", false)]);
    }

    [Fact]
    public void GetCategories_WhenReferencedByExpense_HasReferencesIsTrue()
    {
        var repository = new StubCashFlowRepository();
        var category = Category.Create("Mercado");
        var bank = TestAccounts.Bank("Barclays", roundUpEnabled: false);
        repository.Categories.Add(category);
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "Groceries", 50m, category, bank, null));
        var sut = CreateService(repository);

        var result = sut.GetCategories();

        result.Should().ContainSingle(c => c.Name == "Mercado" && c.HasReferences);
    }

    [Fact]
    public void GetCategories_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        Action act = () => _sut.GetCategories();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.CategoryService.GetCategories");
    }

    [Fact]
    public void GetCategories_SubLevelOfAnInactiveCategory_ReportsTreeFieldsAndItsOwnActive()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison", isActive: false);
        var clothes = Category.Create("Clothes", parent: gleison);
        repository.Categories.AddRange([gleison, clothes]);

        var result = CreateService(repository).GetCategories();

        using (new AssertionScope())
        {
            result[0].Should().BeEquivalentTo(new { ParentId = (Guid?)null, Path = "Gleison", Depth = 0, Active = false, IsEffectivelyActive = false, HasSubcategories = true });
            result[1].Should().BeEquivalentTo(new { ParentId = (Guid?)gleison.Id, Path = "Gleison › Clothes", Depth = 1, Active = true, IsEffectivelyActive = false, HasSubcategories = false });
        }
    }

    [Fact]
    public async Task CreateCategoryAsync_UnderATitheCategory_TakesItsFlagsAndIgnoresTheFlagsSent()
    {
        var repository = new StubCashFlowRepository();
        var dizimo = Category.Create("Dizimo", isTithe: true);
        repository.Categories.Add(dizimo);
        var request = NewCategory("Offer", dizimo.Id, isInvestment: true, isTithe: false);

        var result = await CreateService(repository).CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            result.Should().BeEquivalentTo(new { ParentId = (Guid?)dizimo.Id, Path = "Dizimo › Offer", Depth = 1, IsInvestment = false, IsTithe = true });
            repository.Categories.Single(c => c.Name == "Offer").Parent.Should().BeSameAs(dizimo);
            repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task CreateCategoryAsync_UnknownParent_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var request = NewCategory("Offer", Guid.NewGuid());

        var act = async () => await CreateService(repository).CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("The parent category was not found.");
            repository.Categories.Should().BeEmpty();
            repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.CategoryService.CreateCategory");
        }
    }

    [Fact]
    public async Task CreateCategoryAsync_SameNameUnderDifferentParents_Succeeds()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var ariana = Category.Create("Ariana");
        repository.Categories.AddRange([gleison, ariana, Category.Create("Clothes"), Category.Create("Clothes", parent: gleison)]);
        var request = NewCategory("clothes", ariana.Id);

        var result = await CreateService(repository).CreateCategoryAsync(request);

        result.Path.Should().Be("Ariana › clothes");
    }

    [Fact]
    public async Task CreateCategoryAsync_SameNameUnderTheSameParent_ThrowsNamingTheParent()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        repository.Categories.AddRange([gleison, Category.Create("Clothes", parent: gleison)]);
        var request = NewCategory("CLOTHES", gleison.Id);

        var act = async () => await CreateService(repository).CreateCategoryAsync(request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage("A category named \"CLOTHES\" already exists under Gleison.");
            repository.Categories.Should().HaveCount(2);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_WithANewParent_MovesTheCategory()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes");
        repository.Categories.AddRange([gleison, clothes]);
        var request = Update("Clothes", gleison.Id);

        var result = await CreateService(repository).UpdateCategoryAsync(clothes.Id, request);

        using (new AssertionScope())
        {
            result.Path.Should().Be("Gleison › Clothes");
            clothes.Parent.Should().BeSameAs(gleison);
            repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_WithoutAParent_MovesASubLevelToTheTopLevel()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);
        repository.Categories.AddRange([gleison, clothes]);
        var request = Update("Clothes", null);

        var result = await CreateService(repository).UpdateCategoryAsync(clothes.Id, request);

        using (new AssertionScope())
        {
            result.ParentId.Should().BeNull();
            clothes.Parent.Should().BeNull();
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_SubLevelKeepingItsParent_IgnoresTheFlagsSent()
    {
        var repository = new StubCashFlowRepository();
        var dizimo = Category.Create("Dizimo", isTithe: true);
        var offer = Category.Create("Offer", parent: dizimo);
        repository.Categories.AddRange([dizimo, offer]);
        var request = Update("Offering", dizimo.Id, isInvestment: true, isTithe: false);

        var result = await CreateService(repository).UpdateCategoryAsync(offer.Id, request);

        result.Should().BeEquivalentTo(new { Name = "Offering", IsInvestment = false, IsTithe = true, ParentId = (Guid?)dizimo.Id });
    }

    [Fact]
    public async Task UpdateCategoryAsync_UnderOneOfItsSubCategories_ThrowsAndKeepsItsParent()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);
        repository.Categories.AddRange([gleison, clothes]);
        var request = Update("Gleison", clothes.Id);

        var act = async () => await CreateService(repository).UpdateCategoryAsync(gleison.Id, request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("A category can't be moved under itself or one of its sub-categories.");
            gleison.Parent.Should().BeNull();
            repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.CategoryService.UpdateCategory");
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_MoveOutOfTheTitheTree_ThrowsAndKeepsItsParent()
    {
        var repository = new StubCashFlowRepository();
        var dizimo = Category.Create("Dizimo", isTithe: true);
        var offer = Category.Create("Offer", parent: dizimo);
        repository.Categories.AddRange([dizimo, offer]);
        var request = Update("Offer", null, isInvestment: false, isTithe: true);

        var act = async () => await CreateService(repository).UpdateCategoryAsync(offer.Id, request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(
                "Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.");
            offer.Parent.Should().BeSameAs(dizimo);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_SameNameAsASiblingAtTheDestination_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes");
        repository.Categories.AddRange([gleison, clothes, Category.Create("Clothes", parent: gleison)]);
        var request = Update("Clothes", gleison.Id);

        var act = async () => await CreateService(repository).UpdateCategoryAsync(clothes.Id, request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage("A category named \"Clothes\" already exists under Gleison.");
            clothes.Parent.Should().BeNull();
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_WithSubCategories_ThrowsAndWritesNothing()
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        repository.Categories.AddRange([gleison, Category.Create("Clothes", parent: gleison)]);

        var act = async () => await CreateService(repository).DeleteCategoryAsync(gleison.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>()).WithMessage("Delete or move the sub-categories of Gleison first.");
            repository.Categories.Should().HaveCount(2);
            repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<EntityInUseException>("CashFlow.CategoryService.DeleteCategory");
        }
    }

    [Fact]
    public void GetCategories_ReportsTheExpensesSubCategoriesAndPotsAccountOfEachCategoryItself()
    {
        var (repository, gleison, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 2, "Sportswear", "Shoes");
        repository.Accounts.Add(TestAccounts.Pots("Pots", category: gleison));

        var result = CreateService(repository).GetCategories();

        using (new AssertionScope())
        {
            result.Single(c => c.Id == gleison.Id).Should().BeEquivalentTo(
                new { ExpenseCount = 0, SubcategoryCount = 1, PotsAccountName = "Pots", HasReferences = true, HasSubcategories = true });
            result.Single(c => c.Id == clothes.Id).Should().BeEquivalentTo(
                new { ExpenseCount = 2, SubcategoryCount = 2, PotsAccountName = (string?)null, HasReferences = true, HasSubcategories = true });
            result.Single(c => c.Name == "Shoes").Should().BeEquivalentTo(
                new { ExpenseCount = 0, SubcategoryCount = 0, PotsAccountName = (string?)null, HasReferences = false, HasSubcategories = false });
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_ReturnsTheCountsOfTheCategory()
    {
        var (repository, gleison, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 1, "Sportswear");

        var result = await CreateService(repository).UpdateCategoryAsync(clothes.Id, Update("Clothing", gleison.Id));

        result.Should().BeEquivalentTo(new { ExpenseCount = 1, SubcategoryCount = 1, PotsAccountName = (string?)null });
    }

    [Fact]
    public async Task DeleteCategoryAsync_MovingToTheParent_MovesEverythingInOneSave()
    {
        var (repository, gleison, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 2, "Sportswear");
        var bill = RecurringBill.Create(5, "Laundry", 20m, Area.UK, string.Empty, null, null);
        bill.MarkPaid(clothes.Id);
        repository.RecurringBills.Add(bill);

        await CreateService(repository).DeleteCategoryAsync(clothes.Id, moveToParent: true);

        using (new AssertionScope())
        {
            repository.Categories.Select(c => c.Path).Should().BeEquivalentTo("Gleison", "Gleison › Sportswear");
            repository.Expenses.Should().HaveCount(2).And.OnlyContain(e => e.Category == gleison && e.Description == "Shirt");
            bill.LastPaidCategoryId.Should().Be(gleison.Id);
            repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.CategoryService.DeleteCategory");
        }
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-01")]
    public async Task DeleteCategoryAsync_UnusedSubLevel_IsDeletedWithoutTheMoveInstructionAndItsBillRemembersTheParent()
    {
        var (repository, gleison, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 0);
        var bill = RecurringBill.Create(5, "Laundry", 20m, Area.UK, string.Empty, null, null);
        bill.MarkPaid(clothes.Id);
        repository.RecurringBills.Add(bill);

        await CreateService(repository).DeleteCategoryAsync(clothes.Id);

        using (new AssertionScope())
        {
            repository.Categories.Should().Equal(gleison);
            bill.LastPaidCategoryId.Should().Be(gleison.Id);
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_SubCategoryNamedLikeTheDeletedOne_IsNotAClash()
    {
        var (repository, _, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 0, "Clothes");

        await CreateService(repository).DeleteCategoryAsync(clothes.Id, moveToParent: true);

        repository.Categories.Select(c => c.Path).Should().BeEquivalentTo("Gleison", "Gleison › Clothes");
    }

    [Fact]
    public async Task DeleteCategoryAsync_NameClashUnderTheParent_ThrowsAndMovesNothing()
    {
        var (repository, gleison, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 1, "Shoes", "Sportswear");
        repository.Categories.Add(Category.Create("SPORTSWEAR", parent: gleison));

        var act = async () => await CreateService(repository).DeleteCategoryAsync(clothes.Id, moveToParent: true);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage(
                "Gleison already has a sub-category named \"Sportswear\". Rename one of them first.");
            repository.Categories.Single(c => c.Name == "Shoes").Parent.Should().BeSameAs(clothes);
            repository.Expenses.Single().Category.Should().BeSameAs(clothes);
            repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<DuplicateNameException>("CashFlow.CategoryService.DeleteCategory");
        }
    }

    [Theory]
    [InlineData(1, 0, "Clothes has 1 expense. Move them to Gleison to delete it.")]
    [InlineData(2, 0, "Clothes has 2 expenses. Move them to Gleison to delete it.")]
    [InlineData(0, 1, "Clothes has 1 sub-category. Move them to Gleison to delete it.")]
    [InlineData(1, 2, "Clothes has 1 expense and 2 sub-categories. Move them to Gleison to delete it.")]
    public async Task DeleteCategoryAsync_SubLevelInUseWithoutTheMoveInstruction_ThrowsWithTheCounts(int expenses, int subcategories, string message)
    {
        var (repository, _, clothes) = RepositoryWithClothesUnderGleison(expenses, [.. Enumerable.Range(1, subcategories).Select(n => $"Kind {n}")]);

        var act = async () => await CreateService(repository).DeleteCategoryAsync(clothes.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>()).WithMessage(message);
            repository.Categories.Should().Contain(clothes);
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteCategoryAsync_TopLevelWithExpensesAndSubCategories_NamesTheExpensesFirst()
    {
        var (repository, gleison, _) = RepositoryWithClothesUnderGleison(clothesExpenses: 0);
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "Haircut", 20m, gleison, TestAccounts.Bank("Barclays", roundUpEnabled: false), null));

        var act = async () => await CreateService(repository).DeleteCategoryAsync(gleison.Id, moveToParent: true);

        await act.Should().ThrowAsync<EntityInUseException>().WithMessage("Cannot delete a category that is still used by a transaction.");
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-10")]
    public async Task DeleteCategoryAsync_WhenTheSaveFails_RecordsFailedSpanAndRethrows()
    {
        var (repository, _, clothes) = RepositoryWithClothesUnderGleison(clothesExpenses: 1);
        repository.ThrowOnNextSave = true;

        var act = async () => await CreateService(repository).DeleteCategoryAsync(clothes.Id, moveToParent: true);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.CategoryService.DeleteCategory");
    }

    private static (StubCashFlowRepository Repository, Category Gleison, Category Clothes) RepositoryWithClothesUnderGleison(
        int clothesExpenses, params string[] subcategories)
    {
        var repository = new StubCashFlowRepository();
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);
        repository.Categories.AddRange([gleison, clothes, .. subcategories.Select(name => Category.Create(name, parent: clothes))]);
        var bank = TestAccounts.Bank("Barclays", roundUpEnabled: false);
        repository.Expenses.AddRange(Enumerable.Range(1, clothesExpenses)
            .Select(day => Expense.Create(new DateOnly(2026, 7, day), "Shirt", 50m, clothes, bank, null)));
        return (repository, gleison, clothes);
    }

    private static CategoryCreateDTO NewCategory(string name, Guid? parentId, bool isInvestment = false, bool isTithe = false) =>
        new() { Name = name, Active = true, IsInvestment = isInvestment, IsTithe = isTithe, ParentId = parentId };

    private static CategoryUpdateDTO Update(string name, Guid? parentId, bool isInvestment = false, bool isTithe = false) =>
        new() { Name = name, Active = true, IsInvestment = isInvestment, IsTithe = isTithe, ParentId = parentId };
}
