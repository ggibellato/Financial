using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.TestUtilities;

public static class TestAssetLines
{
    public static AssetLine AddBrokerLine(this StubCashFlowRepository repository, string broker, params string[] portfolios)
    {
        var line = AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL, sourceBroker: BrokerPortfolios.Create(broker, portfolios));
        repository.AddAssetLine(line);
        return line;
    }
}
