using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.TestUtilities;

public static class TestBalanceFlows
{
    public static Transaction Deposit(DateTime date, decimal amount, decimal fees = 0m) =>
        Transaction.Create(date, Transaction.TransactionType.Deposit, 0m, 0m, fees, 0m, Currency.BRL, amount: amount);

    public static Transaction Withdrawal(DateTime date, decimal amount, decimal balanceBefore, decimal withheld = 0m) =>
        Transaction.Create(date, Transaction.TransactionType.Withdrawal, 0m, 0m, 0m, withheld, Currency.BRL, amount: amount, balanceBefore: balanceBefore);

    public static Asset BalanceHolding(string name = "Grão ARCA")
    {
        var asset = Asset.Create(name, "", "", name);
        asset.SetValuationMethod(ValuationMethod.ProviderValue);
        return asset;
    }
}
