namespace Financial.Investment.Application.DTOs;

public sealed record FundPositionOnDateDTO(DateOnly Date, decimal Quantity, decimal AverageCost, decimal SituationValue);

public sealed record FundPositionDTO(FundPositionOnDateDTO YearEnd, FundPositionOnDateDTO PreviousYearEnd, IReadOnlyList<string> CombinedAssets);
