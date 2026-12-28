using System.Text.Json;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Infrastructure.Persistence;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Infrastructure.Tests.Persistence;

[Trait("Category", "Unit")]
public class CashFlowDataConverterTests
{
    private const string BarclaysId = "5db5c88d-0000-0000-0000-000000000001";
    private const string AmexId = "5db5c88d-0000-0000-0000-000000000501";
    private const string RetiredId = "5db5c88d-0000-0000-0000-000000000502";
    private const string CategoryId = "5db5c88d-0000-0000-0000-000000000201";
    private const string PaymentId = "5db5c88d-0000-0000-0000-000000000701";
    private const string ReservaId = "5db5c88d-0000-0000-0000-000000000801";
    private const string PotId = "5db5c88d-0000-0000-0000-000000000802";
    private const string ReservaCategoryId = "5db5c88d-0000-0000-0000-000000000202";
    private const string ReservasPessoaisId = "5db5c88d-0000-0000-0000-000000000602";
    private const string ArianaId = "5db5c88d-0000-0000-0000-000000000901";
    private const string GleisonId = "5db5c88d-0000-0000-0000-000000000902";
    private const string ArianaPotsAccount = "\"Group\":\"Salary\",\"PotsAccountId\":\"" + ReservaId + "\"}";

    private const string V5File =
        "{\"Expenses\":[{\"Id\":\"5db5c88d-0000-0000-0000-000000000301\",\"Date\":\"2026-10-03\",\"Description\":\"Taxi\",\"Value\":30.5,\"CategoryId\":\"" + CategoryId + "\",\"PaymentSourceAccountId\":null,\"CreditCardId\":\"" + AmexId + "\",\"ChargeDate\":\"2026-10-03\",\"InvoiceDate\":\"2026-10-01\",\"RoundUpAmount\":null,\"CountsAsTithe\":true}],"
        + "\"ReserveMovements\":[{\"Id\":\"5db5c88d-0000-0000-0000-000000000901\",\"BucketId\":\"" + PotId + "\",\"Amount\":40,\"Date\":\"2026-10-05\",\"Description\":\"Deposit\",\"IncomeId\":null}],"
        + "\"CardStatements\":[{\"Id\":\"5db5c88d-0000-0000-0000-000000000401\",\"CreditCardId\":\"" + AmexId + "\",\"Year\":2026,\"Month\":10,\"IsPaid\":false,\"DueDate\":null},"
        + "{\"Id\":\"5db5c88d-0000-0000-0000-000000000402\",\"CreditCardId\":\"" + AmexId + "\",\"Year\":2026,\"Month\":11,\"IsPaid\":false,\"DueDate\":\"2026-11-18\"}],"
        + "\"RecurringBills\":[],\"SettlementTransactions\":[],\"InvestmentSnapshots\":[],"
        + "\"InvestmentAccounts\":[{\"Id\":\"5db5c88d-0000-0000-0000-000000000601\",\"Name\":\"Amex balance\",\"IsActive\":true,\"IsLiability\":true,\"Source\":\"CreditCard\",\"CreditCardId\":\"" + AmexId + "\",\"PotsAccountId\":null},"
        + "{\"Id\":\"" + ReservasPessoaisId + "\",\"Name\":\"Reservas pessoais\",\"IsActive\":true,\"IsLiability\":false,\"Source\":\"PotsAccountTotal\",\"CreditCardId\":null,\"PotsAccountId\":\"" + ReservaId + "\"}],"
        + "\"Accounts\":[{\"Id\":\"" + BarclaysId + "\",\"Name\":\"Barclays\",\"Template\":\"Bank\",\"Currency\":\"GBP\",\"IsActive\":true,\"OpeningBalance\":{\"Amount\":100,\"StartDate\":\"2026-09-01\"},\"RoundUp\":{\"Enabled\":false},\"Pots\":null,\"CategoryId\":null},"
        + "{\"Id\":\"" + AmexId + "\",\"Name\":\"BA Amex\",\"Template\":\"CreditCard\",\"Currency\":\"GBP\",\"IsActive\":true,\"OpeningBalance\":null,\"RoundUp\":null,\"Pots\":null,\"CategoryId\":null},"
        + "{\"Id\":\"" + RetiredId + "\",\"Name\":\"Ita\\u00FA Retired\",\"Template\":\"CreditCard\",\"Currency\":\"GBP\",\"IsActive\":false,\"OpeningBalance\":null,\"RoundUp\":null,\"Pots\":null,\"CategoryId\":null},"
        + "{\"Id\":\"" + ReservaId + "\",\"Name\":\"Reserva\",\"Template\":\"Pots\",\"Currency\":\"GBP\",\"IsActive\":true,\"OpeningBalance\":null,\"RoundUp\":null,"
        + "\"Pots\":[{\"Id\":\"" + PotId + "\",\"Name\":\"Investimento\",\"IsActive\":true,\"SplitPercentage\":33.33}],\"CategoryId\":\"" + ReservaCategoryId + "\"}],"
        + "\"IncomeSources\":[{\"Id\":\"" + ArianaId + "\",\"Name\":\"Ariana\",\"IsActive\":true," + ArianaPotsAccount + ","
        + "{\"Id\":\"" + GleisonId + "\",\"Name\":\"Gleison\",\"IsActive\":true,\"Group\":\"Salary\",\"PotsAccountId\":null}],\"Incomes\":[],"
        + "\"Categories\":[{\"Id\":\"" + CategoryId + "\",\"Name\":\"Mercado\",\"Active\":true,\"IsInvestment\":false,\"IsTithe\":false},"
        + "{\"Id\":\"" + ReservaCategoryId + "\",\"Name\":\"Reserva\",\"Active\":true,\"IsInvestment\":false,\"IsTithe\":false}],"
        + "\"Transfers\":[],\"BalanceAdjustments\":[],\"TitheCarryForwards\":[],\"TitheCarryForwardEffectiveFrom\":null,\"Version\":5}";

