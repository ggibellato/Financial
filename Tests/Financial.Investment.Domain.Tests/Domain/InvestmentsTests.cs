using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class InvestmentsTests
{
    private const string XpLegalName = "XP INVESTIMENTOS CCTVM S/A";
    private const string XpCnpj = "02332886000104";
    private const string XpMaskedCnpj = "02.332.886/0001-04";

    [Fact]
    public void Create_DefaultsReportingCurrencyToGbp()
    {
        var investments = Investments.Create();

        investments.ReportingCurrency.Should().Be(Currency.GBP);
    }

    [Fact]
    public void Create_DefaultsReportingCurrencyEnabledToTrue()
    {
        var investments = Investments.Create();

        investments.ReportingCurrencyEnabled.Should().BeTrue();
    }

    [Fact]
    public void AddActiveBroker_AddsBrokerToActiveCollection()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("Broker A", "USD");

        investments.AddActiveBroker(broker);

        investments.ActiveBrokers.Should().ContainSingle().Which.Name.Should().Be("Broker A");
        investments.HistoricBrokers.Should().BeEmpty();
    }

    [Fact]
    public void AddHistoricBroker_AddsBrokerToHistoricCollection()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("Broker A", "USD");

        investments.AddHistoricBroker(broker);

        investments.HistoricBrokers.Should().ContainSingle().Which.Name.Should().Be("Broker A");
        investments.ActiveBrokers.Should().BeEmpty();
    }

    [Fact]
    public void FindActiveBroker_ResolvesOnlyWithinItsOwnScope()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        using (new AssertionScope())
        {
            investments.FindActiveBroker("XPI").Should().NotBeNull();
            investments.FindHistoricBroker("XPI").Should().BeNull();
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void GetBroker_OnlyOneScopeHasTheName_ReturnsItWhicheverScopeIsPreferred(bool preferHistoric, bool onlyActive)
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        if (onlyActive)
        {
            investments.AddActiveBroker(broker);
        }
        else
        {
            investments.AddHistoricBroker(broker);
        }

        investments.GetBroker("XPI", preferHistoric).Should().BeSameAs(broker);
    }

    [Fact]
    public void GetBroker_SameNameActiveAndHistoric_ReturnsThePreferredScopesRecord()
    {
        var investments = Investments.Create();
        var activeBroker = Broker.Create("XPI", "BRL");
        investments.AddActiveBroker(activeBroker);
        var historicBroker = Broker.Create("XPI", "BRL");
        investments.AddHistoricBroker(historicBroker);

        using (new AssertionScope())
        {
            investments.GetBroker("XPI", preferHistoric: false).Should().BeSameAs(activeBroker);
            investments.GetBroker("XPI", preferHistoric: true).Should().BeSameAs(historicBroker);
        }
    }

    [Fact]
    public void GetBroker_UnknownBroker_ThrowsKeyNotFoundNamingIt()
    {
        var investments = Investments.Create();

        var act = () => investments.GetBroker("Nope", preferHistoric: false);

        act.Should().Throw<KeyNotFoundException>().WithMessage("Broker \"Nope\" was not found.");
    }

    [Fact]
    public void IsActiveBroker_SameNameActiveAndHistoric_DistinguishesTheRecordsByIdentity()
    {
        var investments = Investments.Create();
        var activeBroker = Broker.Create("XPI", "BRL");
        investments.AddActiveBroker(activeBroker);
        var historicBroker = Broker.Create("XPI", "BRL");
        investments.AddHistoricBroker(historicBroker);

        using (new AssertionScope())
        {
            investments.IsActiveBroker(activeBroker).Should().BeTrue();
            investments.IsActiveBroker(historicBroker).Should().BeFalse();
        }
    }

    [Fact]
    public void ArchiveAsset_BalanceHoldingWithMoneyInvested_Throws()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = TestBalanceFlows.BalanceHolding();
        asset.AddTransaction(TestBalanceFlows.Deposit(new DateTime(2026, 11, 1), 1000m));
        broker.AddPortfolio("Previdência").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var act = () => investments.ArchiveAsset("XPI", "Previdência", asset.Name, "Closed");

        act.Should().Throw<InvestmentRuleViolationException>()
            .WithMessage("\"Grão ARCA\" still has money invested. Only a fully closed asset can be archived into Historic Investments.");
    }

    [Fact]
    public void ArchiveAsset_FullyWithdrawnBalanceHolding_IsArchived()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = TestBalanceFlows.BalanceHolding();
        asset.AddTransaction(TestBalanceFlows.Deposit(new DateTime(2026, 11, 1), 1000m));
        asset.AddTransaction(TestBalanceFlows.Withdrawal(new DateTime(2026, 11, 5), 1100m, balanceBefore: 1100m));
        broker.AddPortfolio("Previdência").AddAsset(asset);
        investments.AddActiveBroker(broker);

        investments.ArchiveAsset("XPI", "Previdência", asset.Name, "Closed");

        investments.FindActiveBroker("XPI")!.FindPortfolio("Previdência")!.Assets.Should().BeEmpty();
    }

    [Fact]
    public void ArchiveAsset_MovesAClosedAssetIntoAnExistingHistoricPortfolio()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        investments.FindHistoricBroker("XPI")!.AddPortfolio("Closed 2024");

        investments.ArchiveAsset("XPI", "Default", "VOD", "Closed 2024");

        using (new AssertionScope())
        {
            investments.FindHistoricBroker("XPI")!.FindPortfolio("Closed 2024")!
                .Assets.Should().ContainSingle().Which.Name.Should().Be("VOD");
            investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.Assets.Should().BeEmpty();
        }
    }

    [Fact]
    public void ArchiveAsset_CarriesTheClosedPositionsRecordWithIt()
    {
        // The history is the whole reason a closed asset is kept; archiving must not disturb it.
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        var asset = investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.FindAsset("VOD")!;
        var realised = asset.RealisedGainLoss;

        investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        var archived = investments.FindHistoricBroker("XPI")!.FindPortfolio("Closed")!.FindAsset("VOD")!;
        using (new AssertionScope())
        {
            archived.Should().BeSameAs(asset);
            archived.Transactions.Count.Should().Be(2);
            archived.Credits.Should().ContainSingle();
            archived.RealisedGainLoss.Should().Be(realised);
            archived.Quantity.Should().Be(0);
        }
    }

    [Fact]
    public void ArchiveAsset_WhenTheBrokerHasNoHistoricRecord_CreatesItWithTheSameNameAndCurrency()
    {
        // FR-043. Verified against the live data: Coinbase trades in Active with nothing closed yet,
        // so archiving its first closed holding is what brings its Historic record into being.
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: false);

        investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        var historic = investments.FindHistoricBroker("XPI");
        using (new AssertionScope())
        {
            historic.Should().NotBeNull();
            historic!.Currency.Should().Be("BRL", "the Historic record is the same real-world broker");
            historic.FindPortfolio("Closed")!.Assets.Should().ContainSingle().Which.Name.Should().Be("VOD");
            investments.HistoricBrokers.Should().ContainSingle();
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-5)]
    public void ArchiveAsset_WhenTheAssetStillHoldsAPosition_IsRefusedAndChangesNothing(int openQuantity)
    {
        // A short position is an open position: the rule is "not zero", not "not positive".
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        var asset = investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.FindAsset("VOD")!;
        asset.AddTransaction(Transaction.Create(
            new DateTime(2024, 4, 1),
            openQuantity > 0 ? Transaction.TransactionType.Buy : Transaction.TransactionType.Sell,
            Math.Abs(openQuantity),
            3m,
            0m));

        var act = () => investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("*fully closed*");
        using (new AssertionScope())
        {
            investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.Assets.Should().ContainSingle();
            investments.FindHistoricBroker("XPI")!.FindPortfolio("Closed").Should().BeNull();
        }
    }

    [Fact]
    public void ArchiveAsset_WhenTheHistoricDestinationAlreadyHoldsThatName_IsRefusedAndChangesNothing()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        investments.FindHistoricBroker("XPI")!.AddPortfolio("Closed")
            .AddAsset(Asset.Create("VOD", "ISIN999", "LSE", "ZZZ"));

        var act = () => investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage("*already holds an asset named*");
        investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.Assets.Should().ContainSingle();
    }

    [Fact]
    public void ArchiveAsset_WhenTheHistoricDestinationHoldsThatNameInAnotherCase_IsRefusedAndChangesNothing()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        investments.FindHistoricBroker("XPI")!.AddPortfolio("Closed")
            .AddAsset(Asset.Create("vod", "ISIN999", "LSE", "ZZZ"));

        var act = () => investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        act.Should().Throw<InvestmentDuplicateNameException>()
            .WithMessage("Portfolio \"Closed\" already holds an asset named \"VOD\".");
        investments.FindActiveBroker("XPI")!.FindPortfolio("Default")!.Assets.Should().ContainSingle();
    }

    [Fact]
    public void ArchiveAsset_IntoAHistoricPortfolioNamedLikeTheSource_IsAllowed()
    {
        // Unlike a move within one broker, the source name is no obstacle across scopes: a Historic
        // "Default" is a perfectly good home for an asset leaving an Active "Default".
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);

        investments.ArchiveAsset("XPI", "Default", "VOD", "Default");

        investments.FindHistoricBroker("XPI")!.FindPortfolio("Default")!
            .Assets.Should().ContainSingle().Which.Name.Should().Be("VOD");
    }

    [Fact]
    public void ArchiveAsset_WhenANewNameDiffersOnlyByCase_IsRefused()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        investments.FindHistoricBroker("XPI")!.AddPortfolio("Closed");

        var act = () => investments.ArchiveAsset("XPI", "Default", "VOD", "CLOSED");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage("*already has a portfolio named*");
    }

    [Fact]
    public void ArchiveAsset_WhenTheActiveBrokerIsUnknown_ThrowsNotFound()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);

        var act = () => investments.ArchiveAsset("Nope", "Default", "VOD", "Closed");

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void ArchiveAsset_WhenTheAssetIsUnknown_ThrowsNotFoundAndCreatesNothing()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: false);

        var act = () => investments.ArchiveAsset("XPI", "Default", "Nope", "Closed");

        act.Should().Throw<KeyNotFoundException>();
        investments.HistoricBrokers.Should().BeEmpty("a refused archive must not leave a broker behind");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ArchiveAsset_WithABlankDestinationName_ThrowsArgumentException(string destination)
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);

        var act = () => investments.ArchiveAsset("XPI", "Default", "VOD", destination);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ArchiveAsset_TrimsANewDestinationName()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);

        investments.ArchiveAsset("XPI", "Default", "VOD", "  Closed 2024  ");

        investments.FindHistoricBroker("XPI")!.FindPortfolio("Closed 2024").Should().NotBeNull();
    }

    [Fact]
    public void CreateActiveBroker_AddsANewActiveBroker()
    {
        var investments = Investments.Create();

        var broker = investments.CreateActiveBroker("XPI", "BRL");

        using (new AssertionScope())
        {
            broker.Name.Should().Be("XPI");
            broker.Currency.Should().Be("BRL");
            investments.ActiveBrokers.Should().ContainSingle().Which.Should().BeSameAs(broker);
        }
    }

    [Theory]
    [InlineData("XPI")]
    [InlineData("xpi")]
    [InlineData("Xpi")]
    public void CreateActiveBroker_DuplicateOfAnActiveBrokerInAnyCase_ThrowsAndAddsNothing(string name)
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var act = () => investments.CreateActiveBroker(name, "GBP");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage($"A broker named \"{name}\" already exists.");
        investments.ActiveBrokers.Should().ContainSingle();
    }

    [Theory]
    [InlineData("XPI")]
    [InlineData("xpi")]
    public void CreateActiveBroker_DuplicateOfAHistoricBrokerInAnyCase_ThrowsAndAddsNothing(string name)
    {
        var investments = Investments.Create();
        investments.AddHistoricBroker(Broker.Create("XPI", "BRL"));

        var act = () => investments.CreateActiveBroker(name, "GBP");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage($"A broker named \"{name}\" already exists.");
        investments.ActiveBrokers.Should().BeEmpty();
    }

    [Fact]
    public void FindActiveBroker_IsStillAnExactNameLookup()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        investments.FindActiveBroker("xpi").Should().BeNull();
    }

    [Fact]
    public void CreateActiveBroker_InGbp_StoresIncludeInTithe()
    {
        var investments = Investments.Create();

        var broker = investments.CreateActiveBroker("Trading 212", "GBP", includeInTithe: true);

        broker.IncludeInTithe.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenameBroker_IncludingEitherRecordOfAGbpTwin_IncludesBothRecords(bool preferHistoric)
    {
        var investments = CreateGbpTwin();

        investments.RenameBroker("Trading 212", "Trading 212", "GBP", null, null, preferHistoric, includeInTithe: true);

        using (new AssertionScope())
        {
            investments.FindActiveBroker("Trading 212")!.IncludeInTithe.Should().BeTrue();
            investments.FindHistoricBroker("Trading 212")!.IncludeInTithe.Should().BeTrue();
        }
    }

    [Fact]
    public void RenameBroker_ExcludingOneRecordOfAnIncludedGbpTwin_ExcludesBothRecords()
    {
        var investments = CreateGbpTwin();
        investments.RenameBroker("Trading 212", "Trading 212", "GBP", null, null, includeInTithe: true);

        investments.RenameBroker("Trading 212", "Trading 212", "GBP", null, null, preferHistoric: true, includeInTithe: false);

        using (new AssertionScope())
        {
            investments.FindActiveBroker("Trading 212")!.IncludeInTithe.Should().BeFalse();
            investments.FindHistoricBroker("Trading 212")!.IncludeInTithe.Should().BeFalse();
        }
    }

    [Fact]
    public void RenameBroker_IncludingABrokerWhoseTwinIsNotGbp_LeavesTheTwinOff()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("Trading 212", "GBP"));
        investments.AddHistoricBroker(Broker.Create("Trading 212", "USD"));

        investments.RenameBroker("Trading 212", "Trading 212", "GBP", null, null, includeInTithe: true);

        using (new AssertionScope())
        {
            investments.FindActiveBroker("Trading 212")!.IncludeInTithe.Should().BeTrue();
            investments.FindHistoricBroker("Trading 212")!.IncludeInTithe.Should().BeFalse();
        }
    }

    [Fact]
    public void RenameBroker_SavingANonGbpRecord_KeepsItsIncludedGbpTwinIncluded()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("Trading 212", "USD"));
        var historic = Broker.Create("Trading 212", "GBP");
        historic.SetIncludeInTithe(true);
        investments.AddHistoricBroker(historic);

        investments.RenameBroker("Trading 212", "Trading 212", "USD", null, null);

        investments.FindHistoricBroker("Trading 212")!.IncludeInTithe.Should().BeTrue();
    }

    [Fact]
    public void ArchiveAsset_OfAnIncludedBrokerWithNoHistoricRecord_CreatesItIncluded()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: false);
        investments.RenameBroker("XPI", "XPI", "GBP", null, null, includeInTithe: true);

        investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        investments.FindHistoricBroker("XPI")!.IncludeInTithe.Should().BeTrue();
    }

    [Fact]
    public void RenameBroker_ChangesNameAndCurrency()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var broker = investments.RenameBroker("XPI", "XP Investimentos", "USD", null, null);

        using (new AssertionScope())
        {
            broker.Name.Should().Be("XP Investimentos");
            broker.Currency.Should().Be("USD");
            investments.FindActiveBroker("XP Investimentos").Should().NotBeNull();
        }
    }

    [Fact]
    public void RenameBroker_KeepingTheSameName_OnlyChangesCurrency()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var broker = investments.RenameBroker("XPI", "XPI", "USD", null, null);

        broker.Currency.Should().Be("USD");
    }

    [Fact]
    public void RenameBroker_ToItsOwnNameInAnotherCase_Renames()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("xpi", "BRL"));

        var broker = investments.RenameBroker("xpi", "XPI", "BRL", null, null);

        broker.Name.Should().Be("XPI");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenameBroker_EitherRecordOfANameSharedByActiveAndHistoric_ToThatNameInAnotherCase_RenamesBothRecords(bool preferHistoric)
    {
        var investments = CreateInvestmentsWithSharedBrokerName(historicCurrency: "USD");

        investments.RenameBroker("XPI", "Xpi", "GBP", null, null, preferHistoric);

        using (new AssertionScope())
        {
            investments.ActiveBrokers.Should().ContainSingle().Which.Should()
                .BeEquivalentTo(new { Name = "Xpi", Currency = preferHistoric ? "BRL" : "GBP" });
            investments.HistoricBrokers.Should().ContainSingle().Which.Should()
                .BeEquivalentTo(new { Name = "Xpi", Currency = preferHistoric ? "GBP" : "USD" });
        }
    }

    [Fact]
    public void RenameBroker_OneRecordOfANameSharedByActiveAndHistoric_ToADifferentName_LeavesTheOtherRecord()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();

        investments.RenameBroker("XPI", "Clear", "BRL", null, null);

        using (new AssertionScope())
        {
            investments.ActiveBrokers.Should().ContainSingle().Which.Name.Should().Be("Clear");
            investments.HistoricBrokers.Should().ContainSingle().Which.Name.Should().Be("XPI");
        }
    }

    [Fact]
    public void ArchiveAsset_AfterACaseOnlyRenameOfABrokerWithAHistoricRecord_ReusesThatHistoricRecord()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: true);
        investments.RenameBroker("XPI", "Xpi", "BRL", null, null);

        investments.ArchiveAsset("Xpi", "Default", "VOD", "Closed");

        using (new AssertionScope())
        {
            investments.HistoricBrokers.Should().ContainSingle();
            investments.FindHistoricBroker("Xpi")!.FindPortfolio("Closed")!
                .Assets.Should().ContainSingle().Which.Name.Should().Be("VOD");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenameBroker_KeepingTheName_SetsTheLegalIdentityOnTheSameNamedTwin(bool preferHistoric)
    {
        var investments = CreateInvestmentsWithSharedBrokerName();

        investments.RenameBroker("XPI", "XPI", "BRL", XpLegalName, XpMaskedCnpj, preferHistoric);

        using (new AssertionScope())
        {
            investments.ActiveBrokers.Should().ContainSingle().Which.Should()
                .BeEquivalentTo(new { LegalName = XpLegalName, Cnpj = XpCnpj });
            investments.HistoricBrokers.Should().ContainSingle().Which.Should()
                .BeEquivalentTo(new { LegalName = XpLegalName, Cnpj = XpCnpj });
        }
    }

    [Fact]
    public void RenameBroker_ToADifferentName_LeavesTheOtherRecordsLegalIdentity()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();
        investments.HistoricBrokers.Single().SetLegalIdentity("OLD NAME", XpCnpj);

        investments.RenameBroker("XPI", "Clear", "BRL", XpLegalName, null);

        investments.HistoricBrokers.Single().Should().BeEquivalentTo(new { Name = "XPI", LegalName = "OLD NAME", Cnpj = XpCnpj });
    }

    [Fact]
    public void RenameBroker_WithANonBrlTwin_SetsNeitherOnTheTwin()
    {
        var investments = CreateInvestmentsWithSharedBrokerName(historicCurrency: "GBP");

        investments.RenameBroker("XPI", "XPI", "BRL", XpLegalName, XpCnpj);

        investments.HistoricBrokers.Single().Should().BeEquivalentTo(new { LegalName = (string?)null, Cnpj = (string?)null });
    }

    [Fact]
    public void RenameBroker_ToANonBrlCurrency_LeavesTheTwinsLegalIdentity()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();
        investments.HistoricBrokers.Single().SetLegalIdentity(XpLegalName, XpCnpj);

        investments.RenameBroker("XPI", "XPI", "USD", null, null);

        investments.HistoricBrokers.Single().Should().BeEquivalentTo(new { LegalName = XpLegalName, Cnpj = XpCnpj });
    }

    [Fact]
    public void RenameBroker_WithAnInvalidCnpj_ThrowsAndChangesNothing()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();

        var act = () => investments.RenameBroker("XPI", "Clear", "USD", XpLegalName, "02.332.886/0001-05");

        act.Should().Throw<ArgumentException>().WithMessage("Enter a valid 14-digit CNPJ.");
        investments.ActiveBrokers.Single().Should().BeEquivalentTo(new { Name = "XPI", Currency = "BRL", LegalName = (string?)null });
    }

    [Fact]
    public void CreateActiveBroker_WithTheLegalIdentity_StoresIt()
    {
        var investments = Investments.Create();

        var broker = investments.CreateActiveBroker("XPI", "BRL", XpLegalName, XpMaskedCnpj);

        broker.Should().BeEquivalentTo(new { LegalName = XpLegalName, Cnpj = XpCnpj });
    }

    [Fact]
    public void CreateActiveBroker_WithAnInvalidCnpj_ThrowsAndAddsNoBroker()
    {
        var investments = Investments.Create();

        var act = () => investments.CreateActiveBroker("XPI", "BRL", XpLegalName, "02.332.886/0001-05");

        act.Should().Throw<ArgumentException>().WithMessage("Enter a valid 14-digit CNPJ.");
        investments.ActiveBrokers.Should().BeEmpty();
    }

    [Fact]
    public void ArchiveAsset_CreatingTheHistoricBroker_CopiesTheLegalIdentity()
    {
        var investments = CreateInvestmentsWithClosedAsset(withHistoricCounterpart: false);
        investments.ActiveBrokers.Single().SetLegalIdentity(XpLegalName, XpCnpj);

        investments.ArchiveAsset("XPI", "Default", "VOD", "Closed");

        investments.HistoricBrokers.Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new { Name = "XPI", LegalName = XpLegalName, Cnpj = XpCnpj });
    }

    [Fact]
    public void RenameBroker_ToACaseVariantOfANameSharedByActiveAndHistoric_Throws()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();
        investments.AddActiveBroker(Broker.Create("Avenue", "USD"));

        var act = () => investments.RenameBroker("Avenue", "xpi", "USD", null, null);

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage("A broker named \"xpi\" already exists.");
        investments.FindActiveBroker("Avenue").Should().NotBeNull();
    }

    [Fact]
    public void CreateActiveBroker_ACaseVariantOfANameSharedByActiveAndHistoric_ThrowsAndAddsNothing()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();

        var act = () => investments.CreateActiveBroker("Xpi", "BRL");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage("A broker named \"Xpi\" already exists.");
        investments.ActiveBrokers.Should().ContainSingle();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenameBroker_EitherRecordOfANameSharedByActiveAndHistoric_ToAnotherBrokersNameInAnotherCase_Throws(bool preferHistoric)
    {
        var investments = CreateInvestmentsWithSharedBrokerName();
        investments.AddActiveBroker(Broker.Create("Avenue", "USD"));

        var act = () => investments.RenameBroker("XPI", "avenue", "BRL", null, null, preferHistoric);

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage("A broker named \"avenue\" already exists.");
    }

    [Theory]
    [InlineData("Avenue")]
    [InlineData("avenue")]
    [InlineData("AVENUE")]
    public void RenameBroker_ToAnotherExistingBrokersNameInAnyCase_ThrowsAndChangesNothing(string newName)
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));
        investments.AddActiveBroker(Broker.Create("Avenue", "USD"));

        var act = () => investments.RenameBroker("XPI", newName, "BRL", null, null);

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage($"A broker named \"{newName}\" already exists.");
        investments.FindActiveBroker("XPI").Should().NotBeNull();
    }

    [Fact]
    public void RenameBroker_UnknownBroker_ThrowsKeyNotFound()
    {
        var investments = Investments.Create();

        var act = () => investments.RenameBroker("Nope", "New Name", "BRL", null, null);

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void RenameBroker_SameNameActiveAndHistoric_DefaultsToRenamingTheActiveOne()
    {
        var investments = Investments.Create();
        var activeBroker = Broker.Create("XPI", "BRL");
        investments.AddActiveBroker(activeBroker);
        var historicBroker = Broker.Create("XPI", "BRL");
        investments.AddHistoricBroker(historicBroker);

        var renamed = investments.RenameBroker("XPI", "XP Investimentos", "USD", null, null);

        using (new AssertionScope())
        {
            renamed.Should().BeSameAs(activeBroker);
            activeBroker.Name.Should().Be("XP Investimentos");
            historicBroker.Name.Should().Be("XPI");
        }
    }

    [Fact]
    public void RenameBroker_SameNameActiveAndHistoric_PreferHistoricRenamesTheHistoricOne()
    {
        var investments = Investments.Create();
        var activeBroker = Broker.Create("XPI", "BRL");
        investments.AddActiveBroker(activeBroker);
        var historicBroker = Broker.Create("XPI", "BRL");
        investments.AddHistoricBroker(historicBroker);

        var renamed = investments.RenameBroker("XPI", "XP Investimentos (old)", "USD", null, null, preferHistoric: true);

        using (new AssertionScope())
        {
            renamed.Should().BeSameAs(historicBroker);
            historicBroker.Name.Should().Be("XP Investimentos (old)");
            activeBroker.Name.Should().Be("XPI");
        }
    }

    [Fact]
    public void DeleteBroker_ActiveAndEmpty_MovesItToHistoric()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        investments.DeleteBroker("XPI");

        using (new AssertionScope())
        {
            investments.FindActiveBroker("XPI").Should().BeNull();
            investments.FindHistoricBroker("XPI").Should().NotBeNull();
        }
    }

    [Fact]
    public void DeleteBroker_ActiveAndEmptyWithAnExistingHistoricNamesake_RemovesFromActiveWithoutDuplicating()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));
        var existingHistoric = Broker.Create("XPI", "BRL");
        investments.AddHistoricBroker(existingHistoric);

        investments.DeleteBroker("XPI");

        using (new AssertionScope())
        {
            investments.FindActiveBroker("XPI").Should().BeNull();
            investments.HistoricBrokers.Should().ContainSingle().Which.Should().BeSameAs(existingHistoric);
        }
    }

    [Fact]
    public void DeleteBroker_HistoricAndEmpty_RemovesItPermanently()
    {
        var investments = Investments.Create();
        investments.AddHistoricBroker(Broker.Create("XPI", "BRL"));

        investments.DeleteBroker("XPI");

        investments.FindHistoricBroker("XPI").Should().BeNull();
    }

    [Fact]
    public void DeleteBroker_WithPortfolios_ThrowsAndChangesNothing()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Default");
        investments.AddActiveBroker(broker);

        var act = () => investments.DeleteBroker("XPI");

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("*still has portfolios*");
        investments.FindActiveBroker("XPI").Should().NotBeNull();
    }

    [Fact]
    public void DeleteBroker_UnknownBroker_ThrowsKeyNotFound()
    {
        var investments = Investments.Create();

        var act = () => investments.DeleteBroker("Nope");

        act.Should().Throw<KeyNotFoundException>();
    }

    /// <summary>
    /// Active XPI holding "VOD", bought then fully sold with a dividend along the way: closed, but
    /// with a record worth keeping.
    /// </summary>
    private static Investments CreateInvestmentsWithSharedBrokerName(string historicCurrency = "BRL")
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));
        investments.AddHistoricBroker(Broker.Create("XPI", historicCurrency));
        return investments;
    }

    private static Investments CreateGbpTwin()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("Trading 212", "GBP"));
        investments.AddHistoricBroker(Broker.Create("Trading 212", "GBP"));
        return investments;
    }

    private static Investments CreateInvestmentsWithClosedAsset(bool withHistoricCounterpart)
    {
        var investments = Investments.Create();

        var active = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("VOD", "ISIN123", "LSE", "VOD");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 3, 1), Transaction.TransactionType.Sell, 10m, 7m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2024, 2, 1), Credit.CreditType.Dividend, 4m));
        active.AddPortfolio("Default").AddAsset(asset);
        investments.AddActiveBroker(active);

        if (withHistoricCounterpart)
        {
            investments.AddHistoricBroker(Broker.Create("XPI", "BRL"));
        }

        return investments;
    }

    [Fact]
    public void IsActiveBroker_AnyOfSeveralActiveBrokers_IsTrue()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));
        var second = Broker.Create("Trading212", "GBP");
        investments.AddActiveBroker(second);

        investments.IsActiveBroker(second).Should().BeTrue();
    }

    [Fact]
    public void DeleteBroker_HistoricWithPortfolios_ThrowsAndKeepsIt()
    {
        var investments = Investments.Create();
        var historicBroker = Broker.Create("XPI", "BRL");
        historicBroker.AddPortfolio("Default");
        investments.AddHistoricBroker(historicBroker);

        var act = () => investments.DeleteBroker("XPI");

        act.Should().Throw<InvestmentRuleViolationException>();
        investments.HistoricBrokers.Should().ContainSingle();
    }
}
