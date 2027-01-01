using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public sealed class PortfolioBreakdownItemDTO
{
    public string PortfolioName { get; init; } = string.Empty;
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ArcaBucket? ArcaBucket { get; init; }
    public decimal TotalInvested { get; init; }
    public decimal? MarketValue { get; init; }
    public IReadOnlyList<AssetBreakdownItemDTO> Assets { get; init; } = [];
}
