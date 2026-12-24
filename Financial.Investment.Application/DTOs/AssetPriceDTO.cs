using System.Text.Json.Serialization;
using Financial.Investment.Application.Enums;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;

namespace Financial.Investment.Application.DTOs;

public class AssetPriceDTO
{
    public required string Exchange { get; set; }
    public required string Ticker { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    /// <summary>When the quote was taken, for a live fetch. Null for a stored price, which has
    /// no time of day - see <see cref="AsOfDate"/>.</summary>
    public DateTimeOffset? AsOf { get; set; }

    /// <summary>The date the price is for: the Price History entry it was read from, or the date a
    /// source puts on a value it fetched (a fund's competence date). Kept as a date rather than folded into
    /// <see cref="AsOf"/> at midnight, because a timestamp would be re-interpreted against the
    /// reader's time zone and could show the previous day.</summary>
    public DateOnly? AsOfDate { get; set; }

    [JsonIgnore]
    public DateOnly? PublishedOn { get; set; }

    [JsonIgnore]
    public DateTimeOffset? ReadAt { get; set; }

    public bool IsManual { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceSource Source { get; set; }

    public string? SourceReference { get; set; }

    /// <summary>
    /// Freshness/availability of this price, never the trading venue's session state. `Unavailable`
    /// means <see cref="Price"/> carries no meaningful value (nothing was ever fetched or recorded).
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MarketStatus MarketStatus { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceLookupIssue? FetchIssue { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceSource? FetchIssueSource { get; set; }
}