    private const string UnpaidOctoberStatement = "\"Year\":2026,\"Month\":10,\"IsPaid\":false,\"DueDate\":null}";
    private const string PaidOctoberStatement = "\"Year\":2026,\"Month\":10,\"IsPaid\":true,\"DueDate\":null,\"PaymentTransferId\":\"" + PaymentId + "\"}";

    private static readonly string V5FileWithPayment = V5File
        .Replace(UnpaidOctoberStatement, PaidOctoberStatement)
        .Replace(
            "\"Transfers\":[]",
            "\"Transfers\":[{\"Id\":\"" + PaymentId + "\",\"Date\":\"2026-11-12\",\"SourceAccountId\":\"" + BarclaysId + "\",\"DestinationAccountId\":\"" + AmexId + "\",\"Amount\":30.5,\"Note\":null}]");

    private static readonly string V5FileWithCreditRefund = V5File.Replace(
        "\"Transfers\":[]",
        "\"Transfers\":[{\"Id\":\"" + PaymentId + "\",\"Date\":\"2026-11-12\",\"SourceAccountId\":\"" + AmexId + "\",\"DestinationAccountId\":\"" + BarclaysId + "\",\"Amount\":35,\"Note\":null}]");

    private const string OperationId = "5db5c88d-0000-0000-0000-000000000a01";

    private static readonly string V5FileWithOperation = V5File
        .Replace("\"CountsAsTithe\":true}", "\"CountsAsTithe\":true,\"OperationId\":\"" + OperationId + "\"}")
        .Replace("\"IncomeId\":null}", "\"IncomeId\":null,\"OperationId\":\"" + OperationId + "\"}");

    private const string MaeId = "5db5c88d-0000-0000-0000-000000000b01";

    private static readonly string V5FileWithMaeEntry = V5File
        .Replace(
            "\"Pots\":[{\"Id\":\"" + PotId + "\",\"Name\":\"Investimento\",\"IsActive\":true,\"SplitPercentage\":33.33}],\"CategoryId\":\"" + ReservaCategoryId + "\"}]",
            "\"Pots\":[{\"Id\":\"" + PotId + "\",\"Name\":\"Investimento\",\"IsActive\":true,\"SplitPercentage\":33.33}],\"CategoryId\":\"" + ReservaCategoryId + "\"},"
            + "{\"Id\":\"" + MaeId + "\",\"Name\":\"M\\u00E3e\",\"Template\":\"Settlement\",\"Currency\":\"BRL\",\"IsActive\":true,\"OpeningBalance\":null,\"RoundUp\":null,\"Pots\":null,\"CategoryId\":null,\"Currencies\":[\"BRL\",\"GBP\"],\"OtherParticipant\":\"M\\u00E3e\"}]")
        .Replace(
            "\"SettlementTransactions\":[]",
            "\"SettlementTransactions\":[{\"Id\":\"5db5c88d-0000-0000-0000-000000000b02\",\"AccountId\":\"" + MaeId + "\",\"Date\":\"2022-05-18\",\"Description\":\"Taxa\",\"Note\":\"libras\",\"PaidBy\":\"You\",\"Currency\":\"GBP\",\"Amount\":80,\"ConvertedValue\":491.04}]");

    private const string SettlementLoadFailurePrefix = "SettlementTransaction 5db5c88d-0000-0000-0000-000000000b02 does not fit its account: ";

    private readonly CashFlowSerializerAdapter _serializer = new();

    [Fact]
    public void LoadAndSave_V5FileWithCardsAndPots_IsByteIdentical()
    {
        var saved = _serializer.Serialize(_serializer.Deserialize(V5File));

        saved.Should().Be(V5File);
    }

