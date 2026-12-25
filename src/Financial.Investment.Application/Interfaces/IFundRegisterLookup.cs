using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IFundRegisterLookup
{
    Task<FundRegisterEntryDTO> FindAsync(string fundCnpj, int taxYear);
}
