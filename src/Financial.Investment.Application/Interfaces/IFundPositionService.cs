using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IFundPositionService
{
    FundPositionDTO GetPosition(string fundCnpj, string brokerName, int taxYear);
}