    [Fact]
    [Trait("AC", "P67-F01-pay-in-out-08")]
    public void LoadAndSave_FileWithoutPayments_WritesNoPaymentsKey()
    {
        _serializer.Serialize(_serializer.Deserialize(V5File)).Should().NotContain("ExternalPayments");
    }

    [Fact]
    public void LoadAndSave_FileWithoutAssetLines_LoadsNoneAndWritesNoKey()
    {
        var data = _serializer.Deserialize(V5File);

        data.AssetLines.Should().BeEmpty();
        _serializer.Serialize(data).Should().NotContain("AssetLines");
    }

    private static string WithAssetRecord(string values) => V5File.Replace(
        "\"BalanceAdjustments\":[],",
        "\"BalanceAdjustments\":[],\"AssetLines\":["
        + "{\"Id\":\"" + PaymentId + "\",\"Name\":\"Chip\",\"Section\":\"UnitedKingdom\",\"Currency\":\"GBP\",\"IsActive\":true},"
        + "{\"Id\":\"" + OperationId + "\",\"Name\":\"Sold flat\",\"Section\":\"Brazil\",\"Currency\":\"BRL\",\"IsActive\":false}],"
        + "\"AssetRecords\":[{\"Id\":\"" + MaeId + "\",\"Date\":\"2026-07-01\",\"Values\":[" + values + "]}],");

    [Fact]
    [Trait("AC", "P78-F02-asset-records-11")]
    public void LoadAndSave_FileWithAssetRecords_PointsToTheLinesAndIsByteIdentical()
    {
        var file = WithAssetRecord(
            "{\"AssetLineId\":\"" + OperationId + "\",\"Value\":0},{\"AssetLineId\":\"" + PaymentId + "\",\"Value\":-10.5}");

        var data = _serializer.Deserialize(file);

        using (new AssertionScope())
        {
            var record = data.AssetRecords.Should().ContainSingle().Subject;
            record.Date.Should().Be(new DateOnly(2026, 7, 1));
            record.Values.Select(value => value.Line).Should().Equal(data.AssetLines.Reverse());
            record.Values.Select(value => value.Value).Should().Equal(0m, -10.5m);
            _serializer.Serialize(data).Should().Be(file);
        }
    }

    [Fact]
    public void Load_AssetRecordWithAnUnknownLine_IsRefused()
    {
        var act = () => _serializer.Deserialize(WithAssetRecord("{\"AssetLineId\":\"" + BarclaysId + "\",\"Value\":1}"));

        act.Should().Throw<JsonException>().WithMessage($"AssetLine '{BarclaysId}' referenced but not found*");
    }

    [Fact]
    public void LoadAndSave_FileWithoutAssetRecords_LoadsNoneAndWritesNoKey()
    {
        var data = _serializer.Deserialize(V5File);

        data.AssetRecords.Should().BeEmpty();
        _serializer.Serialize(data).Should().NotContain("AssetRecords");
    }

