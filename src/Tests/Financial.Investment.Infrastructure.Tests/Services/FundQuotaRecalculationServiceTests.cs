using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public sealed class FundQuotaRecalculationServiceTests : IDisposable
{
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string FundName = "GUEP69";
    private const string SpanName = "Investment.FundQuotaRecalculationService.RecalculateQuotas";
    private static readonly DateOnly FirstQuotaDate = new(2026, 9, 1);
    private static readonly DateOnly SecondQuotaDate = new(2026, 9, 15);
    private static readonly DateOnly ManualPriceWithQuota = new(2026, 9, 30);
    private static readonly DateOnly ManualPriceWithoutQuota = new(2026, 9, 27);

    private readonly PersistedInvestmentFile _file = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly StubQuotes _quotes = new();
    private readonly Guid _firstBuyId;
    private readonly Guid _secondBuyId;

    public FundQuotaRecalculationServiceTests()
    {
        var fund = Asset.Create(FundName, "BVMF", FundName, FundName, CountryCode.BR, "", GlobalAssetClass.Fund);
        fund.SetCnpj("11222333000181");
        var firstBuy = Transaction.Create(new DateTime(2026, 9, 1), Transaction.TransactionType.Buy, 100m, 2m, 5m);
        var secondBuy = Transaction.Create(new DateTime(2026, 9, 15), Transaction.TransactionType.Buy, 50m, 3m, 0m);
        fund.AddTransaction(firstBuy);
        fund.AddTransaction(secondBuy);
        foreach (var date in new[] { ManualPriceWithoutQuota, ManualPriceWithQuota, TestClock.Today })
        {
            fund.SetPrice(date, 9m, PriceSource.Manual, string.Empty, null, TestClock.Default, TestClock.Today);
        }

        var repository = _file.OpenRepository();
        repository.GetInvestments().ActiveBrokers.Single(b => b.Name == Broker).Portfolios.Single(p => p.Name == Portfolio).AddAsset(fund);
        repository.ApplyAndSaveAsync(() => true).GetAwaiter().GetResult();
        _firstBuyId = firstBuy.Id;
        _secondBuyId = secondBuy.Id;

        _quotes.Serve(FirstQuotaDate, 2.5m);
        _quotes.Serve(SecondQuotaDate, 3m);
        _quotes.Serve(ManualPriceWithQuota, 3.25m);
    }

    [Fact]
    public async Task RecalculateAsync_RewritesEveryBuyAndPersists()
    {
        var details = await CreateService().RecalculateAsync(Request(replaceManualPrices: false));

        var reloaded = _file.ReloadAsset(Broker, Portfolio, FundName);
        using (new AssertionScope())
        {
            details.CanRecalculateQuotas.Should().BeTrue();
            reloaded.Transactions.Select(t => (t.Id, t.Quantity, t.UnitPrice, t.Fees)).Should().BeEquivalentTo(new[]
            {
                (_firstBuyId, 80m, 2.5m, 5m),
                (_secondBuyId, 50m, 3m, 0m)
            });
            reloaded.PriceSnapshots.Should().OnlyContain(snapshot => snapshot.Source == PriceSource.Manual);
        }
    }

    [Fact]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-14")]
    public async Task RecalculateAsync_AppliesEveryRowInOneWrite()
    {
        var storage = _file.RecordingStorage();
        var service = CreateService(_file.OpenRepository(storage));

        await service.RecalculateAsync(Request(replaceManualPrices: true));

        storage.WriteCount.Should().Be(1);
    }

    [Fact]
    public async Task RecalculateAsync_ReplaceOn_ReplacesManualPricesBeforeTodayAndDeletesThoseWithoutQuota()
    {
        await CreateService().RecalculateAsync(Request(replaceManualPrices: true));

        var snapshots = _file.ReloadAsset(Broker, Portfolio, FundName).PriceSnapshots.OrderBy(s => s.Date).ToList();
        using (new AssertionScope())
        {
            snapshots.Select(s => (s.Date, s.Price, s.Source, s.SourceReference)).Should().Equal(
                (ManualPriceWithQuota, 3.25m, PriceSource.Cvm, StubQuotes.Reference),
                (TestClock.Today, 9m, PriceSource.Manual, (string?)null));
        }
    }

    [Fact]
    public async Task RecalculateAsync_ReplaceOff_LooksUpOnlyTheQuotaDates()
    {
        await CreateService().RecalculateAsync(Request(replaceManualPrices: false));

        _quotes.Dates.Should().BeEquivalentTo(new[] { FirstQuotaDate, SecondQuotaDate });
    }

    [Fact]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-14")]
    public async Task RecalculateAsync_StorageFails_ChangesNothing()
    {
        var repository = _file.OpenRepository(failWrites: true);

        var act = () => CreateService(repository).RecalculateAsync(Request(replaceManualPrices: true));

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            ShouldBeUnchanged(repository.GetAsset(Broker, Portfolio, FundName)!);
            ShouldBeUnchanged(_file.ReloadAsset(Broker, Portfolio, FundName));
        }
    }

    [Fact]
    public async Task RecalculateAsync_RowWithoutQuota_ThrowsAndChangesNothing()
    {
        var request = Request(replaceManualPrices: false, secondQuotaDate: new DateOnly(2026, 9, 20));

        var act = () => CreateService().RecalculateAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("1 purchase has no CVM quota. Fix its date or enter it manually.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
        ShouldBeUnchanged(_file.ReloadAsset(Broker, Portfolio, FundName));
    }

    [Fact]
    public async Task RecalculateAsync_TwoRowsWithoutQuota_UsesThePluralMessage()
    {
        var request = Request(replaceManualPrices: false, firstQuotaDate: new DateOnly(2026, 9, 2), secondQuotaDate: new DateOnly(2026, 9, 20));

        var act = () => CreateService().RecalculateAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("2 purchases have no CVM quota. Fix their dates or enter them manually.");
    }

    [Fact]
    public async Task RecalculateAsync_SourceUnreachable_ThrowsPriceSourceUnavailable()
    {
        _quotes.Unreachable(SecondQuotaDate);

        var act = () => CreateService().RecalculateAsync(Request(replaceManualPrices: false));

        (await act.Should().ThrowAsync<PriceSourceUnavailableException>()).Which.Issue.Should().Be(PriceLookupIssue.SourceUnreachable);
        _tracer.ShouldHaveFailedSpan<PriceSourceUnavailableException>(SpanName);
        ShouldBeUnchanged(_file.ReloadAsset(Broker, Portfolio, FundName));
    }

    [Fact]
    public async Task RecalculateAsync_FutureQuotaDate_Throws()
    {
        var request = Request(replaceManualPrices: false, secondQuotaDate: TestClock.Today.AddDays(1));

        var act = () => CreateService().RecalculateAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Quota date can't be in the future.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
        _quotes.Dates.Should().BeEmpty();
    }

    [Fact]
    public async Task RecalculateAsync_DuplicateRows_Throws()
    {
        var request = Request(replaceManualPrices: false);
        request.Purchases[1].TransactionId = _firstBuyId;

        var act = () => CreateService().RecalculateAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Send one row per purchase.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
    }

    [Fact]
    public async Task RecalculateAsync_UnknownAsset_Throws()
    {
        var request = Request(replaceManualPrices: false);
        request.AssetName = "MISSING";

        var act = () => CreateService().RecalculateAsync(request);

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("Holding not found.");
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(SpanName);
    }

    [Fact]
    public async Task RecalculateAsync_NotPricedFromCvm_ThrowsBeforeAnyLookup()
    {
        var repository = _file.OpenRepository();
        repository.GetAsset(Broker, Portfolio, FundName)!.SetCnpj(null);

        var act = () => CreateService(repository).RecalculateAsync(Request(replaceManualPrices: false));

        await act.Should().ThrowAsync<InvestmentRuleViolationException>().WithMessage(Asset.NotPricedFromCvmMessage);
        _quotes.Dates.Should().BeEmpty();
    }

    public void Dispose() => _file.Dispose();

    private FundQuotaRecalculationService CreateService(IInvestmentRepository? repository = null)
    {
        repository ??= _file.OpenRepository();
        var navigation = new NavigationService(repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance);
        return new FundQuotaRecalculationService(repository, _quotes, navigation, TestClock.At(), _tracer, NullLogger<FundQuotaRecalculationService>.Instance);
    }

    private FundQuotaRecalculationDTO Request(bool replaceManualPrices, DateOnly? firstQuotaDate = null, DateOnly? secondQuotaDate = null) => new()
    {
        BrokerName = Broker,
        PortfolioName = Portfolio,
        AssetName = FundName,
        Purchases =
        [
            new FundQuotaPurchaseDTO { TransactionId = _firstBuyId, QuotaDate = firstQuotaDate ?? FirstQuotaDate },
            new FundQuotaPurchaseDTO { TransactionId = _secondBuyId, QuotaDate = secondQuotaDate ?? SecondQuotaDate }
        ],
        ReplaceManualPrices = replaceManualPrices
    };

    private void ShouldBeUnchanged(Asset fund)
    {
        fund.Transactions.Select(t => (t.Id, t.Quantity, t.UnitPrice)).Should().BeEquivalentTo(new[]
        {
            (_firstBuyId, 100m, 2m),
            (_secondBuyId, 50m, 3m)
        });
        fund.PriceSnapshots.Should().HaveCount(3).And.OnlyContain(snapshot => snapshot.Source == PriceSource.Manual);
    }

    private sealed class StubQuotes : IAssetPriceService
    {
        public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => true;

        public const string Reference = "CNPJ 11.222.333/0001-81 · competence 30/09/2026";

        private readonly Dictionary<DateOnly, AssetQuoteOnDate> _answers = [];
        private readonly List<DateOnly> _dates = [];

        public IReadOnlyList<DateOnly> Dates => _dates;

        public void Serve(DateOnly date, decimal price) => _answers[date] = AssetQuoteOnDate.Found(date, price, Reference);

        public void Unreachable(DateOnly date) => _answers[date] = AssetQuoteOnDate.Missing(PriceLookupIssue.SourceUnreachable);

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date)
        {
            _dates.Add(date);
            return _answers.GetValueOrDefault(date, AssetQuoteOnDate.Missing(PriceLookupIssue.NotFound));
        }

        public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request) => throw new NotSupportedException();

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => throw new NotSupportedException();
    }
}
