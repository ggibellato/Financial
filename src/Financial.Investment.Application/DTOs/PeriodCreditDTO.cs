using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Application.DTOs;

public class PeriodCreditDTO
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal NetAmount { get; set; }
    public Currency Currency { get; set; }
    public required string BrokerName { get; set; }
}
