using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public class BrokerCreateDTO
{
    public required string Name { get; set; }

    public required string Currency { get; set; }

    public string? LegalName { get; set; }

    public string? Cnpj { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CostBasisMethod? CostBasisMethod { get; set; }

    public bool IncludeInTithe { get; set; }
}
