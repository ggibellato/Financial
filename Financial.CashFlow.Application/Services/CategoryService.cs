using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class CategoryService : ICategoryService
{
    private const string EntityType = "Category";

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<CategoryService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<CategoryDTO> GetCategories()
    {
        using var span = StartSpan("GetCategories");
        try
        {
            var categories = _repository.GetCategories();
            var expenseCounts = _repository.GetExpenses().CountBy(expense => expense.Category.Id).ToDictionary();
            var subcategoryCounts = categories.Select(category => category.Parent?.Id).OfType<Guid>().CountBy(id => id).ToDictionary();
            var result = CategoryTreeOrder.Of(categories)
                .Select(category => ToDto(category, new CategoryUsage(
                    expenseCounts.GetValueOrDefault(category.Id),
                    subcategoryCounts.GetValueOrDefault(category.Id),
                    PotsAccountNameOf(category.Id))))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetCategories");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<CategoryDTO> CreateCategoryAsync(CategoryCreateDTO request)
    {
        using var span = StartSpan("CreateCategory");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ArgumentException("Category name is required.", nameof(request));
            }

            Category? category = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                var parent = ResolveParent(request.ParentId);
                EnsureNameIsUniqueAmongSiblings(request.Name, null, parent);
                category = Category.Create(request.Name, request.IsInvestment, request.IsTithe, request.Active, parent);
                _repository.AddCategory(category);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, category!.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateCategory");
            return ToDto(category);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<CategoryDTO> UpdateCategoryAsync(Guid id, CategoryUpdateDTO request)
    {
        using var span = StartSpan("UpdateCategory");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ArgumentException("Category name is required.", nameof(request));
            }

            Category? category = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                category = _repository.GetCategories().FirstOrThrow(c => c.Id == id, "Category", id);
                var parent = ResolveParent(request.ParentId);
                EnsureNameIsUniqueAmongSiblings(request.Name, id, parent);

                category.MoveTo(parent);
                category.Update(request.Name, request.Active, request.IsInvestment, request.IsTithe);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateCategory");
            return ToDto(category!);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteCategoryAsync(Guid id, bool moveToParent = false)
    {
        using var span = StartSpan("DeleteCategory");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            await _repository.ApplyAndSaveAsync(() =>
            {
                var category = _repository.GetCategories().FirstOrThrow(c => c.Id == id, "Category", id);
                EnsureCanBeDeleted(category, moveToParent);
                if (category.Parent is { } parent)
                {
                    MoveContents(category, parent);
                }

                _repository.DeleteCategory(id);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteCategory");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Category? ResolveParent(Guid? parentId) =>
        parentId is null
            ? null
            : _repository.GetCategories().FirstOrDefault(c => c.Id == parentId)
                ?? throw new ArgumentException("The parent category was not found.");

    private void EnsureNameIsUniqueAmongSiblings(string name, Guid? excludingId, Category? parent) =>
        _repository.GetCategories()
            .Where(c => c.Parent?.Id == parent?.Id)
            .EnsureNameIsUnique(name, excludingId, c => c.Name, c => c.Id, "A category", parent?.Name);

    private void EnsureCanBeDeleted(Category category, bool moveToParent)
    {
        var usage = UsageOf(category.Id);
        if (usage.PotsAccountName is not null)
        {
            throw new EntityInUseException(
                $"{category.Path} is the category of the account {usage.PotsAccountName}. Choose another category for that account first.");
        }

        if (category.Parent is null)
        {
            EnsureTopLevelIsUnused(category, usage);
            return;
        }

        if (!usage.HasContents)
        {
            return;
        }

        if (!moveToParent)
        {
            throw new EntityInUseException(
                $"{category.Name} has {DescribeContents(usage)}. Move them to {category.Parent.Name} to delete it.");
        }

        EnsureSubcategoryNamesAreFreeUnder(category.Parent, category);
    }

    private static void EnsureTopLevelIsUnused(Category category, CategoryUsage usage)
    {
        if (usage.ExpenseCount > 0)
        {
            throw new EntityInUseException("Cannot delete a category that is still used by a transaction.");
        }

        if (usage.SubcategoryCount > 0)
        {
            throw new EntityInUseException($"Delete or move the sub-categories of {category.Name} first.");
        }
    }

    private void EnsureSubcategoryNamesAreFreeUnder(Category parent, Category deleted)
    {
        var remainingNames = SubcategoriesOf(parent.Id)
            .Where(sibling => sibling.Id != deleted.Id)
            .Select(sibling => sibling.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var clash = SubcategoriesOf(deleted.Id).FirstOrDefault(subcategory => remainingNames.Contains(subcategory.Name));
        if (clash is not null)
        {
            throw new DuplicateNameException(
                $"{parent.Name} already has a sub-category named \"{clash.Name}\". Rename one of them first.");
        }
    }

    private void MoveContents(Category category, Category parent)
    {
        foreach (var expense in _repository.GetExpenses().Where(expense => expense.Category.Id == category.Id))
        {
            expense.Relabel(expense.Description, parent);
        }

        foreach (var subcategory in SubcategoriesOf(category.Id))
        {
            subcategory.MoveTo(parent);
        }

        foreach (var bill in _repository.GetRecurringBills())
        {
            bill.ReplaceRememberedCategory(category.Id, parent.Id);
        }
    }

    private static string DescribeContents(CategoryUsage usage)
    {
        var parts = new List<string>();
        if (usage.ExpenseCount > 0)
        {
            parts.Add(usage.ExpenseCount == 1 ? "1 expense" : $"{usage.ExpenseCount} expenses");
        }

        if (usage.SubcategoryCount > 0)
        {
            parts.Add(usage.SubcategoryCount == 1 ? "1 sub-category" : $"{usage.SubcategoryCount} sub-categories");
        }

        return string.Join(" and ", parts);
    }

    private IEnumerable<Category> SubcategoriesOf(Guid categoryId) => _repository.GetCategories().Where(c => c.Parent?.Id == categoryId);

    private string? PotsAccountNameOf(Guid categoryId) =>
        _repository.GetAccounts().FirstOrDefault(account => account.Category?.Id == categoryId)?.Name;

    private CategoryUsage UsageOf(Guid categoryId) => new(
        _repository.GetExpenses().Count(expense => expense.Category.Id == categoryId),
        SubcategoriesOf(categoryId).Count(),
        PotsAccountNameOf(categoryId));

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(CategoryService), operationName, EntityType);
    }

    private CategoryDTO ToDto(Category category) => ToDto(category, UsageOf(category.Id));

    private static CategoryDTO ToDto(Category category, CategoryUsage usage) => new()
    {
        Id = category.Id,
        Name = category.Name,
        ParentId = category.Parent?.Id,
        Path = category.Path,
        Depth = category.Depth,
        Active = category.Active,
        IsEffectivelyActive = category.IsEffectivelyActive,
        IsInvestment = category.IsInvestment,
        IsTithe = category.IsTithe,
        HasSubcategories = usage.SubcategoryCount > 0,
        HasReferences = usage.ExpenseCount > 0 || usage.PotsAccountName is not null,
        ExpenseCount = usage.ExpenseCount,
        SubcategoryCount = usage.SubcategoryCount,
        PotsAccountName = usage.PotsAccountName
    };

    private sealed record CategoryUsage(int ExpenseCount, int SubcategoryCount, string? PotsAccountName)
    {
        public bool HasContents => ExpenseCount > 0 || SubcategoryCount > 0;
    }
}
