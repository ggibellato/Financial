using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public sealed record FundRegisterEntryDTO(
    FundRegisterStatus Status,
    DateOnly? ReferenceMonth,
    DateOnly? CopyDate,
    bool IsCopyOutdated,
    string? FundName,
    bool IsFundNameFromRegister,
    string? AdministratorName,
    string? AdministratorCnpj)
{
    public static FundRegisterEntryDTO NoCopy { get; } = new(FundRegisterStatus.NoCopy, null, null, false, null, false, null, null);
}
