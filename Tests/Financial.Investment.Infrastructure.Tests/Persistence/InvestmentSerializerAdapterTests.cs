using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Persistence;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Text.Json.Nodes;

namespace Financial.Investment.Infrastructure.Tests.Persistence;

[Trait("Category", "Unit")]
public class InvestmentSerializerAdapterTests
{
    private static readonly InvestmentSerializerAdapter Serializer = new();

    [Fact]
    public void SaveLoadSave_DocumentWithEveryKindOfRecord_IsIdentical()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("Broker A", "USD");
        var asset = Asset.Create("Test", "ISIN", "BVMF", "TST");
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 3, 1), Transaction.TransactionType.Buy, 10m, 100m, 0m));
        asset.RecordTransaction(Transaction.Create(new DateTime(2022, 1, 1), Transaction.TransactionType.Sell, 5m, 110m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2021, 6, 1), Credit.CreditType.Dividend, 12m));
        asset.SetPrice(new DateOnly(2026, 8, 15), 105m, isManual: true);
        broker.AddPortfolio("Default").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var saved = Serializer.Serialize(investments);
        var resaved = Serializer.Serialize(Serializer.Deserialize(saved));

        resaved.Should().Be(saved);
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesActiveAndHistoricStructure()
    {
        var investments = Investments.Create();

        var activeBroker = Broker.Create("Broker A", "USD");
        var activePortfolio = activeBroker.AddPortfolio("Default");
        activePortfolio.AddAsset(Asset.Create("Asset A", "ISIN123", "NYSE", "AAA"));
        investments.AddActiveBroker(activeBroker);

        var historicBroker = Broker.Create("Broker B", "USD");
        var historicPortfolio = historicBroker.AddPortfolio("Uncategorized");
        historicPortfolio.AddAsset(Asset.Create("Asset B", "ISIN456", "NYSE", "BBB"));
        investments.AddHistoricBroker(historicBroker);

        var json = Serializer.Serialize(investments);
        var result = Serializer.Deserialize(json);

        result.Should().NotBeNull();

        var activeBrokerResult = result.ActiveBrokers.Should().ContainSingle().Which;
        var activePortfolioResult = activeBrokerResult.Portfolios.Should().ContainSingle().Which;
        activePortfolioResult.Assets.Should().ContainSingle().Which.Name.Should().Be("Asset A");

        var historicBrokerResult = result.HistoricBrokers.Should().ContainSingle().Which;
        var historicPortfolioResult = historicBrokerResult.Portfolios.Should().ContainSingle().Which;
        historicPortfolioResult.Assets.Should().ContainSingle().Which.Name.Should().Be("Asset B");
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesCurrencyAndFxRateSnapshot()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var portfolio = broker.AddPortfolio("Default");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        var snapshot = FxRateSnapshot.Create(Currency.GBP, 0.146m, FxRateSource.Frankfurter, new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 7, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m, currency: Currency.USD, fxRateSnapshot: snapshot));
        asset.AddCredit(Credit.Create(new DateTime(2026, 7, 1), Credit.CreditType.Dividend, 10m, currency: Currency.USD, fxRateSnapshot: snapshot));
        portfolio.AddAsset(asset);
        investments.AddActiveBroker(broker);

        var json = Serializer.Serialize(investments);
        var result = Serializer.Deserialize(json);

        var resultAsset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        var transaction = resultAsset.Transactions.Should().ContainSingle().Subject;
        transaction.Currency.Should().Be(Currency.USD);
        transaction.FxRateSnapshot.Should().NotBeNull();
        transaction.FxRateSnapshot!.ToCurrency.Should().Be(Currency.GBP);
        transaction.FxRateSnapshot!.Rate.Should().Be(0.146m);
        transaction.FxRateSnapshot!.Source.Should().Be(FxRateSource.Frankfurter);
        transaction.FxRateSnapshot!.RetrievedAt.Should().Be(snapshot.RetrievedAt);

        var credit = resultAsset.Credits.Should().ContainSingle().Subject;
        credit.Currency.Should().Be(Currency.USD);
        credit.FxRateSnapshot.Should().NotBeNull();
        credit.FxRateSnapshot!.Rate.Should().Be(0.146m);
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesIntermediationFee()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var portfolio = broker.AddPortfolio("Default");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        asset.AddCredit(Credit.Create(new DateTime(2026, 7, 1), Credit.CreditType.SecuritiesLendingIncome, 0.16m, withheld: 0.03m, intermediationFee: 0.04m));
        portfolio.AddAsset(asset);
        investments.AddActiveBroker(broker);

        var json = Serializer.Serialize(investments);
        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Should().ContainSingle().Subject;
        credit.IntermediationFee.Should().Be(0.04m);
        credit.NetAmount.Should().Be(0.09m);
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesTaxClassifications()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 3, 1), Transaction.TransactionType.Buy, 10m, 100m, 0m));
        asset.RecordTransaction(Transaction.Create(new DateTime(2022, 1, 1), Transaction.TransactionType.Sell, 5m, 110m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 10m, Currency.BRL));
        broker.AddPortfolio("Default").AddAsset(asset);
        investments.AddActiveBroker(broker);
        var realisedGainClassification = asset.TaxClassifications.Single(c => c.SourceType == SourceType.RealisedGain);
        var creditClassification = asset.TaxClassifications.Single(c => c.SourceType == SourceType.Credit);
        creditClassification.Supersede(realisedGainClassification.Id);

        var json = Serializer.Serialize(investments);
        var result = Serializer.Deserialize(json);

        var resultAsset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        resultAsset.TaxClassifications.Should().HaveCount(2);

        var realisedGainResult = resultAsset.TaxClassifications.Should().ContainSingle(c => c.SourceType == SourceType.RealisedGain).Subject;
        realisedGainResult.Jurisdiction.Should().Be(Jurisdiction.BR);
        realisedGainResult.EventCategory.Should().Be(EventCategory.CapitalGain);
        realisedGainResult.Proceeds.Should().Be(550m);
        realisedGainResult.CostBasis.Should().Be(500m);
        realisedGainResult.GainLoss.Should().Be(50m);
        realisedGainResult.Status.Should().Be(TaxClassificationStatus.Active);

        var creditResult = resultAsset.TaxClassifications.Should().ContainSingle(c => c.SourceType == SourceType.Credit).Subject;
        creditResult.GrossAmount.Should().Be(100m);
        creditResult.WithheldAmount.Should().Be(10m);
        creditResult.NetAmount.Should().Be(90m);
        creditResult.Status.Should().Be(TaxClassificationStatus.Superseded);
        creditResult.SupersededByClassificationId.Should().Be(realisedGainClassification.Id);
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesSegmentAndPickSource()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA11", "ISIN123", "BVMF", "AAAA11", CountryCode.BR, "", GlobalAssetClass.RealEstate);
        asset.SetSegment("Logistics");
        asset.SetPickSource(PickSource.MyChoice);
        broker.AddPortfolio("FII").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var result = Serializer.Deserialize(Serializer.Serialize(investments));

        var loaded = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        loaded.Segment.Should().Be("Logistics");
        loaded.PickSource.Should().Be(PickSource.MyChoice);
    }

    [Fact]
    public void Deserialize_AssetWithoutSegmentOrPickSource_LoadsBothAsNotSet()
    {
        const string json = """
            { "ActiveBrokers": [ { "Name": "XPI", "Currency": "BRL", "Portfolios": [ { "Name": "FII", "Assets": [ { "Name": "AAAA11", "Class": "RealEstate" } ] } ] } ] }
            """;

        var asset = Serializer.Deserialize(json).ActiveBrokers.Single().Portfolios.Single().Assets.Single();

        asset.Segment.Should().BeNull();
        asset.PickSource.Should().BeNull();
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesTheCnpj()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = Asset.Create("AAAA11", "ISIN123", "BVMF", "AAAA11", CountryCode.BR, "", GlobalAssetClass.RealEstate);
        asset.SetCnpj("11222333000181");
        broker.AddPortfolio("FII").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var loaded = Serializer.Deserialize(Serializer.Serialize(investments)).ActiveBrokers.Single().Portfolios.Single().Assets.Single();

        loaded.Cnpj.Should().Be("11222333000181");
    }

    [Fact]
    public void Serialize_Withdrawal_RoundTripsAmountAndBalanceBefore()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        var asset = TestBalanceFlows.BalanceHolding();
        asset.AddTransaction(TestBalanceFlows.Deposit(new DateTime(2026, 11, 1), 1000m, fees: 5m));
        asset.AddTransaction(TestBalanceFlows.Withdrawal(new DateTime(2026, 11, 5), 300m, balanceBefore: 1200m, withheld: 7.5m));
        broker.AddPortfolio("Previdência").AddAsset(asset);
        investments.AddActiveBroker(broker);

        var loaded = Serializer.Deserialize(Serializer.Serialize(investments)).ActiveBrokers.Single().Portfolios.Single().Assets.Single();

        loaded.Transactions.Select(t => (t.Type, t.Amount, t.BalanceBefore, t.Fees, t.Withheld)).Should().Equal(
            (Transaction.TransactionType.Deposit, 1000m, (decimal?)null, 5m, 0m),
            (Transaction.TransactionType.Withdrawal, 300m, 1200m, 0m, 7.5m));
    }

    [Fact]
    public void Deserialize_TransactionWithoutAmount_LoadsNull()
    {
        const string json = """
            { "ActiveBrokers": [ { "Name": "XPI", "Currency": "BRL", "Portfolios": [ { "Name": "Ações", "Assets": [ { "Name": "BCIA11",
              "Transactions": [ { "Id": "6f1c2a7e-0000-0000-0000-000000000001", "Date": "2026-11-05T00:00:00", "Type": "Buy", "Quantity": 2, "UnitPrice": 10, "Fees": 0, "Withheld": 0 } ] } ] } ] } ] }
            """;

        var transaction = Serializer.Deserialize(json).ActiveBrokers.Single().Portfolios.Single().Assets.Single().Transactions.Single();

        transaction.Amount.Should().BeNull();
        transaction.BalanceBefore.Should().BeNull();
        transaction.NetCash.Should().Be(-20m);
    }

    [Fact]
    public void Deserialize_AssetWithoutACnpj_LoadsItAsNotSet()
    {
        const string json = """
            { "ActiveBrokers": [ { "Name": "XPI", "Currency": "BRL", "Portfolios": [ { "Name": "FII", "Assets": [ { "Name": "AAAA11", "Country": "BR", "Class": "RealEstate" } ] } ] } ] }
            """;

        var asset = Serializer.Deserialize(json).ActiveBrokers.Single().Portfolios.Single().Assets.Single();

        asset.Cnpj.Should().BeNull();
    }

    [Fact]
    public void SerializeDeserialize_RoundTripPreservesTheArcaBucket()
    {
        var investments = Investments.Create();
        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Reserva").SetArcaBucket(ArcaBucket.ReserveFund);
        investments.AddActiveBroker(broker);

        var result = Serializer.Deserialize(Serializer.Serialize(investments));

        result.ActiveBrokers.Single().Portfolios.Single().ArcaBucket.Should().Be(ArcaBucket.ReserveFund);
    }

    [Fact]
    public void Deserialize_PortfolioWithoutAnArcaBucket_LoadsAsNotInArca()
    {
        const string json = """
            { "ActiveBrokers": [ { "Name": "XPI", "Currency": "BRL", "Portfolios": [ { "Name": "FII", "Assets": [] } ] } ] }
            """;

        Serializer.Deserialize(json).ActiveBrokers.Single().Portfolios.Single().ArcaBucket.Should().BeNull();
    }

    [Fact]
    public void Deserialize_MissingHistoricBrokersKey_ResultsInEmptyHistoricCollection()
    {
        const string json = """
            { "ActiveBrokers": [ { "Name": "Broker A", "Currency": "USD", "Portfolios": [] } ] }
            """;

        var result = Serializer.Deserialize(json);

        result.ActiveBrokers.Should().ContainSingle();
        result.HistoricBrokers.Should().BeEmpty();
    }

    [Fact]
    public void Deserialize_MissingActiveBrokersKey_ResultsInEmptyActiveCollection()
    {
        const string json = """
            { "HistoricBrokers": [ { "Name": "Broker A", "Currency": "USD", "Portfolios": [] } ] }
            """;

        var result = Serializer.Deserialize(json);

        result.HistoricBrokers.Should().ContainSingle();
        result.ActiveBrokers.Should().BeEmpty();
    }

    [Fact]
    public void Serialize_WritesCurrentVersion()
    {
        var json = Serializer.Serialize(Investments.Create());

        json.Should().Contain("\"Version\": 11");
    }

    [Theory]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Migrate_FromVersion6_RemovesTaxRulesAndEachClassificationsTaxRuleId(string brokerGroup)
    {
        var root = TaxClassificationDocument(brokerGroup);

        InvestmentDataMigrations.Apply(root, fromVersion: 6);

        var classification = root[brokerGroup]![0]!["Portfolios"]![0]!["Assets"]![0]!["TaxClassifications"]![0]!.AsObject();
        root.ContainsKey("TaxRules").Should().BeFalse();
        classification.ContainsKey("TaxRuleId").Should().BeFalse();
        classification["EventCategory"]!.GetValue<string>().Should().Be("Dividend");
    }

    [Theory]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Migrate_FromVersion7_RemovesEachClassificationsCalculationStatus(string brokerGroup)
    {
        var root = TaxClassificationDocument(brokerGroup);

        InvestmentDataMigrations.Apply(root, fromVersion: 7);

        var classification = root[brokerGroup]![0]!["Portfolios"]![0]!["Assets"]![0]!["TaxClassifications"]![0]!.AsObject();
        classification.ContainsKey("CalculationStatus").Should().BeFalse();
        classification["EventCategory"]!.GetValue<string>().Should().Be("Dividend");
    }

    [Theory]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Migrate_FromVersion8_RemovesClassificationsSourcedFromACorporateAction(string brokerGroup)
    {
        var root = TaxClassificationDocument(brokerGroup);

        InvestmentDataMigrations.Apply(root, fromVersion: 8);

        var classifications = root[brokerGroup]![0]!["Portfolios"]![0]!["Assets"]![0]!["TaxClassifications"]!.AsArray();
        classifications.Select(c => c!["SourceType"]!.GetValue<string>()).Should().Equal("Credit");
    }

    [Theory]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Migrate_FromVersion9_RemovesEachAssetsCorporateActions(string brokerGroup)
    {
        var root = TaxClassificationDocument(brokerGroup);

        InvestmentDataMigrations.Apply(root, fromVersion: 9);

        var asset = root[brokerGroup]![0]!["Portfolios"]![0]!["Assets"]![0]!.AsObject();
        asset.ContainsKey("CorporateActions").Should().BeFalse();
        asset["Name"]!.GetValue<string>().Should().Be("Asset A");
    }

    [Theory]
    [Trait("AC", "P73-F01-remove-the-administrator-cnpj-field-02")]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Migrate_FromVersion10_RemovesEachAssetsAdministratorCnpj(string brokerGroup)
    {
        var root = JsonNode.Parse(Version10DocumentWithAdministratorCnpj(brokerGroup))!.AsObject();

        InvestmentDataMigrations.Apply(root, fromVersion: 10);

        var asset = root[brokerGroup]![0]!["Portfolios"]![0]!["Assets"]![0]!.AsObject();
        using (new AssertionScope())
        {
            asset.ContainsKey("AdministratorCnpj").Should().BeFalse();
            asset["Cnpj"]!.GetValue<string>().Should().Be("11222333000181");
        }
    }

    [Fact]
    [Trait("AC", "P73-F01-remove-the-administrator-cnpj-field-02")]
    [Trait("AC", "P73-F01-remove-the-administrator-cnpj-field-03")]
    public void Deserialize_Version10WithAdministratorCnpj_KeepsTheCnpjAndSavesVersion11WithoutTheKey()
    {
        var loaded = Serializer.Deserialize(Version10DocumentWithAdministratorCnpj("HistoricBrokers"));

        var saved = JsonNode.Parse(Serializer.Serialize(loaded))!.AsObject();

        var savedAsset = saved["HistoricBrokers"]![0]!["Portfolios"]![0]!["Assets"]![0]!.AsObject();
        using (new AssertionScope())
        {
            loaded.HistoricBrokers.Single().Portfolios.Single().Assets.Single().Cnpj.Should().Be("11222333000181");
            saved["Version"]!.GetValue<int>().Should().Be(11);
            savedAsset.ContainsKey("AdministratorCnpj").Should().BeFalse();
            savedAsset["Cnpj"]!.GetValue<string>().Should().Be("11222333000181");
        }
    }

    [Fact]
    public void Migrate_FromVersion11_LeavesTheDocumentUntouched()
    {
        var root = TaxClassificationDocument("ActiveBrokers");
        var before = root.ToJsonString();

        InvestmentDataMigrations.Apply(root, fromVersion: 11);

        root.ToJsonString().Should().Be(before);
    }

    private static string Version10DocumentWithAdministratorCnpj(string brokerGroup) => $$"""
        {
          "Version": 10,
          "{{brokerGroup}}": [
            {
              "Name": "XPI",
              "Currency": "BRL",
              "Portfolios": [
                {
                  "Name": "FII",
                  "Assets": [
                    { "Name": "BTCI11", "Ticker": "BTCI11", "Country": "BR", "Class": "RealEstate", "Cnpj": "11222333000181", "AdministratorCnpj": "11444777000161" }
                  ]
                }
              ]
            }
          ]
        }
        """;

    private static JsonObject TaxClassificationDocument(string brokerGroup) =>
        JsonNode.Parse($$"""
            {
              "TaxRules": [ { "Id": "{{Guid.NewGuid()}}", "Label": "BR dividend" } ],
              "{{brokerGroup}}": [
                {
                  "Name": "XPI",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "CorporateActions": [],
                          "TaxClassifications": [
                            { "Id": "{{Guid.NewGuid()}}", "SourceType": "Credit", "EventCategory": "Dividend", "TaxRuleId": "{{Guid.NewGuid()}}", "CalculationStatus": "Incomplete" },
                            { "Id": "{{Guid.NewGuid()}}", "SourceType": "CorporateAction", "EventCategory": "CorporateAction" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """)!.AsObject();

    [Theory]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Deserialize_Version5_RenamesDisposalRecordsKeepingIdsMethodsAndStatuses(string brokerGroup)
    {
        var result = Serializer.Deserialize(Version5RealisedGainDocument.Build(brokerGroup));

        var brokers = brokerGroup == "ActiveBrokers" ? result.ActiveBrokers : result.HistoricBrokers;
        var realisedGains = brokers.Single().Portfolios.Single().Assets.Single().RealisedGains;
        realisedGains.Select(r => (r.Id, r.TransactionId, r.Method, r.Status, r.SupersededByRecordId, r.QuantitySold)).Should().BeEquivalentTo(new[]
        {
            (Version5RealisedGainDocument.SupersededRecordId, Version5RealisedGainDocument.SellId, CostBasisMethod.AverageCost,
                RealisedGainStatus.Superseded, (Guid?)Version5RealisedGainDocument.ActiveRecordId, 4m),
            (Version5RealisedGainDocument.ActiveRecordId, Version5RealisedGainDocument.SellId, CostBasisMethod.FIFO,
                RealisedGainStatus.Active, (Guid?)null, 4m),
        });
    }

    [Fact]
    public void Deserialize_Version5_KeepsEachTaxClassificationLinkedToItsRealisedGain()
    {
        var result = Serializer.Deserialize(Version5RealisedGainDocument.Build());

        var classifications = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().TaxClassifications;
        classifications.Select(c => (c.Id, c.SourceType, c.SourceId)).Should().BeEquivalentTo(new[]
        {
            (Version5RealisedGainDocument.SupersededClassificationId, SourceType.RealisedGain, Version5RealisedGainDocument.SupersededRecordId),
            (Version5RealisedGainDocument.ActiveClassificationId, SourceType.RealisedGain, Version5RealisedGainDocument.ActiveRecordId),
        });
    }

    [Fact]
    public void Serialize_AfterLoadingVersion5_WritesOnlyTheRealisedGainNamesAndReadsThemBack()
    {
        var json = Serializer.Serialize(Serializer.Deserialize(Version5RealisedGainDocument.Build()));

        json.Should().Contain("\"Version\": 11")
            .And.Contain("\"RealisedGains\"")
            .And.Contain("\"QuantitySold\": 4")
            .And.Contain("\"SourceType\": \"RealisedGain\"");
        json.Should().NotContainAny("DisposalRecords", "QuantityDisposed", "\"Disposal\"", "GainLossSharesOnly", "CalculationStatus");
        Serializer.Deserialize(json).ActiveBrokers.Single().Portfolios.Single().Assets.Single().RealisedGains.Select(r => r.Id).Should().BeEquivalentTo(new[]
        {
            Version5RealisedGainDocument.SupersededRecordId, Version5RealisedGainDocument.ActiveRecordId,
        });
    }

    [Fact]
    public void Deserialize_NoVersionProperty_TreatsAsVersion1AndRewritesLegacyRentCreditType()
    {
        var json = BuildDocumentWithCreditType("Rent", version: null);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.Type.Should().Be(Credit.CreditType.SecuritiesLendingIncome);
    }

    [Fact]
    public void Deserialize_Version1_RewritesLegacyRentCreditType()
    {
        var json = BuildDocumentWithCreditType("Rent", version: 1);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.Type.Should().Be(Credit.CreditType.SecuritiesLendingIncome);
    }

    [Fact]
    public void Deserialize_CurrentVersion_DoesNotReapplyLegacyRentMigration()
    {
        var json = BuildDocumentWithCreditType("SecuritiesLendingIncome", version: 2);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.Type.Should().Be(Credit.CreditType.SecuritiesLendingIncome);
    }

    [Theory]
    [InlineData(true, "Manual")]
    [InlineData(false, "Unknown")]
    public void Deserialize_Version2_RenamesPriceHistoryKeyAndMapsIsManualToSource(bool isManual, string expectedSource)
    {
        var json = BuildDocumentWithPriceHistory(isManual, version: 2);

        var result = Serializer.Deserialize(json);

        var asset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        asset.PriceSnapshots.Should().ContainSingle();
        var snapshot = asset.GetPriceForDate(new DateOnly(2026, 1, 1));
        snapshot.Should().NotBeNull();
        snapshot!.Price.Should().Be(100m);
        snapshot.Source.Should().Be(Enum.Parse<PriceSource>(expectedSource));
    }

    [Fact]
    public void Deserialize_NoVersionProperty_AlsoRenamesPriceHistoryKey()
    {
        var json = BuildDocumentWithPriceHistory(isManual: true, version: null);

        var result = Serializer.Deserialize(json);

        var asset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        asset.PriceSnapshots.Should().ContainSingle();
    }

    [Fact]
    public void Deserialize_CurrentVersion_DoesNotAttemptPriceHistoryRename()
    {
        const string json = """
            {
              "Version": 3,
              "ActiveBrokers": [
                {
                  "Name": "Broker A",
                  "Currency": "USD",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "PriceSnapshots": [
                            { "Date": "2026-01-01", "Price": 100, "Source": "Manual" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        var result = Serializer.Deserialize(json);

        var asset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        asset.PriceSnapshots.Should().ContainSingle();
        asset.GetPriceForDate(new DateOnly(2026, 1, 1))!.IsManual.Should().BeTrue();
    }

    [Theory]
    [Trait("AC", "P49-F02-transaction-and-credit-currency-04")]
    [InlineData("ActiveBrokers")]
    [InlineData("HistoricBrokers")]
    public void Deserialize_TransactionAndCreditMissingCurrency_BackfillsFromBroker(string brokerGroup)
    {
        var json = BuildDocumentWithCurrency(transactionCurrency: null, creditCurrency: null, brokerCurrency: "GBP", version: 3, brokerGroup);

        var result = Serializer.Deserialize(json);

        var brokers = brokerGroup == "ActiveBrokers" ? result.ActiveBrokers : result.HistoricBrokers;
        var asset = brokers.Single().Portfolios.Single().Assets.Single();
        asset.Transactions.Single().Currency.Should().Be(Currency.GBP);
        asset.Credits.Single().Currency.Should().Be(Currency.GBP);
    }

    [Fact]
    [Trait("AC", "P49-F02-transaction-and-credit-currency-06")]
    public void Deserialize_BrokerWithBlankCurrency_LeavesItsRecordsUntouched()
    {
        var json = BuildDocumentWithCurrency(transactionCurrency: null, creditCurrency: null, brokerCurrency: "", version: 3);

        var result = Serializer.Deserialize(json);

        var asset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        asset.Transactions.Single().Currency.Should().Be(default(Currency));
        asset.Credits.Single().Currency.Should().Be(default(Currency));
    }

    [Fact]
    [Trait("AC", "P49-F02-transaction-and-credit-currency-05")]
    public void Deserialize_RecordAlreadyHavingCurrency_IsNotOverwritten()
    {
        var json = BuildDocumentWithCurrency(transactionCurrency: "USD", creditCurrency: "GBP", brokerCurrency: "BRL", version: 3);

        var result = Serializer.Deserialize(json);

        var asset = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single();
        asset.Transactions.Single().Currency.Should().Be(Currency.USD);
        asset.Credits.Single().Currency.Should().Be(Currency.GBP);
    }

    [Fact]
    public void Deserialize_DocumentWithoutIntermediationFeeProperty_DefaultsToZero()
    {
        var json = BuildDocumentWithDividendCredit("Dividend", sharesForDividend: null, version: null);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.IntermediationFee.Should().Be(0m, "a credit written before this field existed has no fee recorded, and no migration backfills it");
    }

    [Fact]
    public void Deserialize_Version4_BackfillsSharesForDividendFromPositionHeldBeforeTheCreditDate()
    {
        var json = BuildDocumentWithDividendCredit("Dividend", sharesForDividend: null, version: 4);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.SharesForDividend.Should().Be(10m);
    }

    [Fact]
    public void Deserialize_Version4_BackfillsSharesForDividendForJcpCredit()
    {
        var json = BuildDocumentWithDividendCredit("JCP", sharesForDividend: null, version: 4);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.SharesForDividend.Should().Be(10m);
    }

    [Fact]
    public void Deserialize_Version4_CreditAlreadyHavingSharesForDividend_IsNotOverwritten()
    {
        var json = BuildDocumentWithDividendCredit("Dividend", sharesForDividend: 3m, version: 4);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.SharesForDividend.Should().Be(3m);
    }

    [Fact]
    public void Deserialize_CurrentVersion_DoesNotBackfillSharesForDividend()
    {
        var json = BuildDocumentWithDividendCredit("Dividend", sharesForDividend: null, version: 5);

        var result = Serializer.Deserialize(json);

        var credit = result.ActiveBrokers.Single().Portfolios.Single().Assets.Single().Credits.Single();
        credit.SharesForDividend.Should().BeNull("a credit created after the feature shipped with shares left blank means the user chose not to attribute it, not that it predates the field");
    }

    private static string BuildDocumentWithDividendCredit(string creditType, decimal? sharesForDividend, int? version)
    {
        var versionProperty = version is null ? string.Empty : $"""
            "Version": {version},
            """;
        var sharesProperty = sharesForDividend is null ? string.Empty : $""", "SharesForDividend": {sharesForDividend} """;

        return $$"""
            {
              {{versionProperty}}
              "ActiveBrokers": [
                {
                  "Name": "Broker A",
                  "Currency": "USD",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "Transactions": [
                            { "Id": "11111111-1111-1111-1111-111111111111", "Date": "2026-01-01", "Type": "Buy", "Quantity": 10, "UnitPrice": 10, "Fees": 0 }
                          ],
                          "Credits": [
                            { "Id": "22222222-2222-2222-2222-222222222222", "Date": "2026-02-01", "Type": "{{creditType}}", "Value": 10, "Withheld": 0{{sharesProperty}} }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
    }

    private static string BuildDocumentWithCurrency(string? transactionCurrency, string? creditCurrency, string brokerCurrency, int? version, string brokerGroup = "ActiveBrokers")
    {
        var versionProperty = version is null ? string.Empty : $"""
            "Version": {version},
            """;
        var transactionCurrencyProperty = transactionCurrency is null ? string.Empty : $""", "Currency": "{transactionCurrency}" """;
        var creditCurrencyProperty = creditCurrency is null ? string.Empty : $""", "Currency": "{creditCurrency}" """;

        return $$"""
            {
              {{versionProperty}}
              "{{brokerGroup}}": [
                {
                  "Name": "Broker A",
                  "Currency": "{{brokerCurrency}}",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "Transactions": [
                            { "Id": "11111111-1111-1111-1111-111111111111", "Date": "2026-01-01", "Type": "Buy", "Quantity": 1, "UnitPrice": 10, "Fees": 0{{transactionCurrencyProperty}} }
                          ],
                          "Credits": [
                            { "Id": "22222222-2222-2222-2222-222222222222", "Date": "2026-01-01", "Type": "Dividend", "Value": 10, "Withheld": 0{{creditCurrencyProperty}} }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
    }

    private static string BuildDocumentWithPriceHistory(bool isManual, int? version)
    {
        var versionProperty = version is null ? string.Empty : $"""
            "Version": {version},
            """;

        return $$"""
            {
              {{versionProperty}}
              "ActiveBrokers": [
                {
                  "Name": "Broker A",
                  "Currency": "USD",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "PriceHistory": [
                            { "Date": "2026-01-01", "Price": 100, "IsManual": {{(isManual ? "true" : "false")}} }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
    }

    private static string BuildDocumentWithCreditType(string creditType, int? version)
    {
        var versionProperty = version is null ? string.Empty : $"""
            "Version": {version},
            """;

        return $$"""
            {
              {{versionProperty}}
              "ActiveBrokers": [
                {
                  "Name": "Broker A",
                  "Currency": "USD",
                  "Portfolios": [
                    {
                      "Name": "Default",
                      "Assets": [
                        {
                          "Name": "Asset A",
                          "Credits": [
                            { "Id": "11111111-1111-1111-1111-111111111111", "Date": "2026-01-01", "Type": "{{creditType}}", "Value": 10, "Withheld": 0 }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
    }
}
