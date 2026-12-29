using Financial.Investment.Application.Configuration;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Infrastructure.DependencyInjection;
using Financial.Investment.Infrastructure.Interfaces;
using Financial.Investment.Infrastructure.Services;
using Financial.Shared.Abstractions.Configuration;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Infrastructure.DependencyInjection;
using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Financial.Investment.Infrastructure.Tests.DependencyInjection;

[Trait("Category", "Integration")]
public class InvestmentInfrastructureServiceCollectionExtensionsTests
{
    [Fact]
    public void AddFinancialInfrastructure_UnsupportedProvider_ThrowsOnRepositoryResolution()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:Repository:Provider"] = "NotARealProvider",
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        Action act = () => provider.GetRequiredService<IInvestmentRepository>();

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*NotARealProvider*is not supported*");
    }

    [Fact]
    public void AddFinancialInfrastructure_NoProviderConfigured_DefaultsToLocalJson()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        var selection = provider.GetRequiredService<IOptions<InvestmentRepositorySettingsOptions>>().Value.ToSelection();

        selection.Should().Be(new JsonRepositorySelection(JsonRepositoryProvider.LocalJson, TestDataPaths.DataJsonFile, null, null));
        provider.GetRequiredService<IInvestmentRepository>();
    }

    [Fact]
    public void AddFinancialInfrastructure_GoogleDriveProviderWithoutCredentials_FailsNamingTheInvestmentCredentialsKey()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:Repository:Provider"] = "GoogleDriveJson"
        });

        Action act = () => provider.GetRequiredService<IInvestmentRepository>();

        act.Should().Throw<FileNotFoundException>().WithMessage("*Investment:GoogleDrive:CredentialsPath*");
    }

    [Fact]
    public void AddFinancialInfrastructure_FinanceService_IsServedThroughQuoteCache()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        provider.GetRequiredService<IFinanceService>().Should().BeOfType<CachingFinanceService>();
    }

    [Fact]
    public void AddFinancialInfrastructure_InvalidQuoteCacheDuration_ThrowsOnFinanceServiceResolution()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile,
            ["Investment:PriceQuotes:CacheDuration"] = "soon"
        });

        Action act = () => provider.GetRequiredService<IFinanceService>();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Investment:PriceQuotes:CacheDuration*");
    }

    [Fact]
    public void AddFinancialInfrastructure_RegistersOnePriceFetcherPerQuoteSource()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        provider.GetServices<IAssetPriceFetcher>().Select(fetcher => fetcher.GetType()).Should().Equal(
            typeof(CvmQuotaPriceFetcher), typeof(StandardAssetPriceFetcher), typeof(CryptocurrencyAssetPriceFetcher), typeof(BondAssetPriceFetcher));
    }

    public static TheoryData<string, AssetPriceRequestDTO, Type> PriceRequestsAndTheirSource => new()
    {
        { "BR fund with a CNPJ", new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "F", AssetClass = GlobalAssetClass.Fund, CvmFundCnpj = "11222333000181" }, typeof(CvmQuotaPriceFetcher) },
        { "BR fund without a CNPJ", new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "F", AssetClass = GlobalAssetClass.Fund }, typeof(StandardAssetPriceFetcher) },
        { "share", new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "S", AssetClass = GlobalAssetClass.Equity }, typeof(StandardAssetPriceFetcher) },
        { "cryptocurrency", new AssetPriceRequestDTO { Exchange = "", Ticker = "BTC", AssetClass = GlobalAssetClass.Cryptocurrency }, typeof(CryptocurrencyAssetPriceFetcher) },
        { "bond", new AssetPriceRequestDTO { Exchange = "", Ticker = "B", AssetClass = GlobalAssetClass.Bond }, typeof(BondAssetPriceFetcher) },
    };

    [Theory]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-15")]
    [MemberData(nameof(PriceRequestsAndTheirSource))]
    public void AddFinancialInfrastructure_EachRequestIsSupportedByExactlyOneFetcher(string request, AssetPriceRequestDTO priceRequest, Type expected)
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        provider.GetServices<IAssetPriceFetcher>().Where(fetcher => fetcher.Supports(priceRequest))
            .Should().ContainSingle(request).Which.Should().BeOfType(expected);
    }

    [Fact]
    public void AddFinancialInfrastructure_InvalidCvmDuration_ThrowsOnPriceFetcherResolution()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile,
            ["Investment:PriceQuotes:Cvm:RevalidateAfter"] = "later"
        });

        Action act = () => provider.GetServices<IAssetPriceFetcher>().ToList();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Investment:PriceQuotes:Cvm:RevalidateAfter*");
    }

    [Fact]
    public void AddFinancialInfrastructure_RelativeCvmCacheDirectory_ResolvesAgainstTheAppFolder()
    {
        var options = new Financial.Investment.Infrastructure.Configuration.PriceQuoteOptions();
        options.Load(key => key == "Investment:PriceQuotes:Cvm:CacheDirectory" ? "cache/cvm" : null);

        options.CvmStoreSettings().CacheDirectory.Should().Be(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "cache/cvm")));
    }

    [Fact]
    public void AddFinancialInfrastructure_RegistersThePriceServiceTheDividendAndSnapshotSourcesAndTheFundRegisterLookup()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Investment:DataJsonFile"] = TestDataPaths.DataJsonFile
        });

        using var _ = new AssertionScope();
        provider.GetRequiredService<IAssetPriceService>().Should().BeOfType<AssetPriceService>();
        provider.GetRequiredService<IDividendDataSource>().Should().BeOfType<DividendDataSourceAdapter>();
        provider.GetRequiredService<IAssetSnapshotSource>().Should().BeOfType<AssetSnapshotSourceAdapter>();
        provider.GetRequiredService<IFundRegisterLookup>().Should().BeOfType<CvmFundRegisterLookup>()
            .And.BeSameAs(provider.GetRequiredService<IFundRegisterLookup>());
    }

    [Fact]
    public void AddFinancialInfrastructure_OnItsOwn_RegistersTheSystemClock()
    {
        var services = new ServiceCollection();

        services.AddFinancialInfrastructure(new ConfigurationBuilder().Build());

        services.Should().ContainSingle(d => d.ServiceType == typeof(TimeProvider)).Which.ImplementationInstance.Should().BeSameAs(TimeProvider.System);
    }

    private static IServiceProvider BuildServiceProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        // The composition roots always register a tracer via AddObservability (research.md D5);
        // this minimal container mirrors that invariant with the contract's null object.
        services.AddSingleton<Financial.Shared.Abstractions.Observability.ITelemetryTracer>(
            Financial.Shared.Abstractions.Observability.NoOpTelemetryTracer.Instance);
        // The composition roots also always register IJsonStorageFactory before calling
        // AddFinancialInfrastructure (see Program.cs/App.xaml.cs) - this minimal container mirrors
        // that invariant, matching how ShutdownFlushHostedService's own registration moved out to
        // the composition root too (F06/F07/F08 of the shared-domain-structure refactor).
        services.AddSingleton<IJsonStorageFactory, JsonStorageFactory>();
        services.AddSingleton<ISavePermission>(new StubSavePermission());
        services.AddFinancialFxRateInfrastructure(configuration);
        services.AddFinancialInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}
