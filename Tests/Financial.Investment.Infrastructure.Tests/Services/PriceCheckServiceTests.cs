using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Persistence;
using Financial.Investment.Infrastructure.Repositories;
using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public sealed class PriceCheckServiceTests : IDisposable
{
    private const string BrokerName = "XPI";
    private const string PortfolioName = "Default";
    private const string AssetName = "BCIA11";
    private const string BalanceAssetName = "Previdencia";

    private readonly string _tempFile = Path.Combine(Path.GetTempPath(), $"data.test.{Guid.NewGuid():N}.json");
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<PriceCheckService> _logger = new();
    private readonly InvestmentJsonRepository _repository;
    private readonly StubPriceSource _source = new();
    private readonly PriceCheckService _sut;

    public PriceCheckServiceTests()
    {
        File.Copy(TestDataPaths.DataJsonFile, _tempFile, true);
        _repository = LoadRepository();
        _repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, BalanceAssetName, ValuationMethod.ProviderValue);
        _sut = new PriceCheckService(_repository, _source, TestClock.At(), _tracer, _logger);
    }

    public void Dispose() => File.Delete(_tempFile);

    [Fact]
    public void GetAssets_ListsEveryActiveAssetInItsBrokerCurrencyByName()
    {
        var activeCount = _repository.GetBrokerList().SelectMany(broker => broker.Portfolios).Sum(portfolio => portfolio.Assets.Count);

        var assets = _sut.GetAssets();

        using (new AssertionScope())
        {
            assets.Should().HaveCount(activeCount);
            assets.Single(asset => asset.AssetName == AssetName).Should().BeEquivalentTo(new
            {
                BrokerName,
                PortfolioName,
                Currency = "BRL",
                CanReadAutomatically = true,
                IsTrackedByBalance = false
            });
            assets.Select(asset => asset.AssetName).Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
            assets.Single(asset => asset.AssetName == BalanceAssetName).Should()
                .BeEquivalentTo(new { CanReadAutomatically = false, IsTrackedByBalance = true });
            _source.ReadCount.Should().Be(0);
        }
    }

    [Fact]
    public void GetAssets_NoSourceSupportsTheAsset_NeedsAManualPrice()
    {
        _source.Supports = false;

        _sut.GetAssets().Should().OnlyContain(asset => !asset.CanReadAutomatically);
    }

    [Fact]
    public void ReadPrice_SourceAnswers_ReturnsThePriceAndRecordsNothing()
    {
        _source.Read = request => Priced(request, 105.2m, PriceSource.Yahoo, publishedOn: TestClock.Today.AddDays(-1));

        var quote = _sut.ReadPrice(BrokerName, PortfolioName, AssetName);

        using (new AssertionScope())
        {
            quote.Should().BeEquivalentTo(new PriceCheckQuoteDTO
            {
                Price = 105.2m,
                Source = PriceSource.Yahoo,
                ReadAt = TestClock.Default,
                PublishedOn = TestClock.Today.AddDays(-1),
                HistoryDate = TestClock.Today
            });
            LoadRepository().GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(TestClock.Today).Should().BeNull();
            _tracer.ShouldHaveSucceededSpan("Investment.PriceCheckService.ReadPrice");
        }
    }

    [Fact]
    public void ReadPrice_QuoteWasReadEarlier_KeepsTheTimeItWasRead()
    {
        var earlier = TestClock.Default.AddMinutes(-4);
        _source.Read = request =>
        {
            var price = Priced(request, 105.2m, PriceSource.Google);
            price.ReadAt = earlier;
            return price;
        };

        _sut.ReadPrice(BrokerName, PortfolioName, AssetName).ReadAt.Should().Be(earlier);
    }

    [Fact]
    public void ReadPrice_SourceDatesItsValue_IsForThatDate()
    {
        var competence = TestClock.Today.AddDays(-2);
        _source.Read = request =>
        {
            var price = Priced(request, 3.5m, PriceSource.Cvm, competence);
            price.AsOfDate = competence;
            return price;
        };

        _sut.ReadPrice(BrokerName, PortfolioName, AssetName).HistoryDate.Should().Be(competence);
    }

    public static TheoryData<Exception, string> Failures => new()
    {
        {
            new InvalidOperationException("Both failed.", new AggregateException(
                new InvalidOperationException("Google is blocked."),
                new InvalidOperationException("Nested.", new AggregateException(
                    new InvalidOperationException("Yahoo returned 404."),
                    new InvalidOperationException("Google is blocked."))))),
            "Google is blocked. Yahoo returned 404."
        },
        { new ArgumentException("Exchange is required.", "request"), "Exchange is required." },
        { new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.SourceUnreachable), "The source could not be reached." },
        { new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.FundHasSubclasses), "The fund has subclasses, so there is no single quota value." },
        { new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.NotFound), "No value was found for this asset." }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void ReadPrice_EverySourceFails_SaysWhyAndLogsOnlyTheType(Exception failure, string reason)
    {
        _source.Read = _ => throw failure;

        var quote = _sut.ReadPrice(BrokerName, PortfolioName, AssetName);

        using (new AssertionScope())
        {
            quote.Price.Should().BeNull();
            quote.FailureReason.Should().Be(reason);
            _logger.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Warning)
                .Which.Message.Should().Contain(failure.GetType().Name).And.NotContain(reason);
        }
    }

    [Fact]
    public void ReadPrice_SourceReturnsZero_IsAFailure()
    {
        _source.Read = request => Priced(request, 0m, PriceSource.Google);

        var quote = _sut.ReadPrice(BrokerName, PortfolioName, AssetName);

        quote.Price.Should().BeNull();
        quote.FailureReason.Should().Be("The source returned no usable price.");
    }

    [Fact]
    public void ReadPrice_UnknownAsset_Throws()
    {
        var act = () => _sut.ReadPrice(BrokerName, PortfolioName, "NoSuchAsset");

        act.Should().Throw<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("Investment.PriceCheckService.ReadPrice");
    }

    [Fact]
    public async Task SavePricesAsync_RecordsReadAndManualPricesInOneSave()
    {
        var readAt = TestClock.Default.AddMinutes(-3);
        var historyDate = TestClock.Today.AddDays(-1);

        var result = await _sut.SavePricesAsync(Request(
            Checked(AssetName, 105.2m, PriceSource.Google, historyDate, readAt, "note"),
            Checked(BalanceAssetName, 0m)));

        using (new AssertionScope())
        {
            result.SavedCount.Should().Be(2);
            result.Failures.Should().BeEmpty();
            var reloaded = LoadRepository();
            reloaded.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(historyDate).Should()
                .BeEquivalentTo(new { Price = 105.2m, Source = PriceSource.Google, RetrievedAt = readAt, SourceReference = "note" });
            reloaded.GetAsset(BrokerName, PortfolioName, BalanceAssetName)!.GetPriceForDate(TestClock.Today).Should()
                .BeEquivalentTo(new { Price = 0m, Source = PriceSource.ProviderValuation });
        }
    }

    [Fact]
    public async Task SavePricesAsync_DateAlreadyInHistory_ReplacesTheEntry()
    {
        await _sut.SavePricesAsync(Request(Checked(AssetName, 100m)));

        await _sut.SavePricesAsync(Request(Checked(AssetName, 110m, PriceSource.Google)));

        LoadRepository().GetAsset(BrokerName, PortfolioName, AssetName)!.PriceSnapshots
            .Where(entry => entry.Date == TestClock.Today).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Price = 110m, Source = PriceSource.Google });
    }

    [Theory]
    [InlineData(PriceSource.ProviderValuation, "Statement of December")]
    [InlineData(PriceSource.Google, null)]
    public async Task SavePricesAsync_TypedPriceReplacesTodaysEntry_KeepsOnlyAManualNote(PriceSource existingSource, string? expectedNote)
    {
        _repository.GetAsset(BrokerName, PortfolioName, BalanceAssetName)!
            .SetPrice(TestClock.Today, 500m, existingSource, string.Empty, "Statement of December", TestClock.Default, TestClock.Today);

        await _sut.SavePricesAsync(Request(Checked(BalanceAssetName, 510m)));

        LoadRepository().GetAsset(BrokerName, PortfolioName, BalanceAssetName)!.GetPriceForDate(TestClock.Today).Should()
            .BeEquivalentTo(new { Price = 510m, SourceReference = expectedNote });
    }

    [Fact]
    public async Task SavePricesAsync_SomePricesAreRefused_SavesTheOthersAndNamesEachFailure()
    {
        var result = await _sut.SavePricesAsync(Request(
            Checked("NoSuchAsset", 10m),
            Checked(BalanceAssetName, 10.555m),
            Checked(AssetName, 105.2m)));

        using (new AssertionScope())
        {
            result.SavedCount.Should().Be(1);
            result.Failures.Select(failure => (failure.AssetName, failure.Reason)).Should().Equal(
                ("NoSuchAsset", "Asset not found."),
                (BalanceAssetName, "Enter a balance with up to 2 decimals."));
            LoadRepository().GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(TestClock.Today)!.Price.Should().Be(105.2m);
        }
    }

    [Theory]
    [InlineData(BalanceAssetName, PriceSource.Google, "This asset's value is entered by hand, not read from a source.")]
    [InlineData(AssetName, PriceSource.Manual, "The price names no source it could have been read from.")]
    [InlineData(AssetName, PriceSource.ProviderValuation, "The price names no source it could have been read from.")]
    [InlineData(AssetName, PriceSource.Unknown, "The price names no source it could have been read from.")]
    public async Task SavePricesAsync_SourceTheAssetCannotBeReadFrom_IsRefused(string assetName, PriceSource source, string reason)
    {
        var result = await _sut.SavePricesAsync(Request(Checked(assetName, 10m, source)));

        result.SavedCount.Should().Be(0);
        result.Failures.Should().ContainSingle().Which.Reason.Should().Be(reason);
        _repository.GetAsset(BrokerName, PortfolioName, assetName)!.GetPriceForDate(TestClock.Today).Should().BeNull();
    }

    [Fact]
    public async Task ReadPrice_SaysWhenSavingWouldReplaceAManualPrice()
    {
        _sut.ReadPrice(BrokerName, PortfolioName, AssetName).ReplacesManualPrice.Should().BeFalse();
        await _sut.SavePricesAsync(Request(Checked(AssetName, 100m)));
        _sut.ReadPrice(BrokerName, PortfolioName, AssetName).ReplacesManualPrice.Should().BeTrue();
        await _sut.SavePricesAsync(Request(Checked(AssetName, 110m, PriceSource.Google)));
        _sut.ReadPrice(BrokerName, PortfolioName, AssetName).ReplacesManualPrice.Should().BeFalse();
    }

    [Fact]
    public void ReadPrice_AssetValuedByHand_AsksNoSource()
    {
        var quote = _sut.ReadPrice(BrokerName, PortfolioName, BalanceAssetName);

        quote.FailureReason.Should().Be("This asset's value is entered by hand, not read from a source.");
        _source.ReadCount.Should().Be(0);
    }

    [Fact]
    public async Task SavePricesAsync_NoPrices_Throws()
    {
        var act = () => _sut.SavePricesAsync(Request());

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("There are no prices to save.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.PriceCheckService.SavePrices");
    }

    private InvestmentJsonRepository LoadRepository()
    {
        var storage = new LocalJsonStorage(_tempFile);
        var serializer = new InvestmentSerializerAdapter();
        return new InvestmentJsonRepository(InvestmentLoader.LoadSync(storage, serializer, TestClock.At()), storage, serializer);
    }

    private static SaveCheckedPricesDTO Request(params CheckedPriceDTO[] prices) => new() { Prices = [.. prices] };

    private static CheckedPriceDTO Checked(
        string assetName, decimal price, PriceSource? source = null, DateOnly? historyDate = null, DateTimeOffset? readAt = null, string? reference = null) =>
        new()
        {
            BrokerName = BrokerName,
            PortfolioName = PortfolioName,
            AssetName = assetName,
            Price = price,
            Source = source,
            HistoryDate = historyDate,
            ReadAt = readAt,
            SourceReference = reference
        };

    private static AssetPriceDTO Priced(AssetPriceRequestDTO request, decimal price, PriceSource source, DateOnly? publishedOn = null) =>
        new() { Exchange = request.Exchange, Ticker = request.Ticker, Price = price, Source = source, PublishedOn = publishedOn };

    private sealed class StubPriceSource : IAssetPriceService
    {
        public bool Supports { get; set; } = true;

        public int ReadCount { get; private set; }

        public Func<AssetPriceRequestDTO, AssetPriceDTO> Read { get; set; } = request => Priced(request, 1m, PriceSource.Google);

        public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => Supports;

        public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request)
        {
            ReadCount++;
            return Read(request);
        }

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date) => throw new NotSupportedException();

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => throw new NotSupportedException();
    }
}