    [Fact]
    public void LoadAndSave_FileWithAssetLines_KeepsTheirOrderAndIsByteIdentical()
    {
        var file = V5File.Replace(
            "\"BalanceAdjustments\":[],",
            "\"BalanceAdjustments\":[],\"AssetLines\":["
            + "{\"Id\":\"" + PaymentId + "\",\"Name\":\"Chip\",\"Section\":\"UnitedKingdom\",\"Currency\":\"GBP\",\"Note\":\"Two ISA accounts\",\"IsActive\":true},"
            + "{\"Id\":\"" + OperationId + "\",\"Name\":\"Apartamento\",\"Section\":\"Brazil\",\"Currency\":\"BRL\",\"IsActive\":false}],");

        var data = _serializer.Deserialize(file);

        using (new AssertionScope())
        {
            data.AssetLines.Select(line => line.Name).Should().Equal("Chip", "Apartamento");
            data.AssetLines.Select(line => line.Section).Should().Equal(AssetSection.UnitedKingdom, AssetSection.Brazil);
            data.AssetLines.Select(line => line.Note).Should().Equal("Two ISA accounts", null);
            data.AssetLines.Select(line => line.IsActive).Should().Equal(true, false);
            _serializer.Serialize(data).Should().Be(file);
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-01")]
    public void LoadAndSave_FileWithALinkedAssetLine_PointsToTheAccountAndIsByteIdentical()
    {
        var file = V5File.Replace(
            "\"BalanceAdjustments\":[],",
            "\"BalanceAdjustments\":[],\"AssetLines\":["
            + "{\"Id\":\"" + PaymentId + "\",\"Name\":\"Chip\",\"Section\":\"UnitedKingdom\",\"Currency\":\"GBP\",\"IsActive\":true,\"SourceAccountId\":\"" + BarclaysId + "\"},"
            + "{\"Id\":\"" + OperationId + "\",\"Name\":\"XE\",\"Section\":\"UnitedKingdom\",\"Currency\":\"GBP\",\"IsActive\":true}],");

        var data = _serializer.Deserialize(file);

        using (new AssertionScope())
        {
            data.AssetLines.First().SourceAccount.Should().BeSameAs(data.Accounts.Single(account => account.Name == "Barclays"));
            data.AssetLines.Last().SourceAccount.Should().BeNull();
            _serializer.Serialize(data).Should().Be(file);
        }
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public void LoadAndSave_FileWithAnAssetLineLinkedToABroker_IsByteIdentical()
    {
        var file = V5File.Replace(
            "\"BalanceAdjustments\":[],",
            "\"BalanceAdjustments\":[],\"AssetLines\":["
            + "{\"Id\":\"" + PaymentId + "\",\"Name\":\"XP\",\"Section\":\"Brazil\",\"Currency\":\"BRL\",\"IsActive\":true,\"SourceBroker\":{\"Name\":\"XPI\",\"Portfolios\":[\"FII\",\"Acoes\"]}},"
            + "{\"Id\":\"" + OperationId + "\",\"Name\":\"Flat\",\"Section\":\"Brazil\",\"Currency\":\"BRL\",\"IsActive\":true}],");

        var data = _serializer.Deserialize(file);

        using (new AssertionScope())
        {
            data.AssetLines.First().SourceBroker!.Name.Should().Be("XPI");
            data.AssetLines.First().SourceBroker!.Portfolios.Should().Equal("FII", "Acoes");
            data.AssetLines.Last().SourceBroker.Should().BeNull();
            _serializer.Serialize(data).Should().Be(file);
        }
    }

    [Fact]
    [Trait("AC", "P67-F01-pay-in-out-08")]
    public void LoadAndSave_FileWithAPayIn_KeepsItAndIsByteIdentical()
    {
        var withPayIn = V5File.Replace(
            "\"BalanceAdjustments\":[],",
            "\"BalanceAdjustments\":[],\"ExternalPayments\":[{\"Id\":\"" + PaymentId + "\",\"Direction\":\"In\",\"Date\":\"2026-11-12\",\"AccountId\":\"" + BarclaysId + "\",\"Amount\":12.5,\"Description\":\"Chase cashback\"}],");

        var data = _serializer.Deserialize(withPayIn);

        using (new AssertionScope())
        {
            data.ExternalPayments.Should().ContainSingle().Which.Amount.Should().Be(12.5m);
            _serializer.Serialize(data).Should().Be(withPayIn);
        }
    }

    [Theory]
    [InlineData("2")]
    [InlineData("\"Sideways\"")]
    public void Load_PaymentWithAnUnknownDirection_Throws(string direction)
    {
        var withBadPayment = V5File.Replace(
            "\"BalanceAdjustments\":[],",
            "\"BalanceAdjustments\":[],\"ExternalPayments\":[{\"Id\":\"" + PaymentId + "\",\"Direction\":" + direction + ",\"Date\":\"2026-11-12\",\"AccountId\":\"" + BarclaysId + "\",\"Amount\":12.5,\"Description\":\"Chase cashback\"}],");

        var act = () => _serializer.Deserialize(withBadPayment);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void LoadAndSave_StatementPaidByTransfer_IsByteIdentical()
    {
        var saved = _serializer.Serialize(_serializer.Deserialize(V5FileWithPayment));

        using (new AssertionScope())
        {
            V5FileWithPayment.Should().Contain("\"PaymentTransferId\"");
            saved.Should().Be(V5FileWithPayment);
        }
    }

    [Fact]
    public void LoadAndSave_CreditRefund_IsRecognisedAndByteIdentical()
    {
        var data = _serializer.Deserialize(V5FileWithCreditRefund);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            data.Transfers.Single().IsCreditRefund.Should().BeTrue();
            saved.Should().Be(V5FileWithCreditRefund);
        }
    }

    [Fact]
    public void LoadAndSave_RecordsWithoutAnOperation_WriteNoOperationId()
    {
        var saved = _serializer.Serialize(_serializer.Deserialize(V5File));

        saved.Should().NotContain("\"OperationId\"");
    }

    [Fact]
    public void LoadAndSave_ExpenseAndMovementOfAnOperation_KeepTheirOperationIdByteIdentical()
    {
        var data = _serializer.Deserialize(V5FileWithOperation);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            data.Expenses.Single().OperationId.Should().Be(Guid.Parse(OperationId));
            data.PotTransactions.Single().OperationId.Should().Be(Guid.Parse(OperationId));
            saved.Should().Be(V5FileWithOperation);
        }
    }

    [Fact]
    public void LoadAndSave_ExpenseWithAReportingMonth_KeepsItByteIdenticalAndOthersWriteNone()
    {
        var withReportingMonth = V5FileWithOperation.Replace(
            "\"OperationId\":\"" + OperationId + "\"}],\"ReserveMovements\"", "\"OperationId\":\"" + OperationId + "\",\"ReportingMonth\":\"2026-10-01\"}],\"ReserveMovements\"");

        var data = _serializer.Deserialize(withReportingMonth);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            withReportingMonth.Should().NotBe(V5FileWithOperation);
            data.Expenses.Single().ReportingMonth.Should().Be(new DateOnly(2026, 10, 1));
            saved.Should().Be(withReportingMonth);
            _serializer.Serialize(_serializer.Deserialize(V5FileWithOperation)).Should().NotContain("\"ReportingMonth\"");
        }
    }

    [Fact]
    public void LoadAndSave_SettledStatement_KeepsItsSettledDateByteIdenticalAndOthersWriteNone()
    {
        var settled = V5File.Replace(UnpaidOctoberStatement, "\"Year\":2026,\"Month\":10,\"IsPaid\":false,\"DueDate\":null,\"SettledOn\":\"2026-11-03\"}");

        var data = _serializer.Deserialize(settled);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            settled.Should().NotBe(V5File);
            data.CardStatements.Single(statement => statement.Month == 10).SettledOn.Should().Be(new DateOnly(2026, 11, 3));
            saved.Should().Be(settled);
            _serializer.Serialize(_serializer.Deserialize(V5File)).Should().NotContain("\"SettledOn\"").And.NotContain("\"IsClosed\"");
        }
    }

