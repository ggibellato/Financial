using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public sealed record AssetClassAllocationEntryDTO(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] GlobalAssetClass Class,
    decimal MarketValue, decimal Percentage, decimal InvestedValue, decimal InvestedPercentage);

public sealed record CurrencyAllocationEntryDTO(
    string Currency, decimal MarketValue, decimal Percentage, decimal InvestedValue, decimal InvestedPercentage);

public sealed record CountryAllocationEntryDTO(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] CountryCode Country,
    decimal MarketValue, decimal Percentage, decimal InvestedValue, decimal InvestedPercentage);

public sealed record BrokerAllocationEntryDTO(
    string BrokerName, decimal MarketValue, decimal Percentage, decimal InvestedValue, decimal InvestedPercentage);

public sealed class AllocationBreakdownDTO
{
    public IReadOnlyList<AssetClassAllocationEntryDTO> ByClass { get; init; } = [];
    public IReadOnlyList<CurrencyAllocationEntryDTO> ByCurrency { get; init; } = [];
    public IReadOnlyList<CountryAllocationEntryDTO> ByCountry { get; init; } = [];
    public IReadOnlyList<BrokerAllocationEntryDTO> ByBroker { get; init; } = [];
    public string? DisplayCurrency { get; init; }
    public bool IsPartial { get; init; }
    public bool IsUnavailable { get; init; }
}
