using System.Text.Json.Serialization;
using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public class AssetPriceSeriesDTO
{
    public List<AssetPricePointDTO> Prices { get; set; } = [];
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceLookupIssue? Issue { get; set; }
}

public class AssetPricePointDTO
{
    public DateOnly Date { get; set; }
    public decimal Price { get; set; }
}
