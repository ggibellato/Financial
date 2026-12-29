using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class RecordedInvestmentWithdrawalsTests
{
    private static readonly DateOnly Date = new(2026, 10, 3);

    private readonly Account _amex = TestAccounts.CreditCard("BA Amex");
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _category = Category.Create("Reserva");

    private Expense OnCard(Guid? operationId) => Expense.Create(Date, "Flights", 40m, _category, null, _amex, operationId: operationId);

    private Expense OnBank(decimal value, Guid? operationId) =>
        Expense.Create(Date, "Flights", value, _category, _barclays, creditCard: null, operationId: operationId);

    [Fact]
    public void Of_ReturnsOnlyTheBankEntriesOfThoseCharges()
    {
        var flights = OnCard(Guid.NewGuid());
        var hotel = OnCard(Guid.NewGuid());
        var plainCharge = OnCard(operationId: null);
        var recorded = OnBank(-40m, flights.OperationId);
        var recordedForHotel = OnBank(-40m, hotel.OperationId);
        var plainBankExpense = OnBank(12m, operationId: null);

        RecordedInvestmentWithdrawals.Of([flights, plainCharge], [flights, hotel, plainCharge, recorded, recordedForHotel, plainBankExpense])
            .Should().Equal(recorded);
    }
}
