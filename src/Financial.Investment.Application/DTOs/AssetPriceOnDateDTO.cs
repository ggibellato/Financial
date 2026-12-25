using System.Text.Json.Serialization;
using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public class AssetPriceOnDateDTO
{
    public DateOnly? Date { get; set; }
    public decimal? Price { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PriceLookupIssue? Issue { get; set; }
}
