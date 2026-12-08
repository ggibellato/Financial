using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class BensEDireitosServiceTests
{
    private const string Xpi = "XPI";
    private const string Portfolio = "FII";
    private const string FundCnpj = "09552812000114";
    private const string SpanName = "Investment.BensEDireitosService.Get";
    private static readonly DateOnly Today = new(2026, 3, 14);

    private static readonly FundPositionDTO Position = new(
        new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 365m, 10.26m, 3744.90m),
        new FundPositionOnDateDTO(new DateOnly(2024, 12, 31), 365m, 10.26m, 3744.90m),
        ["BTCI11"]);

    private static readonly FundRegisterEntryDTO FoundEntry = new(
        FundRegisterStatus.Found, new DateOnly(2025, 12, 1), Today, "BTG Pactual Crédito Imobiliário", true, "BTG Pactual Serviços", "59281253000123");

    private readonly Investments _investments = Investments.Create();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly StubFundPositionService _positions = new();
    private readonly StubFundRegisterLookup _fundRegister = new();
    private readonly BensEDireitosService _sut;
    private readonly Broker _broker;

    public BensEDireitosServiceTests()
    {
        _broker = Broker.Create(Xpi, "BRL");
        _broker.SetLegalIdentity("XP Investimentos CCTVM S/A", "02332886000104");
        _investments.AddHistoricBroker(_broker);
        _sut = new BensEDireitosService(
            new StubInvestmentRepository { Investments = _investments },
            _positions,
            _fundRegister,
            TestClock.At(new DateTimeOffset(2026, 3, 14, 12, 0, 0, TimeSpan.Zero)),
            _tracer,
            NullLogger<BensEDireitosService>.Instance);
    }

    [Fact]
    public async Task GetAsync_Found_PassesF03AndF04Through()
    {
        AddFii("BTCI11", FundCnpj);

        var result = await GetAsync("BTCI11");

        result.Should().BeEquivalentTo(new BensEDireitosDTO(
            "BTCI11",
            FundCnpj,
            DiscriminacaoVariation.A,
            "BTCI11, BTG PACTUAL CREDITO IMOBILIARIO, BTG PACTUAL SERVICOS 59.281.253/0001-23, "
                + "XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365",
            null,
            Position.YearEnd,
            Position.PreviousYearEnd,
            ["BTCI11"],
            []),
            options => options.ComparingByMembers<BensEDireitosDTO>());
        _positions.Calls.Should().Equal((FundCnpj, Xpi, 2025));
        _fundRegister.Calls.Should().Equal((FundCnpj, 2025));
    }

    [Fact]
    public async Task GetAsync_NoCopy_WarnsAndBuildsVariationCWithoutAName()
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = FundRegisterEntryDTO.NoCopy;

        var result = await GetAsync("BTCI11");

        result.Variation.Should().Be(DiscriminacaoVariation.C);
        result.Text.Should().StartWith("BTCI11, 09.552.812/0001-14, XP INVESTIMENTOS");
        result.Warnings.Should().Equal(BensEDireitosService.NoCvmCopyWarning);
    }

    [Theory]
    [InlineData("Fundo Imobiliário Ação", "FUNDO IMOBILIARIO ACAO has no CVM monthly report for 2025.")]
    [InlineData(null, "BTCI11 has no CVM monthly report for 2025.")]
    public async Task GetAsync_NotListed_WarnsWithTheNameOrTheTicker(string? registerName, string expected)
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = new FundRegisterEntryDTO(FundRegisterStatus.NotListed, null, Today, registerName, registerName is not null, null, null);

        var result = await GetAsync("BTCI11");

        result.Variation.Should().Be(DiscriminacaoVariation.C);
        result.Warnings.Should().Equal(expected);
    }

    [Fact]
    public async Task GetAsync_EarlierReferenceMonth_Warns()
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = FoundEntry with { ReferenceMonth = new DateOnly(2025, 10, 1) };

        var result = await GetAsync("BTCI11");

        result.Warnings.Should().Equal("Using CVM's 10/2025 report: December 2025 is not available for this fund.");
    }

    [Fact]
    public async Task GetAsync_FoundWithoutAName_DoesNotWarnAboutTheShortName()
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = FoundEntry with { FundName = null, IsFundNameFromRegister = false };

        var result = await GetAsync("BTCI11");

        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task GetAsync_ShortName_Warns()
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = FoundEntry with { FundName = "BTG Crédito Imob FII", IsFundNameFromRegister = false };

        var result = await GetAsync("BTCI11");

        result.Text.Should().StartWith("BTCI11, BTG CREDITO IMOB FII, ");
        result.Warnings.Should().Equal(BensEDireitosService.ShortFundNameWarning);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(2, "Using a CVM copy from 12/03/2026.")]
    public async Task GetAsync_CopyDate_WarnsOnlyBeforeYesterday(int daysOld, string? expected)
    {
        AddFii("BTCI11", FundCnpj);
        _fundRegister.Entry = FoundEntry with { CopyDate = Today.AddDays(-daysOld) };

        var result = await GetAsync("BTCI11");

        result.Warnings.Should().Equal(expected is null ? [] : [expected]);
    }

    [Fact]
    public async Task GetAsync_BrokerWithoutLegalName_WarnsAndLeavesTheBrokerOut()
    {
        _broker.SetLegalIdentity(null, "02332886000104");
        AddFii("BTCI11", FundCnpj);

        var result = await GetAsync("BTCI11");

        result.Text.Should().NotContain("02.332.886/0001-04");
        result.Warnings.Should().Equal(BensEDireitosService.BrokerFieldsMissingWarning);
    }

    [Fact]
    public async Task GetAsync_NoFundCnpj_ReturnsTheMessageOnly()
    {
        AddFii("HGLG11-2", cnpj: null);

        var result = await GetAsync("HGLG11-2");

        result.Should().BeEquivalentTo(
            new BensEDireitosDTO("HGLG11", null, null, null, BensEDireitosService.NoFundCnpjMessage, null, null, [], []),
            options => options.ComparingByMembers<BensEDireitosDTO>());
        _positions.Calls.Should().BeEmpty();
        _fundRegister.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("BTCI11", "UK", "2025")]
    [InlineData("BTCI11", "BR", "2025/26")]
    [InlineData("BTCI11", "BR", "25")]
    [InlineData("BTCI11", "BR", "0001")]
    [InlineData(" ", "BR", "2025")]
    [InlineData("PETR4", "BR", "2025")]
    public async Task GetAsync_InvalidRequest_ThrowsAndFailsTheSpan(string assetName, string jurisdiction, string taxYear)
    {
        AddFii("BTCI11", FundCnpj);
        _broker.AddPortfolio("Shares").AddAsset(Asset.Create("PETR4", "ISIN", "BVMF", "PETR4", CountryCode.BR, "Acoes"));

        var act = () => _sut.GetAsync(Xpi, assetName == "PETR4" ? "Shares" : Portfolio, assetName, InvestmentScope.Historic, jurisdiction, taxYear);

        await act.Should().ThrowAsync<ArgumentException>();
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
    }

    [Fact]
    public async Task GetAsync_UnknownAsset_ThrowsKeyNotFound()
    {
        var act = () => GetAsync("XXXX11");

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(SpanName);
    }

    private Task<BensEDireitosDTO> GetAsync(string assetName) =>
        _sut.GetAsync(Xpi, Portfolio, assetName, InvestmentScope.Historic, "BR", "2025");

    private void AddFii(string ticker, string? cnpj)
    {
        var asset = Asset.Create(ticker, "ISIN", "BVMF", ticker, CountryCode.BR, "FII");
        asset.SetCnpj(cnpj);
        var portfolio = _broker.Portfolios.FirstOrDefault(p => p.Name == Portfolio) ?? _broker.AddPortfolio(Portfolio);
        portfolio.AddAsset(asset);
    }

    private sealed class StubFundPositionService : IFundPositionService
    {
        public List<(string FundCnpj, string BrokerName, int TaxYear)> Calls { get; } = [];

        public FundPositionDTO GetPosition(string fundCnpj, string brokerName, int taxYear)
        {
            Calls.Add((fundCnpj, brokerName, taxYear));
            return Position;
        }
    }

    private sealed class StubFundRegisterLookup : IFundRegisterLookup
    {
        public FundRegisterEntryDTO Entry { get; set; } = FoundEntry;

        public List<(string FundCnpj, int TaxYear)> Calls { get; } = [];

        public Task<FundRegisterEntryDTO> FindAsync(string fundCnpj, int taxYear)
        {
            Calls.Add((fundCnpj, taxYear));
            return Task.FromResult(Entry);
        }
    }
}
