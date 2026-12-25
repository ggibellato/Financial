namespace Financial.CashFlow.Application.DTOs;

public sealed class CategoryDTO
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required Guid? ParentId { get; init; }

    public required string Path { get; init; }

    public required int Depth { get; init; }

    public required bool Active { get; init; }

    public required bool IsEffectivelyActive { get; init; }

    public required bool IsInvestment { get; init; }

    public required bool IsTithe { get; init; }

    public required bool HasSubcategories { get; init; }

    /// <summary>Whether an expense or a Pots account uses this category.</summary>
    public required bool HasReferences { get; init; }

    /// <summary>How many expenses are on this category itself, not on its sub-categories.</summary>
    public required int ExpenseCount { get; init; }

    /// <summary>How many sub-categories sit directly under this category.</summary>
    public required int SubcategoryCount { get; init; }

    /// <summary>The Pots account whose category this is, or null when there is none.</summary>
    public required string? PotsAccountName { get; init; }
}