    [Fact]
    public void Load_StatementPaidByTransfer_LinksTheStatementToItsPayment()
    {
        var data = _serializer.Deserialize(V5FileWithPayment);

        using (new AssertionScope())
        {
            var statement = data.CardStatements.Single(s => s.Month == 10);
            statement.IsPaid.Should().BeTrue();
            statement.PaymentTransferId.Should().Be(Guid.Parse(PaymentId));
            var payment = data.Transfers.Single();
            payment.IsStatementPayment.Should().BeTrue();
            payment.Amount.Should().Be(30.5m);
            data.CardStatements.Single(s => s.Month == 11).PaymentTransferId.Should().BeNull();
        }
    }

    [Fact]
    public void Load_V4Cards_AreCreditCardAccountsAfterTheBanksWithTheirIdsAndFlags()
    {
        var data = _serializer.Deserialize(V5File);

        using (new AssertionScope())
        {
            data.Accounts.Select(account => (account.Id.ToString(), account.Template)).Should().Equal(
                (BarclaysId, AccountTemplate.Bank), (AmexId, AccountTemplate.CreditCard), (RetiredId, AccountTemplate.CreditCard), (ReservaId, AccountTemplate.Pots));
            var amex = data.Accounts.Single(account => account.Id == Guid.Parse(AmexId));
            amex.Name.Should().Be("BA Amex");
            amex.Currency.Should().Be(Currency.GBP);
            amex.IsActive.Should().BeTrue();
            amex.OpeningBalance.Should().BeNull();
            amex.RoundUp.Should().BeNull();
            var retired = data.Accounts.Single(account => account.Id == Guid.Parse(RetiredId));
            retired.Name.Should().Be("Itaú Retired");
            retired.IsActive.Should().BeFalse();
        }
    }

