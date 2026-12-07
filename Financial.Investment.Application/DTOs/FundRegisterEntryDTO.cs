using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public sealed record FundRegisterEntryDTO(
    FundRegisterStatus Status,
    DateOnly? ReferenceMonth,
    DateOnly? CopyDate,
    string? FundName,
    bool IsFundNameFromRegister,
    string? AdministratorName,
    string? AdministratorCnpj)
{
    public static FundRegisterEntryDTO NoCopy { get; } = new(FundRegisterStatus.NoCopy, null, null, null, false, null, null);
}
