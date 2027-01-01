using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Investment.Infrastructure.Persistence;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;
using Financial.Shared.Infrastructure.Persistence;
using Financial.Investment.Infrastructure.Repositories;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public class AssetPriceLookupServiceTests
{
    private const string BrokerName = "XPI";
    private const string PortfolioName = "Default";
    private const string AssetName = "BCIA11";
    private const string NewAssetName = "NEWASSET";

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchSucceeds_PropagatesTheFetchedSourceAndReportsCurrent()
    {
        var (service, _, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(123.45m, PriceSource.Yahoo));
        try
        {
            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Source.Should().Be(PriceSource.Yahoo);
            result.MarketStatus.Should().Be(MarketStatus.Current);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_AssetHasExplicitValuationMethod_PropagatesItToTheFetchRequest()
    {
        var capturingService = new CapturingAssetPriceService(123.45m);
        var (innerRepository, tracer, tempFile) = CreateRepositoryOverTempCopy();
        var repository = new CountingRepository(innerRepository);
        var navigationService = new NavigationService(repository, TestHoldingValuationService.Create(), tracer, NullLogger<NavigationService>.Instance);
        var service = new AssetPriceLookupService(repository, navigationService, capturingService, TestClock.At(), tracer, NullLogger<AssetPriceLookupService>.Instance);
        try
        {
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetValuationMethod(ValuationMethod.BondQuote);
            await repository.ApplyAndSaveAsync(() => true);

            await service.GetCurrentPriceAsync(BuildRequest());

            capturingService.LastRequest.Should().NotBeNull();
            capturingService.LastRequest!.ValuationMethod.Should().Be(ValuationMethod.BondQuote);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchSucceeds_SamePriceButDifferentRecordedSource_RewritesTheSource()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(123.45m, PriceSource.Google));
        try
        {
            var today = TestClock.Today;
            var asset = repository.GetAsset(BrokerName, PortfolioName, AssetName)!;
            asset.SetPrice(today, 123.45m, PriceSource.Unknown, currency: string.Empty, sourceReference: null, TestClock.Default, today);
            await repository.ApplyAndSaveAsync(() => true);

            await service.GetCurrentPriceAsync(BuildRequest());

            var entry = repository.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(today);
            entry.Should().NotBeNull();
            entry!.Source.Should().Be(PriceSource.Google);
            entry.Price.Should().Be(123.45m);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_FallsBackToStoredPrice_PropagatesItsRecordedSource()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Failure());
        try
        {
            var oldDate = TestClock.Today.AddDays(-10);
            var asset = repository.GetAsset(BrokerName, PortfolioName, AssetName)!;
            asset.SetPrice(oldDate, 88m, PriceSource.StatusInvest, currency: "BRL", sourceReference: null, TestClock.Default, oldDate);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(88m);
            result.Source.Should().Be(PriceSource.StatusInvest);
            result.MarketStatus.Should().Be(MarketStatus.Stale);
            result.FetchIssue.Should().BeNull();
            result.FetchIssueSource.Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_SourceUnavailable_FallsBackWithTheIssue()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Unavailable(PriceLookupIssue.NotFound));
        try
        {
            var oldDate = TestClock.Today.AddDays(-3);
            var asset = repository.GetAsset(BrokerName, PortfolioName, AssetName)!;
            asset.SetPrice(oldDate, 3.47m, PriceSource.Cvm, currency: "BRL", sourceReference: null, TestClock.Default, oldDate);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            using var _ = new AssertionScope();
            result.Price.Should().Be(3.47m);
            result.AsOfDate.Should().Be(oldDate);
            result.FetchIssue.Should().Be(PriceLookupIssue.NotFound);
            result.FetchIssueSource.Should().Be(PriceSource.Cvm);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_SourceUnavailable_NoSavedPrice_IsUnavailableWithTheIssue()
    {
        var (service, _, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Unavailable(PriceLookupIssue.SourceUnreachable));
        try
        {
            var result = await service.GetCurrentPriceAsync(BuildRequest());

            using var _ = new AssertionScope();
            result.MarketStatus.Should().Be(MarketStatus.Unavailable);
            result.FetchIssue.Should().Be(PriceLookupIssue.SourceUnreachable);
            result.FetchIssueSource.Should().Be(PriceSource.Cvm);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchSucceeds_SameAutomaticPriceAlreadyRecorded_SkipsSave()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(50m));
        try
        {
            await service.GetCurrentPriceAsync(BuildRequest());
            repository.SaveCount.Should().Be(1);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(50m);
            repository.SaveCount.Should().Be(1);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_ManualEntryForToday_KeepsItInsteadOfOverwriting()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(200m));
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(today, 100m, isManual: true);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(100m, "the manual price outranks the scraped one");
            result.IsManual.Should().BeTrue("so the (Manual) badge is shown");

            var entry = repository.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(today);
            entry!.Price.Should().Be(100m);
            entry.IsManual.Should().BeTrue();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_ManualEntryForToday_WritesNothing()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(200m));
        try
        {
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!
                .SetPrice(TestClock.Today, 100m, isManual: true);
            await repository.ApplyAndSaveAsync(() => true);
            var savesBefore = repository.SaveCount;

            await service.GetCurrentPriceAsync(BuildRequest());

            repository.SaveCount.Should().Be(savesBefore);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// The fetch is skipped entirely, since its result would be discarded. Deleting the manual
    /// entry - which the price endpoints do allow - restores automatic pricing.
    /// </summary>
    [Fact]
    public async Task GetCurrentPriceAsync_ManualEntryForToday_DoesNotFetchAtAll()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.NotUsed());
        try
        {
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!
                .SetPrice(TestClock.Today, 100m, isManual: true);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(100m);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_ManualEntryForAnEarlierDate_StillRecordsTodayAutomatically()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(200m));
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!
                .SetPrice(today.AddDays(-1), 100m, isManual: true);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(200m);
            result.IsManual.Should().BeFalse();

            var entry = repository.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(today);
            entry!.Price.Should().Be(200m);
            entry.IsManual.Should().BeFalse();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_ManualEntryExistsForToday_ReturnsFallbackIsManualTrue()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Failure());
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(today, 321.5m, isManual: true);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(321.5m);
            result.IsManual.Should().BeTrue();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_AutomaticEntryExistsForToday_ReturnsFallbackIsManualFalse()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Failure());
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(today, 88m, isManual: false);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(88m);
            result.IsManual.Should().BeFalse();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_OnlyAnEarlierEntryExists_ReturnsThatPriceInsteadOfThrowing()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Failure());
        try
        {
            var yesterday = TestClock.Today.AddDays(-1);
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(yesterday, 75m, isManual: false);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(75m);
            result.AsOfDate.Should().Be(yesterday);
            result.Name.Should().Be(AssetName);
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(TestClock.Today).Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_SeveralEarlierEntriesExist_ReturnsTheMostRecentOne()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Failure());
        try
        {
            var today = TestClock.Today;
            var asset = repository.GetAsset(BrokerName, PortfolioName, AssetName)!;
            asset.SetPrice(today.AddDays(-5), 50m, isManual: false);
            asset.SetPrice(today.AddDays(-1), 75m, isManual: false);
            asset.SetPrice(today.AddDays(-3), 60m, isManual: false);
            await repository.ApplyAndSaveAsync(() => true);

            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.Price.Should().Be(75m);
            result.AsOfDate.Should().Be(today.AddDays(-1));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// The fallback branch is the only one that swallows the fetch failure, so it is the only
    /// place the failure can still be reported. A whole portfolio grid of failed scrapes was
    /// previously invisible.
    /// </summary>
    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_AutomaticEntryExistsForToday_LogsTheErrorType()
    {
        var (service, repository, logger, tempFile) = CreateRecordingServiceOverRepository(StubAssetPriceService.Failure());
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(today, 88m, isManual: false);
            await repository.ApplyAndSaveAsync(() => true);

            await service.GetCurrentPriceAsync(BuildRequest());

            var entry = logger.Entries.Should().ContainSingle(recorded => recorded.Level == LogLevel.Warning).Subject;
            entry.Message.Should().Contain(nameof(InvalidOperationException)).And.Contain(BuildRequest().Ticker);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// A provider's message can quote the price it was fetching, which may not reach the log
    /// stream. Only the exception type and the ticker, a public market symbol, do.
    /// </summary>
    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFallsBack_LogsNeitherTheExceptionMessageNorThePrice()
    {
        var (service, repository, logger, tempFile) = CreateRecordingServiceOverRepository(StubAssetPriceService.Failure());
        try
        {
            var today = TestClock.Today;
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.SetPrice(today, 88m, isManual: false);
            await repository.ApplyAndSaveAsync(() => true);

            await service.GetCurrentPriceAsync(BuildRequest());

            var entry = logger.Entries.Should().ContainSingle(recorded => recorded.Level == LogLevel.Warning).Subject;
            entry.Message.Should().NotContain("No asset price fetcher is registered").And.NotContain("88");
            entry.Exception.Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchFails_NoHistoryAtAll_ReturnsUnavailableAndOnlyWarns()
    {
        var (service, repository, logger, tempFile) = CreateRecordingServiceOverRepository(StubAssetPriceService.Failure());
        try
        {
            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.MarketStatus.Should().Be(MarketStatus.Unavailable);
            result.Price.Should().Be(0m);
            result.IsManual.Should().BeFalse();
            result.Source.Should().Be(PriceSource.Unknown);
            result.Name.Should().Be(AssetName);
            repository.GetAsset(BrokerName, PortfolioName, AssetName)!.GetPriceForDate(TestClock.Today).Should().BeNull();
            logger.Entries.Should().Contain(recorded => recorded.Level == LogLevel.Warning)
                .And.NotContain(recorded => recorded.Level == LogLevel.Error);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_MissingPortfolioName_SkipsHistoryEntirely()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(15m));
        try
        {
            var request = BuildRequest();
            request.PortfolioName = null;

            var result = await service.GetCurrentPriceAsync(request);

            result.Price.Should().Be(15m);
            repository.SaveCount.Should().Be(0);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// The portfolio grid fetches every row at once, and a per-asset refresh can land alongside it.
    /// Deciding whether today already has an entry and writing it are one step, so the second call
    /// sees the first call's entry instead of recording a duplicate.
    /// </summary>
    [Fact]
    public async Task GetCurrentPriceAsync_ConcurrentCallsForTheSameAsset_RecordThePriceOnce()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Success(10m));
        try
        {
            await Task.WhenAll(
                Task.Run(() => service.GetCurrentPriceAsync(BuildRequest())),
                Task.Run(() => service.GetCurrentPriceAsync(BuildRequest())));

            repository.SaveCount.Should().Be(1);
            ReloadAssetFromDisk(tempFile)!.PriceSnapshots
                .Count(entry => entry.Date == TestClock.Today)
                .Should().Be(1);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(ValuationMethod.ProviderValue)]
    [InlineData(ValuationMethod.Manual)]
    public async Task GetCurrentPriceAsync_InvestorValuedHolding_ReturnsOldRecordedValueWithoutFetching(ValuationMethod valuationMethod)
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.NotUsed());
        try
        {
            var oldDate = TestClock.Today.AddDays(-30);
            var asset = repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, valuationMethod);
            asset.SetPrice(oldDate, 5000m, isManual: false);

            var result = await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            result.Price.Should().Be(5000m);
            repository.SaveCount.Should().Be(0);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(GlobalAssetClass.Fund, "11222333000181")]
    [InlineData(GlobalAssetClass.Equity, null)]
    public async Task GetCurrentPriceAsync_SendsTheFundCnpjOnlyForACvmPricedHolding(GlobalAssetClass assetClass, string? expected)
    {
        AssetPriceRequestDTO? sent = null;
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Capturing(request => sent = request, 10m));
        try
        {
            var asset = repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, ValuationMethod.Unspecified);
            asset.UpdateIdentity(NewAssetName, string.Empty, "BVMF", NewAssetName, CountryCode.BR, string.Empty, assetClass);
            asset.SetCnpj("11222333000181");

            await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            sent!.CvmFundCnpj.Should().Be(expected);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [Trait("AC", "P69-F03-balance-entries-06")]
    [InlineData(35, MarketStatus.Current)]
    [InlineData(36, MarketStatus.Stale)]
    public async Task GetCurrentPriceAsync_BalanceHolding_StatusFollowsTheThirtyFiveDayRule(int daysOld, MarketStatus expected)
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.NotUsed());
        try
        {
            var asset = repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, ValuationMethod.ProviderValue);
            asset.SetPrice(TestClock.Today.AddDays(-daysOld), 5000m, isManual: false);

            var result = await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            result.MarketStatus.Should().Be(expected);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_DatedLivePrice_RecordsOnItsDateWithItsReference()
    {
        var quoteDate = TestClock.Today.AddDays(-3);
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Dated(3.48m, quoteDate, "competence"));
        try
        {
            var asset = repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, ValuationMethod.Unspecified);

            await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            using (new AssertionScope())
            {
                asset.GetPriceForDate(quoteDate)!.SourceReference.Should().Be("competence");
                asset.GetPriceForDate(quoteDate)!.Price.Should().Be(3.48m);
                asset.GetPriceForDate(TestClock.Today).Should().BeNull();
            }
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_DatedLivePrice_ManualEntryOnThatDate_IsKept()
    {
        var quoteDate = TestClock.Today.AddDays(-3);
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Dated(3.48m, quoteDate, "competence"));
        try
        {
            var asset = repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, ValuationMethod.Unspecified);
            asset.SetPrice(quoteDate, 3.30m, isManual: true);

            await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            using (new AssertionScope())
            {
                asset.GetPriceForDate(quoteDate)!.Price.Should().Be(3.30m);
                repository.SaveCount.Should().Be(0);
            }
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(2026, 10, 2, MarketStatus.Current)]
    [InlineData(2026, 10, 1, MarketStatus.Stale)]
    public async Task GetCurrentPriceAsync_DatedLivePrice_StatusFollowsTheWeekdayRule(int year, int month, int day, MarketStatus expected)
    {
        var (service, _, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.Dated(3.48m, new DateOnly(year, month, day), null));
        try
        {
            var result = await service.GetCurrentPriceAsync(BuildRequest());

            result.MarketStatus.Should().Be(expected);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_ProviderValueMethod_NoRecordedValueYet_ReturnsUnavailableInsteadOfThrowing()
    {
        var (service, repository, tempFile) = CreateServiceWithAssetPriceService(StubAssetPriceService.NotUsed());
        try
        {
            repository.GetInvestments().RegisterAsset(BrokerName, PortfolioName, NewAssetName, ValuationMethod.ProviderValue);

            var result = await service.GetCurrentPriceAsync(BuildRequest(NewAssetName));

            result.MarketStatus.Should().Be(MarketStatus.Unavailable);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(null, AssetName)]
    [InlineData("  ", AssetName)]
    [InlineData("Caller label", "Caller label")]
    public async Task GetCurrentPriceAsync_FetchRequest_NamesTheHoldingOnlyWhenTheCallerSentNoName(string? requestedName, string expectedName)
    {
        var capturingService = new CapturingAssetPriceService(10m);
        var (service, _, tempFile) = CreateServiceWithAssetPriceService(capturingService);
        try
        {
            var request = BuildRequest();
            request.Name = requestedName;

            await service.GetCurrentPriceAsync(request);

            capturingService.LastRequest!.Name.Should().Be(expectedName);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_WithoutAssetContext_FetchFails_RecordsAFailedSpanAndRethrows()
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.Failure());
        try
        {
            var request = BuildRequest();
            request.PortfolioName = null;

            var act = () => service.GetCurrentPriceAsync(request);

            await act.Should().ThrowAsync<InvalidOperationException>();
            tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.AssetPriceLookupService.GetCurrentPrice");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_WithoutAssetContext_EveryProviderFails_ReportsTheSourceAsUnavailable()
    {
        var everyProviderFailed = new InvalidOperationException("Both failed.", new AggregateException(new HttpRequestException("down")));
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.Failure(everyProviderFailed));
        try
        {
            var request = BuildRequest();
            request.PortfolioName = null;

            var act = () => service.GetCurrentPriceAsync(request);

            (await act.Should().ThrowAsync<PriceSourceUnavailableException>()).Which.Issue.Should().Be(PriceLookupIssue.SourceUnreachable);
            tracer.ShouldHaveFailedSpan<PriceSourceUnavailableException>("Investment.AssetPriceLookupService.GetCurrentPrice");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    private static AssetPriceRequestDTO BuildRequest(string assetName = AssetName) => new()
    {
        Exchange = "BVMF",
        Ticker = assetName,
        BrokerName = BrokerName,
        PortfolioName = PortfolioName,
        AssetName = assetName
    };

    [Fact]
    public async Task GetCurrentPriceAsync_WhenPersistenceFails_ReturnsTheFetchedPriceButReportsFailure()
    {
        var (service, tracer, logger, tempFile) = CreateRecordingService(StubAssetPriceService.Success(123.45m), failWrites: true);
        try
        {
            var result = await service.GetCurrentPriceAsync(BuildRequest());

            using var _ = new AssertionScope();
            result.Price.Should().Be(123.45m);
            result.FetchIssue.Should().Be(PriceLookupIssue.NotSaved);
            result.FetchIssueSource.Should().Be(result.Source);
            tracer.ShouldHaveFailedSpan<IOException>("Investment.AssetPriceLookupService.GetCurrentPrice");
            var entry = logger.Entries.Should().ContainSingle(recorded => recorded.Level == LogLevel.Error).Subject;
            entry.Message.Should().Contain(nameof(IOException));
            entry.Message.Should().NotContain(BrokerName).And.NotContain(PortfolioName).And.NotContain(AssetName)
                .And.NotContain("being used by another process");
            entry.Exception.Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_LiveFetchSucceeds_PersistsTheEntryWithItsSourceAndReportsSuccess()
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.Success(321.5m, PriceSource.Google));
        try
        {
            await service.GetCurrentPriceAsync(BuildRequest());

            var entry = ReloadAssetFromDisk(tempFile)!.GetPriceForDate(TestClock.Today);
            entry.Should().NotBeNull();
            entry!.Price.Should().Be(321.5m);
            entry.IsManual.Should().BeFalse();
            entry.Source.Should().Be(PriceSource.Google);
            entry.Currency.Should().BeEmpty();
            tracer.ShouldHaveSucceededSpan("Investment.AssetPriceLookupService.GetCurrentPrice");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task GetCurrentPriceAsync_WhenAssetContextResolvesNothing_LogsAWarningWithoutTheNames()
    {
        var (service, _, logger, tempFile) = CreateRecordingService(StubAssetPriceService.Success(10m));
        try
        {
            var request = BuildRequest();
            request.AssetName = "NOT-A-REAL-ASSET";

            await service.GetCurrentPriceAsync(request);

            var entry = logger.Entries.Should().ContainSingle(recorded => recorded.Level == LogLevel.Warning).Subject;
            entry.Message.Should().Contain("GetCurrentPrice");
            entry.Message.Should().NotContain(BrokerName).And.NotContain(PortfolioName).And.NotContain("NOT-A-REAL-ASSET");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// A blank portfolio or asset name is a deliberate lookup-only request, not a misroute, so it
    /// must not produce a warning on every batch price check.
    /// </summary>
    [Fact]
    public async Task GetCurrentPriceAsync_WithoutAssetContext_DoesNotWarn()
    {
        var (service, _, logger, tempFile) = CreateRecordingService(StubAssetPriceService.Success(10m));
        try
        {
            var request = BuildRequest();
            request.PortfolioName = null;
            request.AssetName = null;

            await service.GetCurrentPriceAsync(request);

            logger.Entries.Should().NotContain(recorded => recorded.Level == LogLevel.Warning);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceOnDate_KnownHolding_AsksForTheDateWithTheHoldingsOwnDetails()
    {
        AssetPriceRequestDTO? asked = null;
        var date = TestClock.Today.AddDays(-2);
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.OnDate((request, requested) =>
        {
            asked = request;
            return AssetQuoteOnDate.Found(requested, 1.5m, "reference");
        }));
        try
        {
            var result = service.GetPriceOnDate(BrokerName, PortfolioName, AssetName, date);

            using var _ = new AssertionScope();
            result.Price.Should().Be(1.5m);
            result.Date.Should().Be(date);
            asked!.Ticker.Should().Be(AssetName);
            asked.AssetName.Should().Be(AssetName);
            tracer.ShouldHaveSucceededSpan("Investment.AssetPriceLookupService.GetPriceOnDate");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceOnDate_FutureDate_Throws()
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.NotUsed());
        try
        {
            var act = () => service.GetPriceOnDate(BrokerName, PortfolioName, AssetName, TestClock.Today.AddDays(1));

            using var _ = new AssertionScope();
            act.Should().Throw<ArgumentException>().WithMessage("Date can't be in the future.*");
            tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetPriceLookupService.GetPriceOnDate");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceOnDate_UnknownAsset_Throws()
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.NotUsed());
        try
        {
            var act = () => service.GetPriceOnDate(BrokerName, PortfolioName, "NOSUCHASSET", TestClock.Today);

            using var _ = new AssertionScope();
            act.Should().Throw<KeyNotFoundException>();
            tracer.ShouldHaveFailedSpan<KeyNotFoundException>("Investment.AssetPriceLookupService.GetPriceOnDate");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceSeries_KnownHolding_AsksForEachMonthOnceWithTheHoldingsOwnDetails()
    {
        AssetPriceRequestDTO? asked = null;
        IReadOnlyCollection<DateOnly>? askedMonths = null;
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.Series((request, months) =>
        {
            asked = request;
            askedMonths = months;
            return new AssetPriceSeriesDTO { Prices = [new AssetPricePointDTO { Date = new DateOnly(2026, 9, 30), Price = 1.5m }] };
        }));
        try
        {
            var result = service.GetPriceSeries(BrokerName, PortfolioName, AssetName, [new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 15), new DateOnly(2026, 10, 1)]);

            using var _ = new AssertionScope();
            result.Prices.Should().ContainSingle().Which.Price.Should().Be(1.5m);
            askedMonths.Should().Equal(new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1));
            asked!.AssetName.Should().Be(AssetName);
            tracer.ShouldHaveSucceededSpan("Investment.AssetPriceLookupService.GetPriceSeries");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceSeries_AMonthAfterTheCurrentOne_Throws() =>
        GetPriceSeries_ShouldReject([CurrentMonth(), CurrentMonth().AddMonths(1)], "Months can't be in the future.*");

    [Fact]
    public void GetPriceSeries_NoMonth_Throws() =>
        GetPriceSeries_ShouldReject([], "Ask for at least one month.*");

    private static DateOnly CurrentMonth() => new(TestClock.Today.Year, TestClock.Today.Month, 1);

    private static void GetPriceSeries_ShouldReject(IReadOnlyCollection<DateOnly> months, string message)
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.NotUsed());
        try
        {
            var act = () => service.GetPriceSeries(BrokerName, PortfolioName, AssetName, months);

            using var _ = new AssertionScope();
            act.Should().Throw<ArgumentException>().WithMessage(message);
            tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetPriceLookupService.GetPriceSeries");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceSeries_UnknownAsset_Throws()
    {
        var (service, tracer, _, tempFile) = CreateRecordingService(StubAssetPriceService.NotUsed());
        try
        {
            var act = () => service.GetPriceSeries(BrokerName, PortfolioName, "NOSUCHASSET", [new DateOnly(2026, 10, 1)]);

            using var _ = new AssertionScope();
            act.Should().Throw<KeyNotFoundException>();
            tracer.ShouldHaveFailedSpan<KeyNotFoundException>("Investment.AssetPriceLookupService.GetPriceSeries");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetPriceSeries_SourceUnreachable_ReturnsTheIssueAndLogsTheExceptionType()
    {
        var (service, tracer, logger, tempFile) = CreateRecordingService(StubAssetPriceService.Series((_, _) =>
            throw new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.SourceUnreachable)));
        try
        {
            var result = service.GetPriceSeries(BrokerName, PortfolioName, AssetName, [new DateOnly(2026, 10, 1)]);

            using var _ = new AssertionScope();
            result.Issue.Should().Be(PriceLookupIssue.SourceUnreachable);
            result.Prices.Should().BeEmpty();
            logger.Entries.Should().Contain(entry => entry.Level == LogLevel.Warning
                && entry.Message == "GetPriceSeries could not reach the price source: PriceSourceUnavailableException");
            tracer.ShouldHaveSucceededSpan("Investment.AssetPriceLookupService.GetPriceSeries");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    private static Asset? ReloadAssetFromDisk(string tempFile)
    {
        var storage = new LocalJsonStorage(tempFile);
        var serializer = new InvestmentSerializerAdapter();
        var repository = new InvestmentJsonRepository(InvestmentLoader.LoadSync(storage, serializer, TestClock.At()), storage, serializer);
        return repository.GetAsset(BrokerName, PortfolioName, AssetName);
    }

    private static (AssetPriceLookupService Service, RecordingTelemetryTracer Tracer, RecordingLogger<AssetPriceLookupService> Logger, string TempFile)
        CreateRecordingService(IAssetPriceService assetPriceService, bool failWrites = false)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"data.test.{Guid.NewGuid():N}.json");
        File.Copy(TestDataPaths.DataJsonFile, tempFile, true);

        IJsonStorage storage = new LocalJsonStorage(tempFile);
        var serializer = new InvestmentSerializerAdapter();
        var investments = InvestmentLoader.LoadSync(storage, serializer, TestClock.At());
        if (failWrites)
        {
            storage = new RecordingJsonStorage(storage) { FailWrites = true };
        }

        var tracer = new RecordingTelemetryTracer();
        var logger = new RecordingLogger<AssetPriceLookupService>();
        var repository = new InvestmentJsonRepository(investments, storage, serializer);
        var navigationService = new NavigationService(repository, TestHoldingValuationService.Create(), tracer, NullLogger<NavigationService>.Instance);

        return (new AssetPriceLookupService(repository, navigationService, assetPriceService, TestClock.At(), tracer, logger), tracer, logger, tempFile);
    }

    /// <summary>Loads a repository over a private copy of the test data file, so a test that mutates
    /// it cannot affect any other.</summary>
    private static (InvestmentJsonRepository Repository, RecordingTelemetryTracer Tracer, string TempFile) CreateRepositoryOverTempCopy()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"data.test.{Guid.NewGuid():N}.json");
        File.Copy(TestDataPaths.DataJsonFile, tempFile, true);

        var storage = new LocalJsonStorage(tempFile);
        var serializer = new InvestmentSerializerAdapter();
        return (new InvestmentJsonRepository(InvestmentLoader.LoadSync(storage, serializer, TestClock.At()), storage, serializer),
            new RecordingTelemetryTracer(), tempFile);
    }

    /// <summary>Same private temp copy as the other helpers, but with a recording logger and the
    /// repository exposed, for tests that seed price history before exercising the service.</summary>
    private static (AssetPriceLookupService Service, InvestmentJsonRepository Repository, RecordingLogger<AssetPriceLookupService> Logger, string TempFile)
        CreateRecordingServiceOverRepository(IAssetPriceService assetPriceService)
    {
        var (repository, tracer, tempFile) = CreateRepositoryOverTempCopy();
        var logger = new RecordingLogger<AssetPriceLookupService>();
        var navigationService = new NavigationService(repository, TestHoldingValuationService.Create(), tracer, NullLogger<NavigationService>.Instance);

        return (new AssetPriceLookupService(repository, navigationService, assetPriceService, TestClock.At(), tracer, logger), repository, logger, tempFile);
    }

    private static (AssetPriceLookupService Service, CountingRepository Repository, string TempFile) CreateServiceWithAssetPriceService(IAssetPriceService assetPriceService)
    {
        var (innerRepository, tracer, tempFile) = CreateRepositoryOverTempCopy();
        var repository = new CountingRepository(innerRepository);
        var navigationService = new NavigationService(repository, TestHoldingValuationService.Create(), tracer, NullLogger<NavigationService>.Instance);
        var service = new AssetPriceLookupService(repository, navigationService, assetPriceService, TestClock.At(), tracer, NullLogger<AssetPriceLookupService>.Instance);

        return (service, repository, tempFile);
    }

    private sealed class StubAssetPriceService : IAssetPriceService
    {
        public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => true;

        private readonly Func<AssetPriceRequestDTO, AssetPriceDTO> _handler;
        private Func<AssetPriceRequestDTO, DateOnly, AssetQuoteOnDate> _onDate = (_, _) => throw new NotImplementedException("Not expected to be called in this test.");
        private Func<AssetPriceRequestDTO, IReadOnlyCollection<DateOnly>, AssetPriceSeriesDTO> _series = (_, _) => throw new NotImplementedException("Not expected to be called in this test.");

        private StubAssetPriceService(Func<AssetPriceRequestDTO, AssetPriceDTO> handler)
        {
            _handler = handler;
        }

        public static StubAssetPriceService Success(decimal price) =>
            new(request => new AssetPriceDTO { Exchange = request.Exchange, Ticker = request.Ticker, Price = price, MarketStatus = MarketStatus.Current });

        public static StubAssetPriceService Success(decimal price, PriceSource source) =>
            new(request => new AssetPriceDTO { Exchange = request.Exchange, Ticker = request.Ticker, Price = price, Source = source, MarketStatus = MarketStatus.Current });

        public static StubAssetPriceService Failure(Exception? failure = null) =>
            new(_ => throw failure ?? new InvalidOperationException("No asset price fetcher is registered."));

        public static StubAssetPriceService Unavailable(PriceLookupIssue issue) =>
            new(_ => throw new PriceSourceUnavailableException(PriceSource.Cvm, issue));

        public static StubAssetPriceService Capturing(Action<AssetPriceRequestDTO> capture, decimal price) =>
            new(request =>
            {
                capture(request);
                return new AssetPriceDTO { Exchange = request.Exchange, Ticker = request.Ticker, Price = price, MarketStatus = MarketStatus.Current };
            });

        public static StubAssetPriceService Dated(decimal price, DateOnly asOfDate, string? sourceReference) =>
            new(request => new AssetPriceDTO
            {
                Exchange = request.Exchange,
                Ticker = request.Ticker,
                Price = price,
                AsOfDate = asOfDate,
                SourceReference = sourceReference,
                MarketStatus = MarketStatus.Current
            });

        public static StubAssetPriceService OnDate(Func<AssetPriceRequestDTO, DateOnly, AssetQuoteOnDate> onDate) =>
            new(_ => throw new NotImplementedException("Not expected to be called in this test.")) { _onDate = onDate };

        public static StubAssetPriceService Series(Func<AssetPriceRequestDTO, IReadOnlyCollection<DateOnly>, AssetPriceSeriesDTO> series) =>
            new(_ => throw new NotImplementedException("Not expected to be called in this test.")) { _series = series };

        public static StubAssetPriceService NotUsed() =>
            new(_ => throw new NotImplementedException("Not expected to be called in this test."));

        public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request) => _handler(request);

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date) => _onDate(request, date);

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => _series(request, monthStarts);
    }

    private sealed class CapturingAssetPriceService : IAssetPriceService
    {
        public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => true;

        private readonly decimal _price;

        public CapturingAssetPriceService(decimal price)
        {
            _price = price;
        }

        public AssetPriceRequestDTO? LastRequest { get; private set; }

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date) => throw new NotImplementedException();

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => throw new NotImplementedException();

        public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request)
        {
            LastRequest = request;
            return new AssetPriceDTO { Exchange = request.Exchange, Ticker = request.Ticker, Price = _price, MarketStatus = MarketStatus.Current };
        }
    }

    private sealed class CountingRepository : IInvestmentRepository
    {
        private readonly IInvestmentRepository _inner;

        public CountingRepository(IInvestmentRepository inner)
        {
            _inner = inner;
        }

        public int SaveCount { get; private set; }

        public IEnumerable<Asset> GetAssetsByBroker(string name, InvestmentScope scope = InvestmentScope.Active) =>
            _inner.GetAssetsByBroker(name, scope);

        public IEnumerable<Asset> GetAssetsByBrokerPortfolio(string broker, string portfolio, InvestmentScope scope = InvestmentScope.Active) =>
            _inner.GetAssetsByBrokerPortfolio(broker, portfolio, scope);

        public IEnumerable<Broker> GetBrokerList(InvestmentScope scope = InvestmentScope.Active) =>
            _inner.GetBrokerList(scope);

        public Investments GetInvestments() => _inner.GetInvestments();

        public Asset? GetAsset(string brokerName, string portfolioName, string assetName, InvestmentScope scope = InvestmentScope.Active) =>
            _inner.GetAsset(brokerName, portfolioName, assetName, scope);

        public SyncStatus GetStatus() => _inner.GetStatus();

        public Task FlushAsync() => _inner.FlushAsync();

        /// <summary>Counts persisted writes, so a call whose mutation reports no change does not
        /// register as a save.</summary>
        public async Task<bool> ApplyAndSaveAsync(Func<bool> applyChanges)
        {
            var saved = await _inner.ApplyAndSaveAsync(applyChanges).ConfigureAwait(false);
            if (saved)
            {
                SaveCount++;
            }

            return saved;
        }
    }
}
