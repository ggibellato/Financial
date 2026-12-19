using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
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
            var referencedCategoryIds = _repository.GetExpenses().Select(e => e.Category.Id)
                .Concat(_repository.GetAccounts().Select(account => account.Category?.Id).OfType<Guid>())
                .ToHashSet();
            var categories = _repository.GetCategories().ToList();
            var parentIds = categories.Select(category => category.Parent?.Id).OfType<Guid>().ToHashSet();
            var result = OrderAsTree(categories)
                .Select(category => ToDto(category, referencedCategoryIds.Contains(category.Id), parentIds.Contains(category.Id)))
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

                if (category.Parent?.Id != parent?.Id)
                {
                    category.MoveTo(parent);
                }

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

    public async Task DeleteCategoryAsync(Guid id)
    {
        using var span = StartSpan("DeleteCategory");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            await _repository.ApplyAndSaveAsync(() =>
            {
                var category = _repository.GetCategories().FirstOrThrow(c => c.Id == id, "Category", id);
                EnsureHasNoSubcategories(category);
                EnsureNotReferenced(id);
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

    private void EnsureHasNoSubcategories(Category category)
    {
        if (HasSubcategories(category.Id))
        {
            throw new EntityInUseException($"Delete or move the sub-categories of {category.Name} first.");
        }
    }

    private bool HasSubcategories(Guid categoryId) => _repository.GetCategories().Any(c => c.Parent?.Id == categoryId);

    private static IEnumerable<Category> OrderAsTree(IReadOnlyCollection<Category> categories)
    {
        var childrenByParentId = categories.ToLookup(category => category.Parent?.Id);
        return ChildrenInOrder(null);

        IEnumerable<Category> ChildrenInOrder(Guid? parentId) =>
            childrenByParentId[parentId]
                .OrderBy(category => category.Name, StringComparer.CurrentCultureIgnoreCase)
                .SelectMany(category => ChildrenInOrder(category.Id).Prepend(category));
    }

    private void EnsureNotReferenced(Guid categoryId)
    {
        if (IsReferenced(categoryId))
        {
            throw new EntityInUseException("Cannot delete a category that is still used by a transaction.");
        }
    }

    private bool IsReferenced(Guid categoryId) =>
        _repository.GetExpenses().Any(e => e.Category.Id == categoryId)
        || _repository.GetAccounts().Any(account => account.Category?.Id == categoryId);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(CategoryService), operationName, EntityType);
    }

    private CategoryDTO ToDto(Category category) => ToDto(category, IsReferenced(category.Id), HasSubcategories(category.Id));

    private static CategoryDTO ToDto(Category category, bool hasReferences, bool hasSubcategories) => new()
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
        HasSubcategories = hasSubcategories,
        HasReferences = hasReferences
    };
}
