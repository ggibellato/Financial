using System.Collections.Concurrent;
using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Infrastructure.Services;

public sealed class CvmFundRegisterLookup : IFundRegisterLookup
{
    private const string Operation = "ReadCvmFundFile";

    private readonly CvmFileStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmFundRegisterLookup> _logger;
    private readonly ConcurrentDictionary<ReadKey, CvmFiiMonthlyEntry?> _entries = new();
    private readonly ConcurrentDictionary<ReadKey, string?> _names = new();
    private readonly ConcurrentDictionary<(string FileName, DateTime Version), bool> _unreadableFiles = new();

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

        if (report is null || !TryRead(_entries, report, cnpj, path => CvmFiiMonthlyReport.ReadFund(path, cnpj, taxYear), out var entry))
        {
            return FundRegisterEntryDTO.NoCopy;
        }

        var registerName = register is not null && TryRead(_names, register, cnpj, path => CvmFundRegister.ReadName(path, cnpj), out var name)
            ? name
            : null;
        var copyDate = LocalDate(report.CheckedAt);
        if (entry is null)
        {
            return new FundRegisterEntryDTO(FundRegisterStatus.NotListed, null, copyDate, registerName, registerName is not null, null, null);
        }

        var hasAdministrator = entry.AdministratorCnpjDigits is { } administratorCnpj && CnpjRules.IsValid(administratorCnpj);
        return new FundRegisterEntryDTO(
            FundRegisterStatus.Found,
            entry.ReferenceMonth,
            copyDate,
            registerName ?? entry.FundName,
            registerName is not null,
            hasAdministrator ? entry.AdministratorName : null,
            hasAdministrator ? entry.AdministratorCnpjDigits : null);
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

    private bool TryRead<T>(ConcurrentDictionary<ReadKey, T> memo, CvmCachedFile file, string cnpj, Func<string, T> read, out T value)
    {
        var key = new ReadKey(file.FileName, file.Version, cnpj);
        if (memo.TryGetValue(key, out value!))
        {
            return true;
        }

        try
        {
            value = read(file.LocalPath!);
        }
        catch (Exception ex) when (ex is CvmReportException or IOException)
        {
            if (_unreadableFiles.TryAdd((file.FileName, file.Version), true))
            {
                _logger.LogError("{Operation} could not read {CvmFile} after {ErrorType}", Operation, file.FileName, ex.GetType().Name);
            }

            value = default!;
            return false;
        }

        foreach (var older in memo.Keys.Where(cached => cached.FileName == key.FileName && cached.Cnpj == cnpj && cached != key))
        {
            memo.TryRemove(older, out _);
        }

        memo[key] = value;
        return true;
    }

    private DateOnly LocalDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeProvider.LocalTimeZone));

    private sealed record ReadKey(string FileName, DateTime Version, string Cnpj);
}
