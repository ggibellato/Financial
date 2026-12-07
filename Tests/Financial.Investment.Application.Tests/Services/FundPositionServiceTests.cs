using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static Financial.Investment.Domain.Entities.Transaction;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class FundPositionServiceTests
{
    private const string Fund = "11222333000181";
    private const string MaskedFund = "11.222.333/0001-81";
    private const string OtherFund = "11444777000161";

    private readonly Investments _investments = Investments.Create();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly FundPositionService _sut;

    public FundPositionServiceTests()
    {
        _sut = new FundPositionService(new StubInvestmentRepository { Investments = _investments }, _tracer, NullLogger<FundPositionService>.Instance);
    }

    [Fact]
    public void GetPosition_ActiveAndHistoricRecordsOfOneBroker_Combine()
    {
        AddFund(Active("xpi"), "HGLG11", Fund, Buy(2024, 10m, 100m));
        AddFund(Historic("XPI"), "HGLG11-2", Fund, Buy(2025, 30m, 120m));

        var position = _sut.GetPosition(MaskedFund, "XPI", 2025);

        position.Should().BeEquivalentTo(new FundPositionDTO(
            new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 40m, 115m, 4600m),
            new FundPositionOnDateDTO(new DateOnly(2024, 12, 31), 10m, 100m, 1000m),
            ["HGLG11", "HGLG11-2"]),
            options => options.ComparingByMembers<FundPositionDTO>());
    }

    [Fact]
    public void GetPosition_AssetWithNoTransactionUpToTheYearEnd_IsNotCombined()
    {
        var broker = Historic("XPI");
        AddFund(broker, "HGLG11", Fund, Buy(2024, 13m, 163.89m));
        AddFund(broker, "HGLG11-2", Fund, Buy(2026, 10m, 151.55m));

        var position = _sut.GetPosition(Fund, "XPI", 2025);

        position.CombinedAssets.Should().Equal("HGLG11");
        position.YearEnd.Quantity.Should().Be(13m);
    }

    [Fact]
    public void GetPosition_OtherBrokerOrOtherCnpj_IsLeftOut()
    {
        var xpi = Active("XPI");
        AddFund(xpi, "AAAA11", Fund, Buy(2024, 10m, 100m));
        AddFund(xpi, "BBBB11", OtherFund, Buy(2024, 5m, 50m));
        AddFund(Active("Clear"), "AAAA11", Fund, Buy(2024, 7m, 70m));

        var position = _sut.GetPosition(Fund, "XPI", 2025);

        position.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 10m, 100m, 1000m));
        position.CombinedAssets.Should().Equal("AAAA11");
    }

    [Fact]
    public void GetPosition_FifoBroker_StillUsesTheAverageCost()
    {
        var broker = Active("XPI");
        broker.SetCostBasisMethod(CostBasisMethod.FIFO);
        AddFund(broker, "AAAA11", Fund, Buy(2024, 10m, 100m), Buy(2025, 10m, 200m), Sell(2025, 10m));

        var position = _sut.GetPosition(Fund, "XPI", 2025);

        position.YearEnd.AverageCost.Should().Be(150m);
    }

    [Fact]
    public void GetPosition_NoMatchingAsset_ReturnsZeros()
    {
        AddFund(Active("XPI"), "AAAA11", Fund, Buy(2024, 10m, 100m));

        var position = _sut.GetPosition(OtherFund, "XPI", 2025);

        position.Should().BeEquivalentTo(new FundPositionDTO(
            new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 0m, 0m, 0m),
            new FundPositionOnDateDTO(new DateOnly(2024, 12, 31), 0m, 0m, 0m),
            []),
            options => options.ComparingByMembers<FundPositionDTO>());
    }

    [Theory]
    [InlineData("11222333000182", "XPI")]
    [InlineData(" ", "XPI")]
    [InlineData(Fund, " ")]
    public void GetPosition_InvalidInput_ThrowsAndFailsTheSpan(string fundCnpj, string brokerName)
    {
        var act = () => _sut.GetPosition(fundCnpj, brokerName, 2025);

        act.Should().Throw<ArgumentException>();
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.FundPositionService.GetPosition");
    }

    private Broker Active(string name)
    {
        var broker = Broker.Create(name, "BRL");
        _investments.AddActiveBroker(broker);
        return broker;
    }

    private Broker Historic(string name)
    {
        var broker = Broker.Create(name, "BRL");
        _investments.AddHistoricBroker(broker);
        return broker;
    }

    private static void AddFund(Broker broker, string ticker, string cnpj, params Transaction[] transactions)
    {
        var asset = Asset.Create(ticker, "ISIN", "BVMF", ticker, CountryCode.BR, "FII");
        asset.SetCnpj(cnpj);
        asset.AddTransactions(transactions);
        (broker.FindPortfolio("FII") ?? broker.AddPortfolio("FII")).AddAsset(asset);
    }

    private static Transaction Buy(int year, decimal quantity, decimal unitPrice) =>
        Create(new DateTime(year, 3, 1), TransactionType.Buy, quantity, unitPrice, 1m);

    private static Transaction Sell(int year, decimal quantity) =>
        Create(new DateTime(year, 9, 1), TransactionType.Sell, quantity, 300m, 0m);
}
