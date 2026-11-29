using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class InvestmentsTests
{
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
    public void RenameBroker_ChangesNameAndCurrency()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("XPI", "BRL"));

        var broker = investments.RenameBroker("XPI", "XP Investimentos", "USD");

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

        var broker = investments.RenameBroker("XPI", "XPI", "USD");

        broker.Currency.Should().Be("USD");
    }

    [Fact]
    public void RenameBroker_ToItsOwnNameInAnotherCase_Renames()
    {
        var investments = Investments.Create();
        investments.AddActiveBroker(Broker.Create("xpi", "BRL"));

        var broker = investments.RenameBroker("xpi", "XPI", "BRL");

        broker.Name.Should().Be("XPI");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenameBroker_EitherRecordOfANameSharedByActiveAndHistoric_ToThatNameInAnotherCase_RenamesBothRecords(bool preferHistoric)
    {
        var investments = CreateInvestmentsWithSharedBrokerName(historicCurrency: "USD");

        investments.RenameBroker("XPI", "Xpi", "GBP", preferHistoric);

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

        investments.RenameBroker("XPI", "Clear", "BRL");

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
        investments.RenameBroker("XPI", "Xpi", "BRL");

        investments.ArchiveAsset("Xpi", "Default", "VOD", "Closed");

        using (new AssertionScope())
        {
            investments.HistoricBrokers.Should().ContainSingle();
            investments.FindHistoricBroker("Xpi")!.FindPortfolio("Closed")!
                .Assets.Should().ContainSingle().Which.Name.Should().Be("VOD");
        }
    }

    [Fact]
    public void RenameBroker_ToACaseVariantOfANameSharedByActiveAndHistoric_Throws()
    {
        var investments = CreateInvestmentsWithSharedBrokerName();
        investments.AddActiveBroker(Broker.Create("Avenue", "USD"));

        var act = () => investments.RenameBroker("Avenue", "xpi", "USD");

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

        var act = () => investments.RenameBroker("XPI", "avenue", "BRL", preferHistoric);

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

        var act = () => investments.RenameBroker("XPI", newName, "BRL");

        act.Should().Throw<InvestmentDuplicateNameException>().WithMessage($"A broker named \"{newName}\" already exists.");
        investments.FindActiveBroker("XPI").Should().NotBeNull();
    }

    [Fact]
    public void RenameBroker_UnknownBroker_ThrowsKeyNotFound()
    {
        var investments = Investments.Create();

        var act = () => investments.RenameBroker("Nope", "New Name", "BRL");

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

        var renamed = investments.RenameBroker("XPI", "XP Investimentos", "USD");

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

        var renamed = investments.RenameBroker("XPI", "XP Investimentos (old)", "USD", preferHistoric: true);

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

    [Fact]
    public void CreateTaxRule_AddsToTaxRulesAndReturnsIt()
    {
        var investments = Investments.Create();

        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend", "desc", new DateOnly(2026, 1, 1), null);

        investments.TaxRules.Should().ContainSingle().Which.Should().BeSameAs(rule);
    }

    [Fact]
    public void CreateTaxRule_OverlappingRangeForSameJurisdictionAndCategory_ThrowsAndAddsNothing()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "First rule", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        var act = () => investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Second rule", "desc",
            new DateOnly(2026, 6, 1), null);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("*First rule*");
        investments.TaxRules.Should().ContainSingle();
    }

    [Fact]
    public void CreateTaxRule_SameRangeButDifferentJurisdiction_Succeeds()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR rule", "desc", new DateOnly(2026, 1, 1), null);

        investments.CreateTaxRule(
            Jurisdiction.UK, EventCategory.Dividend, "UK rule", "desc", new DateOnly(2026, 1, 1), null);

        investments.TaxRules.Should().HaveCount(2);
    }

    [Fact]
    public void CreateTaxRule_SameRangeButDifferentCategory_Succeeds()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Dividend rule", "desc", new DateOnly(2026, 1, 1), null);

        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Interest, "Interest rule", "desc", new DateOnly(2026, 1, 1), null);

        investments.TaxRules.Should().HaveCount(2);
    }

    [Fact]
    public void CreateTaxRule_AdjacentNonOverlappingRange_Succeeds()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "First rule", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Second rule", "desc",
            new DateOnly(2027, 1, 1), null);

        investments.TaxRules.Should().HaveCount(2);
    }

    [Fact]
    public void UpdateTaxRule_ChangesLabelAndRange()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Original", "desc", new DateOnly(2026, 1, 1), null);

        var updated = investments.UpdateTaxRule(
            rule.Id, "Updated", "desc2", new DateOnly(2026, 6, 1), new DateOnly(2027, 1, 1));

        using (new AssertionScope())
        {
            updated.Should().BeSameAs(rule);
            updated.Label.Should().Be("Updated");
            updated.EffectiveFrom.Should().Be(new DateOnly(2026, 6, 1));
        }
    }

    [Fact]
    public void UpdateTaxRule_ExcludesItselfFromItsOwnOverlapCheck()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Original", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        var act = () => investments.UpdateTaxRule(
            rule.Id, "Original", "desc", new DateOnly(2026, 3, 1), new DateOnly(2026, 9, 1));

        act.Should().NotThrow();
    }

    [Fact]
    public void UpdateTaxRule_OverlappingADifferentRule_ThrowsAndLeavesBothUnchanged()
    {
        var investments = Investments.Create();
        var first = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "First", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));
        var second = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Second", "desc",
            new DateOnly(2027, 1, 1), null);

        var act = () => investments.UpdateTaxRule(
            second.Id, "Second", "desc", new DateOnly(2026, 6, 1), null);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("*First*");
        using (new AssertionScope())
        {
            first.EffectiveFrom.Should().Be(new DateOnly(2026, 1, 1));
            second.EffectiveFrom.Should().Be(new DateOnly(2027, 1, 1));
        }
    }

    [Fact]
    public void UpdateTaxRule_UnknownId_ThrowsKeyNotFound()
    {
        var investments = Investments.Create();

        var act = () => investments.UpdateTaxRule(Guid.NewGuid(), "Label", "desc", new DateOnly(2026, 1, 1), null);

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void DeleteTaxRule_RemovesIt()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Original", "desc", new DateOnly(2026, 1, 1), null);

        investments.DeleteTaxRule(rule.Id);

        investments.TaxRules.Should().BeEmpty();
    }

    [Fact]
    public void DeleteTaxRule_UnknownId_ThrowsKeyNotFound()
    {
        var investments = Investments.Create();

        var act = () => investments.DeleteTaxRule(Guid.NewGuid());

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    [Trait("AC", "P51-F01-tax-rules-05")]
    public void DeleteTaxRule_NoDependentClassification_Succeeds()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend", "desc", new DateOnly(2026, 1, 1), null);

        investments.DeleteTaxRule(rule.Id);

        investments.TaxRules.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P51-F01-tax-rules-05")]
    public void DeleteTaxRule_ActiveFinalClassificationDependsOnIt_ThrowsAndRemovesNothing()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend", "desc", new DateOnly(2026, 1, 1), null);
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        asset.AppendTaxClassification(TaxClassification.CreateForCredit(
            Guid.NewGuid(), Jurisdiction.BR, "2026", EventCategory.Dividend, 100m, 0m, 100m, CalculationStatus.Final, rule.Id, TestClock.Default));
        broker.AddPortfolio("Default").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var act = () => investments.DeleteTaxRule(rule.Id);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("*BR dividend*");
        investments.TaxRules.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P51-F01-tax-rules-05")]
    public void DeleteTaxRule_OnlySupersededClassificationDependsOnIt_Succeeds()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend", "desc", new DateOnly(2026, 1, 1), null);
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        var classification = TaxClassification.CreateForCredit(
            Guid.NewGuid(), Jurisdiction.BR, "2026", EventCategory.Dividend, 100m, 0m, 100m, CalculationStatus.Final, rule.Id, TestClock.Default);
        classification.Supersede(null);
        asset.AppendTaxClassification(classification);
        broker.AddPortfolio("Default").AddAsset(asset);
        investments.AddActiveBroker(broker);

        investments.DeleteTaxRule(rule.Id);

        investments.TaxRules.Should().BeEmpty();
    }

    [Fact]
    public void FindApplicableTaxRule_ReturnsTheMatchingRule()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Rule", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        var found = investments.FindApplicableTaxRule(Jurisdiction.BR, EventCategory.Dividend, new DateOnly(2026, 6, 1));

        found.Should().BeSameAs(rule);
    }

    [Fact]
    public void FindApplicableTaxRule_NoMatchingRule_ReturnsNull()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Rule", "desc",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        var found = investments.FindApplicableTaxRule(Jurisdiction.BR, EventCategory.Dividend, new DateOnly(2027, 6, 1));

        found.Should().BeNull();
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

    [Fact]
    public void CreateTaxRule_EndingWhereAnOpenEndedRuleStarts_Succeeds()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(Jurisdiction.BR, EventCategory.Dividend, "Later rule", "desc", new DateOnly(2027, 1, 1), null);

        investments.CreateTaxRule(Jurisdiction.BR, EventCategory.Dividend, "Earlier rule", "desc", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        investments.TaxRules.Should().HaveCount(2);
    }

    [Fact]
    public void DeleteTaxRule_ActiveFinalClassificationOnAHistoricBrokerDependsOnIt_Throws()
    {
        var investments = Investments.Create();
        var rule = investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend", "desc", new DateOnly(2026, 1, 1), null);
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        asset.AppendTaxClassification(TaxClassification.CreateForCredit(
            Guid.NewGuid(), Jurisdiction.BR, "2026", EventCategory.Dividend, 100m, 0m, 100m, CalculationStatus.Final, rule.Id, TestClock.Default));
        broker.AddPortfolio("Default").AddAsset(asset);
        investments.AddHistoricBroker(broker);

        var act = () => investments.DeleteTaxRule(rule.Id);

        act.Should().Throw<InvestmentRuleViolationException>();
    }

    [Fact]
    public void FindApplicableTaxRule_SameJurisdictionButAnotherCategory_ReturnsNull()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "Rule", "desc", new DateOnly(2026, 1, 1), null);

        investments.FindApplicableTaxRule(Jurisdiction.BR, EventCategory.CapitalGain, new DateOnly(2026, 6, 1)).Should().BeNull();
    }
}