    [Fact]
    public void Load_V4Statements_CarryTheirDueDates()
    {
        var data = _serializer.Deserialize(V5File);

        data.CardStatements.Select(statement => (statement.Month, statement.DueDate)).Should().Equal(
            (10, (DateOnly?)null), (11, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void Load_CardReferences_ShareTheCardAccountInstance()
    {
        var data = _serializer.Deserialize(V5File);
        var amex = data.Accounts.Single(account => account.Id == Guid.Parse(AmexId));

        using (new AssertionScope())
        {
            data.Expenses.Single().CreditCard.Should().BeSameAs(amex);
            data.CardStatements.Should().OnlyContain(statement => ReferenceEquals(statement.CreditCard, amex));
            data.InvestmentAccounts.Single(account => account.Source == InvestmentAccountSource.CreditCard).CreditCard.Should().BeSameAs(amex);
        }
    }

    [Fact]
    public void Load_PotsSourcedInvestmentAccount_SharesThePotsAccountInstance()
    {
        var data = _serializer.Deserialize(V5File);
        var reserva = data.Accounts.Single(account => account.Id == Guid.Parse(ReservaId));

        var investmentAccount = data.InvestmentAccounts.Single(account => account.Id == Guid.Parse(ReservasPessoaisId));

        using (new AssertionScope())
        {
            investmentAccount.Source.Should().Be(InvestmentAccountSource.PotsAccountTotal);
            investmentAccount.PotsAccount.Should().BeSameAs(reserva);
        }
    }

    [Fact]
    public void LoadThenSave_SavingsSourcedInvestmentAccount_SharesTheSavingsAccountAndKeepsItsId()
    {
        const string savingsId = "5db5c88d-0000-0000-0000-000000000803";
        var file = V5File
            .Replace(
                "\"Source\":\"PotsAccountTotal\",\"CreditCardId\":null,\"PotsAccountId\":\"" + ReservaId + "\"}",
                "\"Source\":\"SavingsAccountBalance\",\"CreditCardId\":null,\"PotsAccountId\":null,\"SavingsAccountId\":\"" + savingsId + "\"}")
            .Replace(
                "\"Accounts\":[",
                "\"Accounts\":[{\"Id\":\"" + savingsId + "\",\"Name\":\"Chase Save\",\"Template\":\"Savings\",\"Currency\":\"GBP\",\"IsActive\":true,"
                + "\"OpeningBalance\":{\"Amount\":0,\"StartDate\":\"2026-09-01\"},\"RoundUp\":null,\"Pots\":null,\"CategoryId\":null,"
                + "\"Savings\":{\"Frequency\":\"Daily\",\"IsTaxFree\":false,\"Rates\":[{\"AnnualPercent\":4.5,\"EffectiveFrom\":\"2026-09-01\"}]}},");

        var data = _serializer.Deserialize(file);
        var investmentAccount = data.InvestmentAccounts.Single(account => account.Id == Guid.Parse(ReservasPessoaisId));

        using (new AssertionScope())
        {
            investmentAccount.SavingsAccount.Should().BeSameAs(data.Accounts.Single(account => account.Id == Guid.Parse(savingsId)));
            _serializer.Serialize(data).Should().Be(file);
        }
    }

    [Fact]
    public void Load_IncomeSources_ShareTheirPotsAccountInstance()
    {
        var data = _serializer.Deserialize(V5File);
        var reserva = data.Accounts.Single(account => account.Id == Guid.Parse(ReservaId));

        using (new AssertionScope())
        {
            data.IncomeSources.Single(source => source.Id == Guid.Parse(ArianaId)).PotsAccount.Should().BeSameAs(reserva);
            data.IncomeSources.Single(source => source.Id == Guid.Parse(GleisonId)).PotsAccount.Should().BeNull();
        }
    }

    [Fact]
    public void Load_ANullCollection_IsReadAsEmpty()
    {
        var data = _serializer.Deserialize(V5File.Replace("\"Transfers\":[]", "\"Transfers\":null"));

        data.Transfers.Should().BeEmpty();
    }

    [Fact]
    public void Load_IncomeSourceWithUnknownPotsAccountId_FailsTheLoad()
    {
        var file = V5File.Replace(ArianaPotsAccount, "\"Group\":\"Salary\",\"PotsAccountId\":\"5db5c88d-0000-0000-0000-000000000999\"}");

        var act = () => _serializer.Deserialize(file);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void LoadAndSave_SettlementTransaction_ResolvesItsAccountAndIsByteIdentical()
    {
        var data = _serializer.Deserialize(V5FileWithMaeEntry);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            var entry = data.SettlementTransactions.Single();
            entry.Account.Should().BeSameAs(data.Accounts.Single(account => account.Id == Guid.Parse(MaeId)));
            entry.PaidBy.Should().Be(SettlementPayer.You);
            entry.Currency.Should().Be(Currency.GBP);
            entry.Amount.Should().Be(80m);
            entry.ConvertedValue.Should().Be(491.04m);
            saved.Should().Be(V5FileWithMaeEntry);
        }
    }

    [Fact]
    public void LoadAndSave_SettlementTransactionWithMoreThanTwoDecimals_KeepsTheStoredValuesByteIdentical()
    {
        var file = V5FileWithMaeEntry.Replace("\"Amount\":80,\"ConvertedValue\":491.04", "\"Amount\":486.3632,\"ConvertedValue\":72.05799207");

        var data = _serializer.Deserialize(file);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            var entry = data.SettlementTransactions.Single();
            entry.Amount.Should().Be(486.3632m);
            entry.ConvertedValue.Should().Be(72.05799207m);
            saved.Should().Be(file);
        }
    }

    [Fact]
    public void Load_SettlementTransactionWithUnknownAccountId_FailsTheLoad()
    {
        var file = V5FileWithMaeEntry.Replace("\"AccountId\":\"" + MaeId + "\"", "\"AccountId\":\"5db5c88d-0000-0000-0000-000000000999\"");

        var act = () => _serializer.Deserialize(file);

        act.Should().Throw<JsonException>().WithMessage("Account '5db5c88d-0000-0000-0000-000000000999' referenced but not found*");
    }

    [Theory]
    [InlineData("\"AccountId\":\"" + MaeId + "\"", "\"AccountId\":\"" + BarclaysId + "\"", "Barclays is not a Settlement account.")]
    [InlineData("\"Currency\":\"GBP\",\"Amount\":80", "\"Currency\":\"USD\",\"Amount\":80", "Mãe doesn't use USD.")]
    [InlineData("\"Amount\":80,", "\"Amount\":0,", "Amount must be greater than zero.")]
    [InlineData("\"Amount\":80,", "\"Amount\":-80,", "Amount must be greater than zero.")]
    [InlineData("\"Amount\":80,", "\"Amount\":0.004,", "Amount must be greater than zero.")]
    [InlineData("\"ConvertedValue\":491.04", "\"ConvertedValue\":-491.04", "The converted value must be greater than zero.")]
    public void Load_SettlementTransactionThatDoesNotFitItsAccount_FailsTheLoad(string original, string replacement, string rule)
    {
        var file = V5FileWithMaeEntry.Replace(original, replacement);

        var act = () => _serializer.Deserialize(file);

        act.Should().Throw<JsonException>()
            .WithMessage(SettlementLoadFailurePrefix + rule);
    }

    [Fact]
    public void Load_ConvertedValueOnAOneCurrencySettlementAccount_FailsTheLoad()
    {
        var file = V5FileWithMaeEntry
            .Replace("\"Currencies\":[\"BRL\",\"GBP\"]", "\"Currencies\":[\"BRL\"]")
            .Replace("\"Currency\":\"GBP\",\"Amount\":80", "\"Currency\":\"BRL\",\"Amount\":80");

        var act = () => _serializer.Deserialize(file);

        act.Should().Throw<JsonException>()
            .WithMessage(SettlementLoadFailurePrefix + "Mãe has one currency, so an entry has no converted value.");
    }

    [Fact]
    public void LoadAndSave_OneCurrencySettlementEntryWithoutAConvertedValue_IsByteIdentical()
    {
        var file = V5FileWithMaeEntry
            .Replace("\"Currencies\":[\"BRL\",\"GBP\"]", "\"Currencies\":[\"BRL\"]")
            .Replace("\"Currency\":\"GBP\",\"Amount\":80,\"ConvertedValue\":491.04", "\"Currency\":\"BRL\",\"Amount\":80,\"ConvertedValue\":null");

        var saved = _serializer.Serialize(_serializer.Deserialize(file));

        saved.Should().Be(file);
    }

    [Fact]
    public void LoadAndSave_SettlementTransactionWithAFractionOfACentAboveZero_IsByteIdentical()
    {
        var file = V5FileWithMaeEntry.Replace("\"Amount\":80,", "\"Amount\":0.005,");

        var saved = _serializer.Serialize(_serializer.Deserialize(file));

        saved.Should().Be(file);
    }

    [Fact]
    public void Load_UnknownPotsAccountId_FailsTheLoad()
    {
        var file = V5File.Replace("\"PotsAccountId\":\"" + ReservaId + "\"", "\"PotsAccountId\":\"5db5c88d-0000-0000-0000-000000000999\"");

        var act = () => _serializer.Deserialize(file);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void Load_V4Pots_LiveInTheirAccountAndMovementsShareThePotInstance()
    {
        var data = _serializer.Deserialize(V5File);

        using (new AssertionScope())
        {
            var reserva = data.Accounts.Single(account => account.Id == Guid.Parse(ReservaId));
            var pot = reserva.Pots.Should().ContainSingle().Which;
            pot.Id.Should().Be(Guid.Parse(PotId));
            pot.Name.Should().Be("Investimento");
            pot.SplitPercentage.Should().Be(33.33m);
            data.PotTransactions.Single().Pot.Should().BeSameAs(pot);
            data.Accounts.Where(account => account.Id != reserva.Id).Should().OnlyContain(account => account.Pots == null);
        }
    }

    [Fact]
    public void Load_V4PotsAccountCategory_IsTheLoadedCategoryInstance()
    {
        var data = _serializer.Deserialize(V5File);

        using (new AssertionScope())
        {
            data.Accounts.Single(account => account.Id == Guid.Parse(ReservaId)).Category
                .Should().BeSameAs(data.Categories.Single(category => category.Id == Guid.Parse(ReservaCategoryId)));
            data.Accounts.Where(account => account.Id != Guid.Parse(ReservaId)).Should().OnlyContain(account => account.Category == null);
        }
    }

    [Fact]
    public void Load_PotsAccountWithAnUnknownCategory_Fails()
    {
        var act = () => _serializer.Deserialize(V5File.Replace("\"CategoryId\":\"" + ReservaCategoryId, "\"CategoryId\":\"5db5c88d-0000-0000-0000-000000000299"));

        act.Should().Throw<JsonException>().WithMessage("Category '5db5c88d-0000-0000-0000-000000000299' referenced but not found*");
    }

    [Fact]
    public void Load_MovementOfAnUnknownPot_Fails()
    {
        var act = () => _serializer.Deserialize(V5File.Replace("\"BucketId\":\"" + PotId, "\"BucketId\":\"5db5c88d-0000-0000-0000-000000000899"));

        act.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("\"RoundUp\":null,\"Pots\":[{", "\"RoundUp\":null,\"Other\":[{")]
    [InlineData("\"Name\":\"BA Amex\",\"Template\":\"CreditCard\",\"Currency\":\"GBP\",\"IsActive\":true,\"OpeningBalance\":null,\"RoundUp\":null,\"Pots\":null", "\"Name\":\"BA Amex\",\"Template\":\"CreditCard\",\"Currency\":\"GBP\",\"IsActive\":true,\"OpeningBalance\":null,\"RoundUp\":null,\"Pots\":[]")]
    public void Load_PotsPresentWithoutThePotsTemplateOrMissingWithIt_Fails(string original, string replacement)
    {
        var act = () => _serializer.Deserialize(V5File.Replace(original, replacement));

        act.Should().Throw<JsonException>().WithMessage("*must have Pots exactly when its template has pots*");
    }

    [Fact]
    public void Load_V3File_IsRefusedWithTheMigrateMessage()
    {
        var act = () => _serializer.Deserialize("""{ "Accounts": [], "ReserveBuckets": [], "Version": 3 }""");

        act.Should().Throw<InvalidDataException>()
            .WithMessage("data-cashflow.json is version 3; this build needs version 5. Run the migrate command first.");
    }

    private const string SubLevelId = "5db5c88d-0000-0000-0000-000000000203";

    private static string WithSubLevel(string parentId, string flags = "\"IsInvestment\":false,\"IsTithe\":false") => V5File.Replace(
        "\"Categories\":[{",
        "\"Categories\":[{\"Id\":\"" + SubLevelId + "\",\"Name\":\"Feira\",\"Active\":true," + flags + ",\"ParentId\":\"" + parentId + "\"},{");

    [Fact]
    [Trait("AC", "P75-F01-category-tree-01")]
    public void Load_CategoriesWithoutAParentId_AreAllTopLevel()
    {
        var data = _serializer.Deserialize(V5File);

        data.Categories.Should().OnlyContain(category => category.Parent == null);
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-02")]
    public void LoadAndSave_SubLevelListedBeforeItsParent_KeepsItsParentIdAndTopLevelCategoriesWriteNone()
    {
        var withSubLevel = WithSubLevel(CategoryId);

        var data = _serializer.Deserialize(withSubLevel);
        var saved = _serializer.Serialize(data);

        using (new AssertionScope())
        {
            data.Categories.Single(category => category.Id == Guid.Parse(SubLevelId)).Path.Should().Be("Mercado › Feira");
            saved.Should().Be(withSubLevel);
            saved.Should().Contain("\"Version\":5");
            _serializer.Serialize(_serializer.Deserialize(V5File)).Should().NotContain("\"ParentId\"");
        }
    }

    [Fact]
    public void Load_SubLevelStoredWithInheritedFlags_TakesItsParentsFlags()
    {
        var withSubLevel = WithSubLevel(CategoryId, "\"IsInvestment\":true,\"IsTithe\":true");

        var subLevel = _serializer.Deserialize(withSubLevel).Categories.Single(category => category.Id == Guid.Parse(SubLevelId));

        using (new AssertionScope())
        {
            subLevel.IsInvestment.Should().BeFalse();
            subLevel.IsTithe.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-12")]
    public void Load_UnknownParentId_FailsNamingTheCategory()
    {
        var act = () => _serializer.Deserialize(WithSubLevel("5db5c88d-0000-0000-0000-000000000299"));

        act.Should().Throw<JsonException>()
            .WithMessage("Category 'Feira' (" + SubLevelId + ") has parent '5db5c88d-0000-0000-0000-000000000299', which is not in the Categories collection.");
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-13")]
    public void Load_CategoriesInAParentLoop_Fail()
    {
        var loop = WithSubLevel(CategoryId).Replace(
            "\"Name\":\"Mercado\",\"Active\":true,\"IsInvestment\":false,\"IsTithe\":false}",
            "\"Name\":\"Mercado\",\"Active\":true,\"IsInvestment\":false,\"IsTithe\":false,\"ParentId\":\"" + SubLevelId + "\"}");

        var act = () => _serializer.Deserialize(loop);

        act.Should().Throw<JsonException>().WithMessage("Category * has an invalid parent: A category can't be moved under itself or one of its sub-categories.");
    }
}
