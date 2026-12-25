using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.Interfaces;

public interface IBensEDireitosService
{
    Task<BensEDireitosDTO> GetAsync(string brokerName, string portfolioName, string assetName, InvestmentScope scope, string jurisdiction, string taxYear);
}
