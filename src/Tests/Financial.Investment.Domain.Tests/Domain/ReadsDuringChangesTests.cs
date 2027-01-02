using System;
using System.Collections.Generic;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class ReadsDuringChangesTests
{
    private static readonly DateTime Day = new(2026, 3, 10);

    private readonly Asset _asset = Asset.Create("PETR4", "ISIN1", "BVMF", "PETR4");

    [Fact]
    public void Credits_AddedUpdatedAndRemovedWhileRead_TheReadKeepsItsOwnList()
    {
        var kept = MakeCredit(1m);
        var removed = MakeCredit(2m);
        _asset.AddCredits([kept, removed]);

        var read = ReadWhile(_asset.Credits, () =>
        {
            _asset.AddCredit(MakeCredit(3m), TestClock.Default);
            _asset.UpdateCredit(Credit.CreateWithId(kept.Id, Day, Credit.CreditType.Dividend, 9m, 0m, Currency.BRL), TestClock.Default);
            _asset.RemoveCredit(removed.Id);
        });

        read.Should().Equal(kept, removed);
        _asset.Credits.Should().HaveCount(2).And.NotContain([kept, removed]);
    }

    [Fact]
    public void Transactions_AddedUpdatedAndRemovedWhileRead_TheReadKeepsItsOwnList()
    {
        var kept = MakeBuy(Day, 10m);
        var removed = MakeBuy(Day.AddDays(1), 20m);
        _asset.AddTransactions([kept, removed]);

        var read = ReadWhile(_asset.Transactions, () =>
        {
            _asset.AddTransaction(MakeBuy(Day.AddDays(-1), 30m));
            _asset.UpdateTransaction(Transaction.CreateWithId(kept.Id, Day, Transaction.TransactionType.Buy, 5m, 1m, 0m));
            _asset.RemoveTransaction(removed.Id);
        });

        read.Should().Equal(kept, removed);
        _asset.Quantity.Should().Be(35m);
    }

    [Fact]
    public void TaxClassifications_ReplacedWhileRead_TheReadKeepsItsOwnList()
    {
        var credit = MakeCredit(1m);
        _asset.AddCredit(credit, TestClock.Default);
        var original = _asset.TaxClassifications.Should().ContainSingle().Which;

        var read = ReadWhile(_asset.TaxClassifications, () => _asset.RemoveCredit(credit.Id));

        read.Should().Equal(original);
        _asset.TaxClassifications.Should().BeEmpty();
    }

    [Fact]
    public void BrokersPortfoliosAndAssets_ChangedWhileRead_TheReadKeepsItsOwnList()
    {
        var investments = Investments.Create();
        var broker = investments.CreateActiveBroker("XPI", "BRL");
        var source = broker.AddPortfolio("Default");
        source.AddAsset(_asset);

        var assets = ReadWhile(source.Assets, () => broker.MoveAsset("Default", "PETR4", "Other"));
        var portfolios = ReadWhile(broker.Portfolios, () => broker.RemoveEmptyPortfolio("Default"));
        var brokers = ReadWhile(investments.ActiveBrokers, () => investments.CreateActiveBroker("Trading212", "GBP"));

        assets.Should().Equal(_asset);
        portfolios.Should().HaveCount(2);
        brokers.Should().Equal(broker);
        source.Assets.Should().BeEmpty();
        broker.Portfolios.Should().ContainSingle().Which.Name.Should().Be("Other");
        investments.ActiveBrokers.Should().HaveCount(2);
    }

    private static List<T> ReadWhile<T>(IEnumerable<T> items, Action change)
    {
        var read = new List<T>();
        foreach (var item in items)
        {
            if (read.Count == 0)
            {
                change();
            }

            read.Add(item);
        }

        return read;
    }

    private static Credit MakeCredit(decimal value) =>
        Credit.CreateWithId(Guid.NewGuid(), Day, Credit.CreditType.Dividend, value, 0m, Currency.BRL);

    private static Transaction MakeBuy(DateTime date, decimal quantity) =>
        Transaction.CreateWithId(Guid.NewGuid(), date, Transaction.TransactionType.Buy, quantity, 1m, 0m);
}
