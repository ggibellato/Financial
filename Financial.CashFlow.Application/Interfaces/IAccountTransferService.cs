using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IAccountTransferService
{
    Task<AccountTransferDTO> AddAsync(AccountTransferCreateDTO request);
    Task<AccountTransferDTO> AddCreditRefundAsync(AccountTransferCreateDTO request);
    Task<AccountTransferDTO> UpdateAsync(Guid id, AccountTransferUpdateDTO request);
    Task DeleteAsync(Guid id);
    Task DeleteCreditRefundAsync(Guid id);
    Task<CardPaymentResultDTO> AddCardPaymentAsync(CardPaymentRequestDTO request);
    Task<CardPaymentResultDTO> UpdateCardPaymentAsync(Guid id, CardPaymentRequestDTO request);
    Task DeleteCardPaymentAsync(Guid id);
    IReadOnlyList<TransferAccountOptionDTO> GetDestinations(Guid accountId);
    IReadOnlyList<TransferAccountOptionDTO> GetSources(Guid accountId);
    IReadOnlyList<CardCreditDTO> GetCardsInCredit();
}
