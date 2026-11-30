using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IFundQuotaRecalculationService
{
    Task<AssetDetailsDTO> RecalculateAsync(FundQuotaRecalculationDTO request);
}
