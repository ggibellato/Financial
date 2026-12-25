using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Infrastructure.Services;

public sealed class CvmFundRegisterLookup : IFundRegisterLookup
{
    private const string Operation = "ReadCvmFundFile";
    private const int CurrentCopyMaxAgeDays = 1;

    private readonly CvmFileStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmFundRegisterLookup> _logger;
    private readonly CvmParsedFiles<CvmFiiMonthlyEntry?> _entries = new();
    private readonly CvmParsedFiles<string?> _names = new();

    public CvmFundRegisterLookup(CvmFileStore store, TimeProvider timeProvider, ILogger<CvmFundRegisterLookup> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<FundRegisterEntryDTO> FindAsync(string fundCnpj, int taxYear)
    {
        var cnpj = CnpjRules.Normalize(fundCnpj) ?? throw new ArgumentException(CnpjRules.InvalidMessage, nameof(fundCnpj));
        var pendingReport = CopyOf(CvmFiiMonthlyReport.FileFor(taxYear));
        var pendingRegister = CopyOf(CvmFundRegister.RemoteFile);
        var report = await pendingReport.ConfigureAwait(false);
        var register = await pendingRegister.ConfigureAwait(false);

        if (report is null || Read(_entries, report, cnpj, path => CvmFiiMonthlyReport.ReadFund(path, cnpj, taxYear)) is not (true, var entry))
        {
            return FundRegisterEntryDTO.NoCopy;
        }

        var registerName = register is null ? null : Read(_names, register, cnpj, path => CvmFundRegister.ReadName(path, cnpj)).Value;
        var copyDate = LocalDate(report.CheckedAt);
        var isCopyOutdated = copyDate < _timeProvider.GetLocalToday().AddDays(-CurrentCopyMaxAgeDays);
        if (entry is null)
        {
            return new FundRegisterEntryDTO(FundRegisterStatus.NotListed, null, copyDate, isCopyOutdated, registerName, registerName is not null, null, null);
        }

        var administrator = entry.AdministratorCnpjDigits is { } administratorCnpj && CnpjRules.IsValid(administratorCnpj) ? entry : null;
        return new FundRegisterEntryDTO(
            FundRegisterStatus.Found,
            entry.ReferenceMonth,
            copyDate,
            isCopyOutdated,
            registerName ?? entry.FundName,
            registerName is not null,
            administrator?.AdministratorName,
            administrator?.AdministratorCnpjDigits);
    }

    private async Task<CvmCachedFile?> CopyOf(CvmRemoteFile file)
    {
        try
        {
            var cached = await _store.GetAsync(file).ConfigureAwait(false);
            return cached.IsPublished ? cached : null;
        }
        catch (CvmReportException ex)
        {
            _logger.LogWarning("{Operation} has no copy of {CvmFile} after {ErrorType}", Operation, file.FileName, ex.GetType().Name);
            return null;
        }
    }

    private (bool IsRead, T? Value) Read<T>(CvmParsedFiles<T?> files, CvmCachedFile file, string cnpj, Func<string, T?> read)
    {
        try
        {
            return (true, files.Read(file, cnpj, read));
        }
        catch (Exception ex) when (ex is CvmReportException or IOException)
        {
            if (files.TryMarkUnreadable(file))
            {
                _logger.LogError("{Operation} could not read {CvmFile} after {ErrorType}", Operation, file.FileName, ex.GetType().Name);
            }

            return (false, default);
        }
    }

    private DateOnly LocalDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, _timeProvider.LocalTimeZone));
}
