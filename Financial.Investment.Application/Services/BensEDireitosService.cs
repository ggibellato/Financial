using System.Globalization;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;
using static Financial.Investment.Application.Validation.RequiredValueValidator;

namespace Financial.Investment.Application.Services;

public sealed class BensEDireitosService : IBensEDireitosService
{
    public const string NoFundCnpjMessage = "Set the fund CNPJ in the asset form to generate this text.";
    public const string NotAnFiiMessage = "Bens e Direitos text is only available for Brazilian real-estate funds (FIIs).";
    public const string NotBrazilianTaxYearMessage = "Bens e Direitos text needs a BR tax year such as 2025.";
    public const string NoCvmCopyWarning = "CVM report unavailable: fund name and administrator are missing.";
    public const string ShortFundNameWarning = "Using CVM's short fund name from the monthly report.";
    public const string BrokerFieldsMissingWarning = "The broker has no legal name or CNPJ. Add them on the Brokers page.";

    private const string EntityType = "BensEDireitos";
    private const string GetOperation = "Get";
    private const int EarliestTaxYear = 1900;
    private const int CurrentCopyMaxAgeDays = 1;

    private readonly IInvestmentRepository _repository;
    private readonly IFundPositionService _positions;
    private readonly IFundRegisterLookup _fundRegister;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<BensEDireitosService> _logger;

    public BensEDireitosService(
        IInvestmentRepository repository,
        IFundPositionService positions,
        IFundRegisterLookup fundRegister,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<BensEDireitosService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _positions = positions ?? throw new ArgumentNullException(nameof(positions));
        _fundRegister = fundRegister ?? throw new ArgumentNullException(nameof(fundRegister));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<BensEDireitosDTO> GetAsync(string brokerName, string portfolioName, string assetName, InvestmentScope scope, string jurisdiction, string taxYear)
    {
        using var span = StartSpan(GetOperation);
        try
        {
            Required(brokerName, nameof(brokerName));
            Required(portfolioName, nameof(portfolioName));
            Required(assetName, nameof(assetName));
            var year = BrazilianTaxYear(jurisdiction, taxYear);
            var asset = _repository.GetAsset(brokerName, portfolioName, assetName, scope)
                ?? throw new KeyNotFoundException($"Asset \"{assetName}\" was not found.");
            if (!asset.IsFii)
            {
                throw new ArgumentException(NotAnFiiMessage, nameof(assetName));
            }

            var ticker = DiscriminacaoText.BaseTicker(asset.Ticker);
            var result = asset.Cnpj is { } fundCnpj
                ? await BuildAsync(ticker, fundCnpj, BrokerRecord(brokerName, scope), year).ConfigureAwait(false)
                : WithoutFundCnpj(ticker);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", GetOperation);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private async Task<BensEDireitosDTO> BuildAsync(string ticker, string fundCnpj, Broker broker, int year)
    {
        var position = _positions.GetPosition(fundCnpj, broker.Name, year);
        var entry = await _fundRegister.FindAsync(fundCnpj, year).ConfigureAwait(false);
        var hasLegalIdentity = broker.LegalName is not null && broker.Cnpj is not null;
        var parts = new DiscriminacaoParts(
            ticker,
            entry.FundName,
            fundCnpj,
            entry.AdministratorName,
            entry.AdministratorCnpj,
            hasLegalIdentity ? broker.LegalName : null,
            hasLegalIdentity ? broker.Cnpj : null,
            position.YearEnd.AverageCost,
            position.YearEnd.Quantity);
        var (text, variation) = DiscriminacaoText.Build(parts);

        return new BensEDireitosDTO(
            ticker,
            fundCnpj,
            variation,
            text,
            null,
            position.YearEnd,
            position.PreviousYearEnd,
            position.CombinedAssets,
            Warnings(entry, hasLegalIdentity, ticker, year).ToList());
    }

    private IEnumerable<string> Warnings(FundRegisterEntryDTO entry, bool hasLegalIdentity, string ticker, int year)
    {
        if (entry.Status == FundRegisterStatus.NoCopy)
        {
            yield return NoCvmCopyWarning;
        }

        if (entry.Status == FundRegisterStatus.NotListed)
        {
            yield return $"{(entry.FundName is null ? ticker : DiscriminacaoText.Plain(entry.FundName))} has no CVM monthly report for {year}.";
        }

        if (entry.ReferenceMonth is { } month && month != new DateOnly(year, 12, 1))
        {
            yield return $"Using CVM's {month.ToString("MM/yyyy", CultureInfo.InvariantCulture)} report: December {year} is not available for this fund.";
        }

        if (entry.FundName is not null && !entry.IsFundNameFromRegister)
        {
            yield return ShortFundNameWarning;
        }

        if (entry.CopyDate is { } copyDate && copyDate < Today().AddDays(-CurrentCopyMaxAgeDays))
        {
            yield return $"Using a CVM copy from {copyDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.";
        }

        if (!hasLegalIdentity)
        {
            yield return BrokerFieldsMissingWarning;
        }
    }

    private static BensEDireitosDTO WithoutFundCnpj(string ticker) =>
        new(ticker, null, null, null, NoFundCnpjMessage, null, null, [], []);

    private Broker BrokerRecord(string brokerName, InvestmentScope scope) =>
        AssetMutationHelper.FindBroker(_repository, scope, brokerName)
            ?? throw new KeyNotFoundException($"Broker \"{brokerName}\" was not found.");

    private static int BrazilianTaxYear(string jurisdiction, string taxYear)
    {
        var isBrazilian = EnumParser.TryParseEnum<Jurisdiction>(jurisdiction, out var parsed) && parsed == Jurisdiction.BR;
        if (!isBrazilian
            || taxYear is not { Length: 4 }
            || !int.TryParse(taxYear, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || year < EarliestTaxYear)
        {
            throw new ArgumentException(NotBrazilianTaxYearMessage, nameof(taxYear));
        }

        return year;
    }

    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(BensEDireitosService), operationName, EntityType);
    }
}
