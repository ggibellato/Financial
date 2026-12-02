using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public class AssetAdminDTO
{
    public required string Name { get; set; }

    public required string BrokerName { get; set; }

    public required string PortfolioName { get; set; }

    public required string BrokerStatus { get; set; }

    public string ISIN { get; set; } = string.Empty;

    public string Exchange { get; set; } = string.Empty;

    public string Ticker { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CountryCode Country { get; set; } = CountryCode.Unknown;

    public string LocalTypeCode { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public GlobalAssetClass Class { get; set; } = GlobalAssetClass.Unknown;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ValuationMethod ValuationMethod { get; set; } = ValuationMethod.Unspecified;

    public bool IsTrackedByBalance { get; set; }

    public bool HasRecords { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public IncomePolicy IncomePolicy { get; set; } = IncomePolicy.Unknown;

    public string? Segment { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PickSource? PickSource { get; set; }

    public string? Cnpj { get; set; }

    public string? AdministratorCnpj { get; set; }

    public decimal Quantity { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PositionType PositionType { get; set; }
}
