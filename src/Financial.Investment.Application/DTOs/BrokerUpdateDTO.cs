namespace Financial.Investment.Application.DTOs;

public class BrokerUpdateDTO
{
    public required string Name { get; set; }

    public required string Currency { get; set; }

    public string? LegalName { get; set; }

    public string? Cnpj { get; set; }

    public bool IncludeInTithe { get; set; }
}
