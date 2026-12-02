using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetAdminServiceTests
{
    private readonly StubInvestmentRepository _repository = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<AssetAdminService> _logger = new();

    [Fact]
    public void GetAssets_ReturnsAcrossActiveAndHistoricBrokers()
    {
        _repository.Investments = Investments.Create();
        var active = Broker.Create("XPI", "BRL");
        active.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN123", "NYSE", "AAA"));
        _repository.Investments.AddActiveBroker(active);
        var historic = Broker.Create("Avenue", "USD");
        historic.CreatePortfolio("Old").RegisterAsset(Asset.Create("BBBB", "ISIN456", "NYSE", "BBB"));
        _repository.Investments.AddHistoricBroker(historic);

        var result = CreateService().GetAssets();

        using (new AssertionScope())
        {
            result.Should().HaveCount(2);
            result.Should().ContainSingle(a => a.Name == "AAAA" && a.BrokerStatus == "Active");
            result.Should().ContainSingle(a => a.Name == "BBBB" && a.BrokerStatus == "Historic");
            _tracer.ShouldHaveSucceededSpan("Investment.AssetAdminService.GetAssets");
        }
    }

    [Fact]
    public void GetAssets_BalanceHoldingWithMoneyInvested_ReportsAnOpenPositionWithZeroQuantity()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var funded = TestBalanceFlows.BalanceHolding();
        funded.AddTransaction(TestBalanceFlows.Deposit(new DateTime(2026, 11, 1), 1000m));
        broker.CreatePortfolio("Previdencia").AddAsset(funded);
        _repository.Investments.AddActiveBroker(broker);

        var result = CreateService().GetAssets().Single();

        using (new AssertionScope())
        {
            result.Quantity.Should().Be(0);
            result.PositionType.Should().Be(PositionType.Long);
        }
    }

    [Fact]
    public void GetAssets_AssetWithNoRecords_ReportsAFlatPosition()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN123", "NYSE", "AAA"));
        _repository.Investments.AddActiveBroker(broker);

        CreateService().GetAssets().Single().PositionType.Should().Be(PositionType.Flat);
    }

    [Fact]
    public async Task CreateAssetAsync_ValidRequest_AddsAssetWithZeroQuantityAndPersistsOnce()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA",
            ISIN = "US0378331005",
            Ticker = "AAA"
        });

        using (new AssertionScope())
        {
            result.Name.Should().Be("AAAA");
            result.Quantity.Should().Be(0);
            _repository.Investments!.FindActiveBroker("XPI")!.FindPortfolio("Default")!.FindAsset("AAAA").Should().NotBeNull();
            _repository.WriteCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("Investment.AssetAdminService.CreateAsset");
        }
    }

    [Fact]
    public async Task CreateAssetAsync_BrokerIsHistoricNotActive_ThrowsNotFoundAndWritesNothing()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.CreatePortfolio("Default");
        _repository.Investments.AddHistoricBroker(broker);

        var act = async () => await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA"
        });

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateAssetAsync_DuplicateNameInPortfolio_ThrowsDuplicateNameAndWritesNothing()
    {
        SeedBrokerWithAsset("AAAA");

        var act = async () => await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA"
        });

        await act.Should().ThrowAsync<InvestmentDuplicateNameException>();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateAssetAsync_InvalidIsinFormat_ThrowsArgumentExceptionAndWritesNothing()
    {
        SeedBrokerWithAsset(null);

        var act = async () => await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA",
            ISIN = "NOT-AN-ISIN"
        });

        await act.Should().ThrowAsync<ArgumentException>();
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetAdminService.CreateAsset");
    }

    [Fact]
    public async Task CreateAssetAsync_ClassLeftUnset_AutoResolvesFromCountryAndLocalTypeCode()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA",
            Country = CountryCode.BR,
            LocalTypeCode = "FII"
        });

        result.Class.Should().Be(GlobalAssetClass.RealEstate);
    }

    [Fact]
    public async Task CreateAssetAsync_ValuationMethodAndIncomePolicyLeftUnset_DefaultToUnspecifiedAndUnknown()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA"
        });

        using (new AssertionScope())
        {
            result.ValuationMethod.Should().Be(ValuationMethod.Unspecified);
            result.IncomePolicy.Should().Be(IncomePolicy.Unknown);
        }
    }

    [Fact]
    public async Task CreateAssetAsync_ValuationMethodAndIncomePolicySet_ArePersisted()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA",
            ValuationMethod = ValuationMethod.ProviderValue,
            IncomePolicy = IncomePolicy.Distributing
        });

        using (new AssertionScope())
        {
            result.ValuationMethod.Should().Be(ValuationMethod.ProviderValue);
            result.IncomePolicy.Should().Be(IncomePolicy.Distributing);
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_ValuationMethodAndIncomePolicyLeftUnset_PreservesExistingValues()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA", "ISIN123", "NYSE", "AAA");
        asset.SetValuationMethod(ValuationMethod.Manual);
        asset.SetIncomePolicy(IncomePolicy.Accumulating);
        broker.CreatePortfolio("Default").RegisterAsset(asset);
        _repository.Investments.AddActiveBroker(broker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAA"
        });

        using (new AssertionScope())
        {
            result.ValuationMethod.Should().Be(ValuationMethod.Manual);
            result.IncomePolicy.Should().Be(IncomePolicy.Accumulating);
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_ValuationMethodAndIncomePolicySetExplicitly_Override()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA", "ISIN123", "NYSE", "AAA");
        asset.SetValuationMethod(ValuationMethod.Manual);
        broker.CreatePortfolio("Default").RegisterAsset(asset);
        _repository.Investments.AddActiveBroker(broker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAA",
            ValuationMethod = ValuationMethod.BondQuote,
            IncomePolicy = IncomePolicy.Distributing
        });

        using (new AssertionScope())
        {
            result.ValuationMethod.Should().Be(ValuationMethod.BondQuote);
            result.IncomePolicy.Should().Be(IncomePolicy.Distributing);
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_ValidRequest_UpdatesIdentityAndPersistsOnce()
    {
        SeedBrokerWithAsset("AAAA");

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAB",
            ISIN = "GB0002374006",
            Exchange = "LSE",
            Ticker = "ZZZ",
            Country = CountryCode.UK,
            Class = GlobalAssetClass.Equity
        });

        using (new AssertionScope())
        {
            result.Name.Should().Be("AAAB");
            result.ISIN.Should().Be("GB0002374006");
            _repository.WriteCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("Investment.AssetAdminService.UpdateAsset");
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_ClassLeftUnset_ReDerivesFromCorrectedCountryAndLocalTypeCode()
    {
        // FR-072: correcting an unclassified holding's country and local type code must re-derive
        // its class, the same way creation already does - today, editing kept whatever class the
        // form submitted, leaving a "corrected" holding still Unknown with no indication why.
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN123", "", ""));
        _repository.Investments.AddActiveBroker(broker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAA",
            Country = CountryCode.BR,
            LocalTypeCode = "FII"
        });

        result.Class.Should().Be(GlobalAssetClass.RealEstate);
    }

    [Fact]
    public async Task UpdateAssetAsync_ClassSetExplicitly_OverridesDerivation()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN123", "", ""));
        _repository.Investments.AddActiveBroker(broker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAA",
            Country = CountryCode.BR,
            LocalTypeCode = "FII",
            Class = GlobalAssetClass.Cryptocurrency
        });

        result.Class.Should().Be(GlobalAssetClass.Cryptocurrency);
    }

    [Fact]
    public async Task UpdateAssetAsync_AssetMissing_ThrowsNotFoundAndWritesNothing()
    {
        SeedBrokerWithAsset(null);

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "Missing", new AssetAdminUpdateDTO { Name = "Missing" });

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("Investment.AssetAdminService.UpdateAsset");
    }

    [Fact]
    public async Task UpdateAssetAsync_HistoricAssetUnderBrokerThatIsAlsoActive_ScopeHistoric_UpdatesTheHistoricAsset()
    {
        // Regression: the same broker name can have both an Active and a Historic record (an
        // archived asset creates the Historic one alongside the still-trading Active one). Without
        // an explicit scope, resolving the broker defaulted to Active-first and threw "not found"
        // for an asset that only exists under the Historic record.
        _repository.Investments = Investments.Create();
        var activeBroker = Broker.Create("XPI", "BRL");
        activeBroker.CreatePortfolio("Default").RegisterAsset(Asset.Create("STILL-TRADING", "ISIN123", "NYSE", "AAA"));
        _repository.Investments.AddActiveBroker(activeBroker);

        var historicBroker = Broker.Create("XPI", "BRL");
        historicBroker.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN456", "NYSE", "BBB"));
        _repository.Investments.AddHistoricBroker(historicBroker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO
        {
            Name = "AAAB",
        }, InvestmentScope.Historic);

        using (new AssertionScope())
        {
            result.Name.Should().Be("AAAB");
            result.BrokerStatus.Should().Be("Historic");
            historicBroker.FindPortfolio("Default")!.FindAsset("AAAB").Should().NotBeNull();
            activeBroker.FindPortfolio("Default")!.FindAsset("STILL-TRADING").Should().NotBeNull();
        }
    }

    [Fact]
    public async Task CreateAssetAsync_ActiveBrokerWithoutThePortfolio_ThrowsNotFoundAndWritesNothing()
    {
        _repository.Investments = Investments.Create();
        _repository.Investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var act = async () => await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Missing",
            Name = "AAAA"
        });

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*Portfolio*Missing*");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Theory]
    [InlineData(InvestmentScope.Historic, false, "Active")]
    [InlineData(InvestmentScope.Active, true, "Historic")]
    public async Task UpdateAssetAsync_BrokerExistsOnlyInTheOtherScope_UpdatesTheAssetThere(InvestmentScope scope, bool brokerIsHistoric, string expectedStatus)
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.CreatePortfolio("Default").RegisterAsset(Asset.Create("AAAA", "ISIN123", "NYSE", "AAA"));
        if (brokerIsHistoric)
        {
            _repository.Investments.AddHistoricBroker(broker);
        }
        else
        {
            _repository.Investments.AddActiveBroker(broker);
        }

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO { Name = "AAAB" }, scope);

        using (new AssertionScope())
        {
            result.Name.Should().Be("AAAB");
            result.BrokerStatus.Should().Be(expectedStatus);
        }
    }
    [Theory]
    [InlineData(InvestmentScope.Active)]
    [InlineData(InvestmentScope.Historic)]
    public async Task UpdateAssetAsync_UnknownBroker_ThrowsNotFoundAndWritesNothing(InvestmentScope scope)
    {
        _repository.Investments = Investments.Create();

        var act = async () => await CreateService().UpdateAssetAsync("Nobody", "Default", "AAAA", new AssetAdminUpdateDTO { Name = "AAAA" }, scope);

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*Broker*Nobody*");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateAssetAsync_BrokerWithoutThePortfolio_ThrowsNotFoundAndWritesNothing()
    {
        _repository.Investments = Investments.Create();
        _repository.Investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Missing", "AAAA", new AssetAdminUpdateDTO { Name = "AAAA" });

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*Portfolio*Missing*");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public void GetAssets_WhenRepositoryThrows_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetInvestments = new InvalidOperationException("simulated failure");

        var act = () => CreateService().GetAssets();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.AssetAdminService.GetAssets");
    }

    [Fact]
    public async Task CreateAssetAsync_ClassSetExplicitly_OverridesDerivation()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA",
            Country = CountryCode.BR,
            LocalTypeCode = "FII",
            Class = GlobalAssetClass.Cryptocurrency
        });

        result.Class.Should().Be(GlobalAssetClass.Cryptocurrency);
    }

    [Fact]
    public async Task UpdateAssetAsync_BlankCurrentName_ThrowsAndWritesNothing()
    {
        SeedBrokerWithAsset("AAAA");

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "  ", new AssetAdminUpdateDTO { Name = "AAAA" });

        await act.Should().ThrowAsync<ArgumentException>();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateAssetAsync_InvalidIsinFormat_ThrowsAndWritesNothing()
    {
        SeedBrokerWithAsset("AAAA");

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO { Name = "AAAA", ISIN = "NOT-AN-ISIN" });

        await act.Should().ThrowAsync<ArgumentException>();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateAssetAsync_SegmentAndPickSourceSet_ArePersisted()
    {
        SeedBrokerWithAsset(null);

        var result = await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA11",
            Class = GlobalAssetClass.RealEstate,
            Segment = " Logistics ",
            PickSource = "MyChoice"
        });

        using (new AssertionScope())
        {
            result.Segment.Should().Be("Logistics");
            result.PickSource.Should().Be(PickSource.MyChoice);
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_SegmentAndPickSourceLeftEmpty_ClearsBoth()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA11", "ISIN123", "BVMF", "AAAA11", CountryCode.BR, "", GlobalAssetClass.RealEstate);
        asset.SetSegment("Logistics");
        asset.SetPickSource(PickSource.Recommended);
        broker.CreatePortfolio("Default").RegisterAsset(asset);
        _repository.Investments.AddActiveBroker(broker);

        var result = await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA11", new AssetAdminUpdateDTO
        {
            Name = "AAAA11",
            Class = GlobalAssetClass.RealEstate,
            Segment = "   "
        });

        using (new AssertionScope())
        {
            result.Segment.Should().BeNull();
            result.PickSource.Should().BeNull();
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_UnknownPickSource_ThrowsWithTheAllowedValuesAndWritesNothing()
    {
        SeedBrokerWithAsset("AAAA");

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", new AssetAdminUpdateDTO { Name = "AAAA", PickSource = "Friend" });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Pick source must be Recommended or MyChoice.");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateAssetAsync_SegmentLongerThanForty_ThrowsAndWritesNothing()
    {
        SeedBrokerWithAsset(null);

        var act = async () => await CreateService().CreateAssetAsync(new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "AAAA11",
            Class = GlobalAssetClass.RealEstate,
            Segment = new string('a', 41)
        });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Segment must be 40 characters or fewer.");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-08")]
    public void GetAssets_MapsBothCnpjs()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA11", "ISIN123", "BVMF", "AAAA11", CountryCode.BR, "", GlobalAssetClass.RealEstate);
        asset.SetCnpj("11222333000181");
        asset.SetAdministratorCnpj("11444777000161");
        broker.CreatePortfolio("Default").RegisterAsset(asset);
        _repository.Investments.AddActiveBroker(broker);

        var result = CreateService().GetAssets().Single();

        using (new AssertionScope())
        {
            result.Cnpj.Should().Be("11222333000181");
            result.AdministratorCnpj.Should().Be("11444777000161");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateAssetAsync_InvalidCnpj_ThrowsAndWritesNothing(bool administrator)
    {
        SeedBrokerWithAsset("AAAA");
        var request = new AssetAdminUpdateDTO
        {
            Name = "AAAA",
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Fund,
            Cnpj = administrator ? null : "11222333000182",
            AdministratorCnpj = administrator ? "11444777000162" : null
        };

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Enter a valid 14-digit CNPJ.");
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.AssetAdminService.UpdateAsset");
    }

    [Fact]
    public void GetAssets_MapsTrackingFlags()
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var portfolio = broker.CreatePortfolio("Default");
        var balance = Asset.Create("PREV", "", "", "PREV");
        balance.SetValuationMethod(ValuationMethod.ProviderValue);
        var quantity = Asset.Create("AAAA", "ISIN123", "NYSE", "AAA");
        quantity.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        portfolio.RegisterAsset(balance);
        portfolio.RegisterAsset(quantity);
        _repository.Investments.AddActiveBroker(broker);

        var result = CreateService().GetAssets().ToDictionary(a => a.Name);

        using (new AssertionScope())
        {
            result["PREV"].IsTrackedByBalance.Should().BeTrue();
            result["PREV"].HasRecords.Should().BeFalse();
            result["AAAA"].IsTrackedByBalance.Should().BeFalse();
            result["AAAA"].HasRecords.Should().BeTrue();
        }
    }

    [Fact]
    public async Task UpdateAssetAsync_ModeChangeWithHistory_ThrowsAndWritesNothing()
    {
        SeedBrokerWithAsset("AAAA");
        _repository.Investments!.GetBroker("XPI", preferHistoric: false).GetPortfolio("Default").FindAsset("AAAA")!
            .AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        var request = new AssetAdminUpdateDTO { Name = "AAAA", ValuationMethod = ValuationMethod.ProviderValue };

        var act = async () => await CreateService().UpdateAssetAsync("XPI", "Default", "AAAA", request);

        await act.Should().ThrowAsync<InvestmentRuleViolationException>().WithMessage(Asset.TrackingModeLockedMessage);
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<InvestmentRuleViolationException>("Investment.AssetAdminService.UpdateAsset");
    }

    private void SeedBrokerWithAsset(string? assetName)
    {
        _repository.Investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var portfolio = broker.CreatePortfolio("Default");
        if (assetName is not null)
        {
            portfolio.RegisterAsset(Asset.Create(assetName, "ISIN123", "NYSE", "AAA"));
        }

        _repository.Investments.AddActiveBroker(broker);
    }

    private AssetAdminService CreateService() => new(_repository, _tracer, _logger);
}
