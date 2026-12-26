using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Repositories;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public class AssetPriceHistoryServiceTests : IDisposable
{
    private const string BrokerName = "XPI";
    private const string PortfolioName = "Default";
    private const string AssetName = "BCIA11";
    private const string NewAssetName = "NEWASSET";
    private const string UnknownAssetName = "NoSuchAsset";

    private static readonly DateOnly PriceDate = new(2026, 8, 15);

    private readonly PersistedInvestmentFile _file = new();
    private readonly InvestmentJsonRepository _repository;
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly AssetPriceHistoryService _service;

    public AssetPriceHistoryServiceTests()
    {
        _repository = _file.OpenRepository();
        var navigationService = new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance);
        _service = new AssetPriceHistoryService(_repository, navigationService, TestClock.At(), _tracer, NullLogger<AssetPriceHistoryService>.Instance);
    }

    public void Dispose() => _file.Dispose();

    [Fact]
    public async Task SetPriceAsync_NewDate_PersistsAManualEntryInTheGivenCurrency()
    {
        var result = await _service.SetPriceAsync(NewPrice(1234.56m, currency: "GBP"));

        var persisted = PersistedPrices().Should().ContainSingle(p => p.Date == PriceDate).Subject;
        persisted.Price.Should().Be(1234.56m);
        persisted.IsManual.Should().BeTrue();
        persisted.Currency.Should().Be("GBP");
        var returned = result!.PriceSnapshots.Should().ContainSingle(p => p.Date == PriceDate).Subject;
        returned.Price.Should().Be(1234.56m);
        returned.Currency.Should().Be("GBP");
        _tracer.ShouldHaveSucceededSpan("Investment.AssetPriceHistoryService.SetPrice");
    }

    [Fact]
    public async Task SetPriceAsync_ExistingDate_PersistsTheReplacement()
    {
        await _service.SetPriceAsync(NewPrice(100m));

        await _service.SetPriceAsync(NewPrice(150m));

        PersistedPrices().Should().ContainSingle(p => p.Date == PriceDate).Which.Price.Should().Be(150m);
    }

    [Fact]
    public async Task SetPriceAsync_UnknownAsset_ReturnsNull()
    {
        var result = await _service.SetPriceAsync(NewPrice(100m, UnknownAssetName));

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.AssetPriceHistoryService.SetPrice");
    }

    [Theory]
    [InlineData(0, 0, "Price must be greater than zero.")]
    [InlineData(100, 1, "Price date cannot be in the future.")]
    public async Task SetPriceAsync_InvalidPriceOrDate_ThrowsAndRecordsAFailedSpan(int price, int daysAfterToday, string message)
    {
        var request = NewPrice(price);
        request.Date = TestClock.Today.AddDays(daysAfterToday);

        Func<Task> act = () => _service.SetPriceAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetPriceHistoryService.SetPrice");
    }

    [Fact]
    public async Task DeletePriceAsync_ManualEntry_RemovesItFromDisk()
    {
        await _service.SetPriceAsync(NewPrice(100m));

        var result = await _service.DeletePriceAsync(PriceToDelete());

        PersistedPrices().Should().NotContain(p => p.Date == PriceDate);
        result!.PriceSnapshots.Should().NotContain(p => p.Date == PriceDate);
        _tracer.ShouldHaveSucceededSpan("Investment.AssetPriceHistoryService.DeletePrice");
    }

    [Fact]
    public async Task DeletePriceAsync_NoEntryForDate_IsNoOpAndReturnsDetails()
    {
        var result = await _service.DeletePriceAsync(PriceToDelete());

        result.Should().NotBeNull();
    }

    [Fact]
    public async Task DeletePriceAsync_AutomaticEntry_ThrowsAndKeepsItOnDisk()
    {
        _repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(PriceDate, 100m, isManual: false);
        await _repository.ApplyAndSaveAsync(() => true);

        Func<Task> act = () => _service.DeletePriceAsync(PriceToDelete());

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Automatic price entries can't be edited directly*");
        PersistedPrices().Should().ContainSingle(p => p.Date == PriceDate);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetPriceHistoryService.DeletePrice");
    }

    [Fact]
    public async Task DeletePriceAsync_UnknownAsset_ReturnsNull()
    {
        var result = await _service.DeletePriceAsync(PriceToDelete(UnknownAssetName));

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.AssetPriceHistoryService.DeletePrice");
    }

    [Fact]
    public async Task SetPriceAsync_BlankNote_IsPersistedAsNone()
    {
        await SaveNewAssetAsync(ValuationMethod.ProviderValue);
        var request = NewPrice(12000m, NewAssetName);
        request.SourceReference = "   ";

        await _service.SetPriceAsync(request);

        PersistedPrices(NewAssetName).Should().ContainSingle().Which.SourceReference.Should().BeNull();
    }

    [Fact]
    public async Task SetPriceAsync_BalanceWithThreeDecimals_IsRefusedAndNothingIsSaved()
    {
        await SaveNewAssetAsync(ValuationMethod.ProviderValue);

        Func<Task> act = () => _service.SetPriceAsync(NewPrice(12000.555m, NewAssetName));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Enter a balance with up to 2 decimals.");
        PersistedPrices(NewAssetName).Should().BeEmpty();
    }

    [Theory]
    [InlineData(ValuationMethod.ProviderValue)]
    [InlineData(ValuationMethod.Manual)]
    public async Task SetPriceAsync_BalanceTrackedHolding_PersistsADeletableProviderValuation(ValuationMethod valuationMethod)
    {
        await SaveNewAssetAsync(valuationMethod);

        await _service.SetPriceAsync(NewPrice(5000m, NewAssetName));

        PersistedPrices(NewAssetName).Should().ContainSingle(p => p.Date == PriceDate && p.Source == PriceSource.ProviderValuation && p.IsManual);

        await _service.DeletePriceAsync(PriceToDelete(NewAssetName));

        PersistedPrices(NewAssetName).Should().BeEmpty();
    }

    [Fact]
    public async Task SetPriceAsync_AssetLeftAtDefaultValuationMethod_PersistsManualSource()
    {
        await _service.SetPriceAsync(NewPrice(100m));

        PersistedPrices().Should().ContainSingle(p => p.Date == PriceDate && p.Source == PriceSource.Manual && p.Currency == string.Empty);
    }

    private static SetAssetPriceDTO NewPrice(decimal price, string assetName = AssetName, string? currency = null) => new()
    {
        BrokerName = BrokerName,
        PortfolioName = PortfolioName,
        AssetName = assetName,
        Date = PriceDate,
        Price = price,
        Currency = currency
    };

    private static DeleteAssetPriceDTO PriceToDelete(string assetName = AssetName) => new()
    {
        BrokerName = BrokerName,
        PortfolioName = PortfolioName,
        AssetName = assetName,
        Date = PriceDate
    };

    private async Task SaveNewAssetAsync(ValuationMethod valuationMethod)
    {
        _repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, valuationMethod);
        await _repository.ApplyAndSaveAsync(() => true);
    }

    private IReadOnlyCollection<AssetPriceSnapshot> PersistedPrices(string assetName = AssetName) =>
        _file.ReloadAsset(BrokerName, PortfolioName, assetName).PriceSnapshots;
}
