using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public class PriceCheckAssetDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public required string Ticker { get; set; }
    public required string Currency { get; set; }
    public required bool CanReadAutomatically { get; set; }
    public required bool IsTrackedByBalance { get; set; }
}

public class PriceCheckQuoteDTO
{
    public decimal? Price { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceSource? Source { get; set; }
    public string? SourceReference { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateOnly? PublishedOn { get; set; }
    public DateOnly? HistoryDate { get; set; }
    public bool ReplacesManualPrice { get; set; }
    public string? FailureReason { get; set; }
}

public class SaveCheckedPricesDTO
{
    public required List<CheckedPriceDTO> Prices { get; set; }
}

public class CheckedPriceDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public required decimal Price { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceSource? Source { get; set; }
    public string? SourceReference { get; set; }
    public DateOnly? HistoryDate { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

public class SaveCheckedPricesResultDTO
{
    public int SavedCount { get; set; }
    public List<CheckedPriceFailureDTO> Failures { get; set; } = [];
}

public class CheckedPriceFailureDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public required string Reason { get; set; }
}
