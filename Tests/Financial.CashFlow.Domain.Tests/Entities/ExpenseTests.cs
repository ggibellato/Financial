using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Globalization;
using System.Text.Json;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class ExpenseTests
{
    private static readonly Account Chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private static readonly Account Barclays = TestAccounts.Bank("Barclays", roundUpEnabled: false);
    private static readonly Account Trading212 = TestAccounts.Bank("Trading212", roundUpEnabled: true);
    private static readonly Account ChaseMaster4023 = TestAccounts.CreditCard("ChaseMaster4023");
    private static readonly Account BarclaysPlatinumVisa8003 = TestAccounts.CreditCard("BarclaysPlatinumVisa8003");
    private static readonly Account BaAmex = TestAccounts.CreditCard("BaAmex");
    private static readonly Category Casa = Category.Create("Casa");
    private static readonly Category Extras = Category.Create("Extras");
    private static readonly Category Mercado = Category.Create("Mercado");
    private static readonly Category Reserva = Category.Create("Reserva");
    private static readonly Category Investimento = Category.Create("Investimento", isInvestment: true);
    private static readonly Category Dizimo = Category.Create("Dizimo", isTithe: true);

    private static Expense CreateImmediateExpense() =>
        Expense.Create(new DateOnly(2026, 7, 1), "Immediate", 10m, Casa, Chase, null);

    private static Expense CreateCardCharge() =>
        Expense.Create(new DateOnly(2026, 7, 1), "Charge", 10m, Extras, null, ChaseMaster4023);

    private static Expense CreateSettledExpense()
    {
        var expense = CreateCardCharge();
        expense.Settle(Barclays, new DateOnly(2026, 7, 31));
        return expense;
    }

    // Expense.Create always populates ChargeDate for a card expense; a pre-F01 legacy record
    // (ChargeDate/InvoiceDate both null) can no longer be produced through the public API, so
    // this simulates that shape the same way deserialization of old data would.
    private static Expense SimulateLegacyCardExpense(Expense expense)
    {
        typeof(Expense).GetProperty(nameof(Expense.ChargeDate))!.SetMethod!.Invoke(expense, new object?[] { null });
        typeof(Expense).GetProperty(nameof(Expense.InvoiceDate))!.SetMethod!.Invoke(expense, new object?[] { null });
        return expense;
    }

    [Fact]
    public void Create_AssignsAllFieldsAndANewId()
    {
        var date = new DateOnly(2026, 7, 15);

        var expense = Expense.Create(date, "Weekly groceries", 54.32m, Mercado, Barclays, null);

        using (new AssertionScope())
        {
            expense.Id.Should().NotBeEmpty();
            expense.Date.Should().Be(date);
            expense.Description.Should().Be("Weekly groceries");
            expense.Value.Should().Be(54.32m);
            expense.Category.Should().Be(Mercado);
            expense.PaymentSourceAccount.Should().Be(Barclays);
            expense.CreditCard.Should().BeNull();
            expense.ChargeDate.Should().BeNull();
            expense.InvoiceDate.Should().BeNull();
        }
    }

    [Fact]
    public void Create_WithPaymentSourceOnly_ComputesImmediatePayment()
    {
        var expense = CreateImmediateExpense();

        expense.PaymentStatus.Should().Be(ExpensePaymentStatus.ImmediatePayment);
    }

    [Fact]
    public void Create_WithCreditCardOnly_ComputesCreditCardCharge()
    {
        var expense = CreateCardCharge();

        expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
        expense.PaymentSourceAccount.Should().BeNull();
        expense.ChargeDate.Should().Be(expense.Date);
        expense.InvoiceDate.Should().Be(new DateOnly(expense.Date.Year, expense.Date.Month, 1));
    }

    [Fact]
    public void Create_ForCreditCardExpense_SetsChargeDateEqualToDate()
    {
        var date = new DateOnly(2026, 7, 15);

        var expense = Expense.Create(date, "Charge", 10m, Extras, null, ChaseMaster4023);

        expense.ChargeDate.Should().Be(date);
    }

    [Fact]
    public void Create_ForCreditCardExpense_DefaultsInvoiceDateToFirstOfChargeMonth()
    {
        var date = new DateOnly(2026, 7, 15);

        var expense = Expense.Create(date, "Charge", 10m, Extras, null, ChaseMaster4023);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 7, 1));
    }

    [Fact]
    public void Create_ForCreditCardExpense_WithExplicitInvoiceDateOverride_NormalizesToFirstOfThatMonth()
    {
        var date = new DateOnly(2026, 7, 28);
        var overrideInvoiceDate = new DateOnly(2026, 8, 17);

        var expense = Expense.Create(
            date, "Charge near cutoff", 10m, Extras, null, ChaseMaster4023, overrideInvoiceDate);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
        expense.ChargeDate.Should().Be(date);
    }

    [Fact]
    public void Create_ForBankExpense_ChargeDateAndInvoiceDateAreNull()
    {
        var expense = CreateImmediateExpense();

        expense.ChargeDate.Should().BeNull();
        expense.InvoiceDate.Should().BeNull();
    }

    [Fact]
    public void ListingDate_BankExpense_IsItsDate()
    {
        CreateImmediateExpense().ListingDate.Should().Be(new DateOnly(2026, 7, 1));
    }

    [Fact]
    public void ListingDate_CardChargeWithPinnedInvoice_IsTheInvoiceDate()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 20), "Charge", 10m, Extras, null, ChaseMaster4023, invoiceDate: new DateOnly(2026, 8, 1));

        expense.ListingDate.Should().Be(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public void ListingDate_SettledCharge_KeepsTheInvoiceDate()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 20), "Charge", 10m, Extras, null, ChaseMaster4023, invoiceDate: new DateOnly(2026, 8, 1));
        expense.Settle(Barclays, new DateOnly(2026, 9, 2));

        expense.ListingDate.Should().Be(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public void Create_WithNeitherPaymentSourceNorCreditCard_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Invalid", 10m, Casa, null, null);

        act.Should().Throw<ArgumentException>().WithMessage("*payment source or a card tag*");
    }

    [Fact]
    public void Create_WithBothPaymentSourceAndCreditCard_Throws()
    {
        var act = () => Expense.Create(
            new DateOnly(2026, 7, 1),
            "Invalid",
            10m,
            Extras,
            Barclays,
            BarclaysPlatinumVisa8003);

        act.Should().Throw<ArgumentException>().WithMessage("*marking its card statement paid*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankDescription_Throws(string description)
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), description, 10m, Casa, Chase, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Description is required*");
    }

    [Fact]
    public void Create_WithZeroValue_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Zero value", 0m, Casa, Chase, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Value must not be zero*");
    }

    [Fact]
    public void UpdateDetails_MutatesEveryFieldWithoutChangingId()
    {
        var expense = CreateImmediateExpense();
        var originalId = expense.Id;
        var newDate = new DateOnly(2026, 8, 1);

        expense.UpdateDetails(newDate, "Updated", 20m, Mercado, null, ChaseMaster4023);

        using (new AssertionScope())
        {
            expense.Id.Should().Be(originalId);
            expense.Date.Should().Be(newDate);
            expense.Description.Should().Be("Updated");
            expense.Value.Should().Be(20m);
            expense.Category.Should().Be(Mercado);
            expense.PaymentSourceAccount.Should().BeNull();
            expense.CreditCard.Should().Be(ChaseMaster4023);
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
            expense.ChargeDate.Should().Be(newDate);
            expense.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
        }
    }

    [Fact]
    public void UpdateDetails_SwitchingBankExpenseToCardPayment_InitializesChargeDateAndInvoiceDate()
    {
        var expense = CreateImmediateExpense();
        var newDate = new DateOnly(2026, 8, 24);

        expense.UpdateDetails(newDate, expense.Description, expense.Value, expense.Category, null, ChaseMaster4023);

        using (new AssertionScope())
        {
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
            expense.ChargeDate.Should().Be(newDate);
            expense.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
        }
    }

    [Fact]
    public void UpdateDetails_SwitchingUnsettledCardChargeToBankPayment_ClearsChargeDateAndInvoiceDate()
    {
        var expense = CreateCardCharge();

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, expense.Category, Chase, null);

        using (new AssertionScope())
        {
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.ImmediatePayment);
            expense.ChargeDate.Should().BeNull();
            expense.InvoiceDate.Should().BeNull();
        }
    }

    [Fact]
    public void UpdateDetails_OnBankExpense_ChangingDate_ChargeDateAndInvoiceDateStayNull()
    {
        var expense = CreateImmediateExpense();
        var newDate = new DateOnly(2026, 8, 1);

        expense.UpdateDetails(newDate, expense.Description, expense.Value, expense.Category, Chase, null);

        using (new AssertionScope())
        {
            expense.Date.Should().Be(newDate);
            expense.ChargeDate.Should().BeNull();
            expense.InvoiceDate.Should().BeNull();
        }
    }

    [Fact]
    public void UpdateDetails_OnSettledCardCharge_ChangingDate_UpdatesDateButLeavesChargeDateAndInvoiceDateUnchanged()
    {
        var expense = CreateSettledExpense();
        var originalChargeDate = expense.ChargeDate;
        var originalInvoiceDate = expense.InvoiceDate;
        var correctedPaymentDate = new DateOnly(2026, 8, 3);

        expense.UpdateDetails(
            correctedPaymentDate, expense.Description, expense.Value, expense.Category,
            expense.PaymentSourceAccount, expense.CreditCard);

        using (new AssertionScope())
        {
            expense.Date.Should().Be(correctedPaymentDate);
            expense.ChargeDate.Should().Be(originalChargeDate);
            expense.InvoiceDate.Should().Be(originalInvoiceDate);
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardSettled);
        }
    }

    [Fact]
    public void UpdateDetails_OnUnsettledCardCharge_ChangingDate_SyncsChargeDateToNewDate()
    {
        var expense = CreateCardCharge();
        var newDate = new DateOnly(2026, 8, 24);

        expense.UpdateDetails(newDate, expense.Description, expense.Value, expense.Category, null, ChaseMaster4023);

        expense.ChargeDate.Should().Be(newDate);
    }

    [Fact]
    public void UpdateDetails_OnUnsettledCardCharge_ChangingDate_MovesInvoiceDateWhenStillAtDefault()
    {
        var expense = CreateCardCharge();
        var newDate = new DateOnly(2026, 8, 24);

        expense.UpdateDetails(newDate, expense.Description, expense.Value, expense.Category, null, ChaseMaster4023);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public void UpdateDetails_OnUnsettledCardCharge_ChangingDate_PreservesInvoiceDatePinnedToADifferentMonth()
    {
        var expense = CreateCardCharge();
        expense.SetInvoiceDate(new DateOnly(2026, 9, 1));
        var newDate = new DateOnly(2026, 8, 24);

        expense.UpdateDetails(newDate, expense.Description, expense.Value, expense.Category, null, ChaseMaster4023);

        using (new AssertionScope())
        {
            expense.ChargeDate.Should().Be(newDate);
            expense.InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
        }
    }

    [Theory]
    [InlineData(8, 12)]
    [InlineData(5, 11)]
    public void Create_OnACardWithClosingDay5_DefaultsToTheStatementOfTheClosingDay(int day, int statementMonth)
    {
        var card = CardWithSchedule(closingDay: 5);

        var expense = Expense.Create(new DateOnly(2026, 11, day), "Shoes", 40m, Extras, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, statementMonth, 1));
    }

    [Fact]
    public void Create_OnACardWithClosingDay5_ARequestedStatementStillWins()
    {
        var card = CardWithSchedule(closingDay: 5);

        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, card, new DateOnly(2026, 11, 20));

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
    }

    [Fact]
    public void UpdateDetails_DateUnchanged_KeepsTheStatementAfterAClosingDayIsSet()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, card);
        card.SetStatementSchedule(StatementSchedule.Create(5, null));

        expense.UpdateDetails(expense.Date, expense.Description, 45m, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
    }

    [Theory]
    [InlineData(2026, 11, 3, 2026, 11)]
    [InlineData(2026, 11, 20, 2026, 12)]
    [InlineData(2026, 12, 9, 2027, 1)]
    public void UpdateDetails_DateChanged_FollowsTheScheduleMonth(int year, int month, int day, int statementYear, int statementMonth)
    {
        var card = CardWithSchedule(closingDay: 5);
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, card);

        expense.UpdateDetails(new DateOnly(year, month, day), expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(statementYear, statementMonth, 1));
    }

    [Fact]
    public void UpdateDetails_DateChanged_StatementOfTheOldCalendarMonth_FollowsTheScheduleMonth()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, card);
        card.SetStatementSchedule(StatementSchedule.Create(5, null));

        expense.UpdateDetails(new DateOnly(2026, 11, 9), expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void UpdateDetails_DateChanged_PinnedMonth_KeepsIt()
    {
        var card = CardWithSchedule(closingDay: 5);
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, card, new DateOnly(2027, 2, 1));

        expense.UpdateDetails(new DateOnly(2026, 11, 20), expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2027, 2, 1));
    }

    [Fact]
    public void UpdateDetails_BankExpenseMovedToACardWithClosingDay5_DefaultsToItsSchedule()
    {
        var card = CardWithSchedule(closingDay: 5);
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, Barclays, null);

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void UpdateDetails_MovedToACardWithClosingDay5_FollowsThatCardsSchedule()
    {
        var card = CardWithSchedule(closingDay: 5);
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, BaAmex);

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void UpdateDetails_PinnedMonth_MovedToAnotherCard_KeepsIt()
    {
        var card = CardWithSchedule(closingDay: 5);
        var expense = Expense.Create(new DateOnly(2026, 11, 8), "Shoes", 40m, Extras, null, BaAmex, new DateOnly(2027, 2, 1));

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, expense.Category, null, card);

        expense.InvoiceDate.Should().Be(new DateOnly(2027, 2, 1));
    }

    private static Account CardWithSchedule(int closingDay)
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(closingDay, null));
        return card;
    }

    [Fact]
    public void Create_WithoutCountsAsTithe_DefaultsToTrue()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Tithe payment", 200m, Dizimo, Barclays, null);

        expense.CountsAsTithe.Should().BeTrue();
    }

    [Fact]
    public void Create_WithCountsAsTitheFalse_AssignsFalse()
    {
        var expense = Expense.Create(
            new DateOnly(2026, 7, 1), "Charitable offer", 50m, Dizimo, Barclays, null, countsAsTithe: false);

        expense.CountsAsTithe.Should().BeFalse();
    }

    [Fact]
    public void UpdateDetails_TogglingCountsAsTithe_ReplacesValue()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Tithe payment", 200m, Dizimo, Barclays, null);

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, Dizimo, Barclays, null, countsAsTithe: false);

        expense.CountsAsTithe.Should().BeFalse();
    }

    [Fact]
    public void UpdateDetails_WithoutCountsAsTithe_DefaultsToTrue()
    {
        var expense = Expense.Create(
            new DateOnly(2026, 7, 1), "Charitable offer", 50m, Dizimo, Barclays, null, countsAsTithe: false);

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, Dizimo, Barclays, null);

        expense.CountsAsTithe.Should().BeTrue();
    }

    [Fact]
    public void UpdateDetails_WithNeitherPaymentSourceNorCreditCard_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(expense.Date, "Updated", 20m, Casa, null, null);

        act.Should().Throw<ArgumentException>().WithMessage("*payment source or a card tag*");
    }

    [Fact]
    public void UpdateDetails_WithBothPaymentSourceAndCreditCard_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(
            expense.Date, "Updated", 20m, Casa, Chase, BaAmex);

        act.Should().Throw<ArgumentException>().WithMessage("*marking its card statement paid*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateDetails_WithBlankDescription_Throws(string description)
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(expense.Date, description, 20m, Casa, Chase, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Description is required*");
    }

    [Fact]
    public void UpdateDetails_WithZeroValue_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(expense.Date, "Updated", 0m, Casa, Chase, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Value must not be zero*");
    }

    [Fact]
    public void UpdateDetails_OnSettledExpense_WithUnchangedPaymentFields_KeepsSettlement()
    {
        var expense = CreateSettledExpense();

        expense.UpdateDetails(expense.Date, "Renamed", 25m, Mercado, expense.PaymentSourceAccount, expense.CreditCard);

        using (new AssertionScope())
        {
            expense.Description.Should().Be("Renamed");
            expense.Value.Should().Be(25m);
            expense.PaymentSourceAccount.Should().Be(Barclays);
            expense.CreditCard.Should().Be(ChaseMaster4023);
            expense.Date.Should().Be(new DateOnly(2026, 7, 31));
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardSettled);
        }
    }

    [Fact]
    public void UpdateDetails_OnSettledExpense_ChangingPaymentFields_Throws()
    {
        var expense = CreateSettledExpense();

        var act = () => expense.UpdateDetails(expense.Date, "Renamed", 25m, Mercado, Chase, expense.CreditCard);

        act.Should().Throw<ArgumentException>().WithMessage("*unmark its card statement paid*");
    }

    [Fact]
    public void Settle_OnCardCharge_SetsDateToPaymentDate_LeavesChargeDateAndInvoiceDateUnchanged()
    {
        var expense = CreateCardCharge();
        var originalChargeDate = expense.ChargeDate;
        var originalInvoiceDate = expense.InvoiceDate;
        var paymentDate = new DateOnly(2026, 7, 24);

        expense.Settle(Trading212, paymentDate);

        using (new AssertionScope())
        {
            expense.PaymentSourceAccount.Should().Be(Trading212);
            expense.Date.Should().Be(paymentDate);
            expense.ChargeDate.Should().Be(originalChargeDate);
            expense.InvoiceDate.Should().Be(originalInvoiceDate);
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardSettled);
        }
    }

    [Fact]
    public void Settle_OnImmediatePayment_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.Settle(Barclays, new DateOnly(2026, 7, 24));

        act.Should().Throw<ArgumentException>().WithMessage("*unsettled credit card charge*");
    }

    [Fact]
    public void Settle_OnAlreadySettledExpense_Throws()
    {
        var expense = CreateSettledExpense();

        var act = () => expense.Settle(Barclays, new DateOnly(2026, 7, 24));

        act.Should().Throw<ArgumentException>().WithMessage("*unsettled credit card charge*");
    }

    [Fact]
    public void Unsettle_OnSettledExpense_RevertsDateToChargeDate_ClearsPaymentSource()
    {
        var expense = CreateSettledExpense();

        expense.Unsettle();

        expense.PaymentSourceAccount.Should().BeNull();
        expense.Date.Should().Be(expense.ChargeDate);
        expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
    }

    [Fact]
    public void Unsettle_OnUnsettledExpense_Throws()
    {
        var expense = CreateCardCharge();

        var act = () => expense.Unsettle();

        act.Should().Throw<ArgumentException>().WithMessage("*settled credit card expense*");
    }

    [Fact]
    public void SetInvoiceDate_WhileUnpaidCardCharge_UpdatesAndNormalizesToFirstOfMonth()
    {
        var expense = CreateCardCharge();

        expense.SetInvoiceDate(new DateOnly(2026, 8, 17));

        expense.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public void SetInvoiceDate_WhenSettled_Throws()
    {
        var expense = CreateSettledExpense();

        var act = () => expense.SetInvoiceDate(new DateOnly(2026, 8, 1));

        act.Should().Throw<ArgumentException>().WithMessage("*unsettled credit card charge*");
    }

    [Fact]
    public void SetInvoiceDate_OnBankExpense_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.SetInvoiceDate(new DateOnly(2026, 8, 1));

        act.Should().Throw<ArgumentException>().WithMessage("*unsettled credit card charge*");
    }

    public static TheoryData<string, string> RoundUpSuggestionCases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "round-up-suggestion-cases.json");
        var cases = JsonSerializer.Deserialize<List<RoundUpCase>>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var data = new TheoryData<string, string>();
        foreach (var c in cases)
        {
            data.Add(c.Value, c.Suggestion);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(RoundUpSuggestionCases))]
    public void RoundUpSuggestion_MatchesCommittedCases(string value, string expected)
    {
        var parsed = decimal.Parse(value, CultureInfo.InvariantCulture);

        Expense.ComputeRoundUpSuggestion(parsed).Should().Be(decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RoundUpSuggestion_OnExpense_UsesTheSameRule()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Test", 9.995m, Mercado, Chase, null);

        expense.RoundUpSuggestion.Should().Be(0.01m);
    }

    private sealed record RoundUpCase(string Value, string Suggestion);

    private static Account CashbackBank(string name = "Chase") => TestAccounts.Bank(name, cashbackRatePercent: 2m);

    private static Expense CreateCashbackExpense(Account? bank = null) =>
        Expense.Create(new DateOnly(2026, 7, 1), "Lunch", 12.50m, Mercado, bank ?? CashbackBank(), null);

    [Theory]
    [Trait("AC", "P65-F02-cashback-expenses-01")]
    [InlineData(0)]
    [InlineData(0.25)]
    [InlineData(12.50)]
    public void SetCashbackAmount_FromACashbackBankWithinRange_StoresIt(decimal amount)
    {
        var expense = CreateCashbackExpense();

        expense.SetCashbackAmount(amount);

        expense.CashbackAmount.Should().Be(amount);
    }

    [Theory]
    [Trait("AC", "P65-F02-cashback-expenses-02")]
    [InlineData(-0.01)]
    [InlineData(12.51)]
    [InlineData(0.255)]
    public void SetCashbackAmount_OutsideRangeOrPrecision_Throws(decimal amount)
    {
        var expense = CreateCashbackExpense();

        var act = () => expense.SetCashbackAmount(amount);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(Expense.CashbackRangeMessage);
            expense.CashbackAmount.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P65-F02-cashback-expenses-03")]
    public void SetCashbackAmount_FromABankWithCashbackOff_Throws()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.SetCashbackAmount(0.20m);

        act.Should().Throw<ArgumentException>().WithMessage(Expense.CashbackWithoutBankMessage);
    }

    [Fact]
    [Trait("AC", "P65-F02-cashback-expenses-03")]
    public void SetCashbackAmount_OnACardCharge_Throws()
    {
        var expense = CreateCardCharge();

        var act = () => expense.SetCashbackAmount(0.20m);

        act.Should().Throw<ArgumentException>().WithMessage(Expense.CashbackWithoutBankMessage);
    }

    [Fact]
    [Trait("AC", "P65-F02-cashback-expenses-03")]
    public void SetCashbackAmount_UnchangedAfterCashbackIsSwitchedOff_KeepsIt()
    {
        var bank = CashbackBank();
        var expense = CreateCashbackExpense(bank);
        expense.SetCashbackAmount(0.25m);
        bank.SetCashback(CashbackSetting.Off);

        expense.SetCashbackAmount(0.25m);

        expense.CashbackAmount.Should().Be(0.25m);
    }

    [Fact]
    public void SetCashbackAmount_ChangedAfterCashbackIsSwitchedOff_Throws()
    {
        var bank = CashbackBank();
        var expense = CreateCashbackExpense(bank);
        expense.SetCashbackAmount(0.25m);
        bank.SetCashback(CashbackSetting.Off);

        var act = () => expense.SetCashbackAmount(0.20m);

        act.Should().Throw<ArgumentException>().WithMessage(Expense.CashbackWithoutBankMessage);
    }

    [Fact]
    public void SetCashbackAmount_Null_ClearsIt()
    {
        var expense = CreateCashbackExpense();
        expense.SetCashbackAmount(0.25m);

        expense.SetCashbackAmount(null);

        expense.CashbackAmount.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_ToAnotherBank_DropsTheCashbackSoItIsCheckedAgainstTheNewBank()
    {
        var expense = CreateCashbackExpense();
        expense.SetCashbackAmount(0.25m);

        expense.UpdateDetails(expense.Date, expense.Description, expense.Value, expense.Category, Barclays, null);

        using (new AssertionScope())
        {
            expense.CashbackAmount.Should().BeNull();
            expense.Invoking(e => e.SetCashbackAmount(0.25m)).Should().Throw<ArgumentException>().WithMessage(Expense.CashbackWithoutBankMessage);
        }
    }

    [Fact]
    public void UpdateDetails_SameBank_KeepsTheCashback()
    {
        var bank = CashbackBank();
        var expense = CreateCashbackExpense(bank);
        expense.SetCashbackAmount(0.25m);

        expense.UpdateDetails(expense.Date, "Dinner", expense.Value, expense.Category, bank, null);

        expense.CashbackAmount.Should().Be(0.25m);
    }

    [Fact]
    [Trait("AC", "P65-F02-cashback-expenses-01")]
    public void SuggestedCashbackAmount_FromACashbackBank_IsTheRateTimesTheValue()
    {
        CreateCashbackExpense().SuggestedCashbackAmount.Should().Be(0.25m);
    }

    [Fact]
    public void SuggestedCashbackAmount_FromABankWithCashbackOffOrACard_IsNull()
    {
        using (new AssertionScope())
        {
            CreateImmediateExpense().SuggestedCashbackAmount.Should().BeNull();
            CreateCardCharge().SuggestedCashbackAmount.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P65-F02-cashback-expenses-04")]
    public void ContributionTo_TheBank_IgnoresTheCashback()
    {
        var bank = CashbackBank();
        var expense = CreateCashbackExpense(bank);
        expense.SetCashbackAmount(0.25m);

        expense.ContributionTo(bank).Should().Be(-12.50m);
    }

    [Fact]
    public void SetRoundUpAmount_OnImmediatePaymentWithinRange_Succeeds()
    {
        var expense = CreateImmediateExpense();

        expense.SetRoundUpAmount(0.60m);

        expense.RoundUpAmount.Should().Be(0.60m);
    }

    [Theory]
    [InlineData(0.00)]
    [InlineData(0.99)]
    public void SetRoundUpAmount_AtRangeBoundaries_Succeeds(decimal amount)
    {
        var expense = CreateImmediateExpense();

        expense.SetRoundUpAmount(amount);

        expense.RoundUpAmount.Should().Be(amount);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.00)]
    public void SetRoundUpAmount_OutsideRange_Throws(decimal amount)
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.SetRoundUpAmount(amount);

        act.Should().Throw<ArgumentException>().WithMessage("*between £0.00 and £0.99*");
    }

    [Fact]
    public void SetRoundUpAmount_OnNegativeValueExpense_Throws()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Reimbursement", -10m, Casa, Chase, null);

        var act = () => expense.SetRoundUpAmount(0.50m);

        act.Should().Throw<ArgumentException>().WithMessage("*negative (reimbursement) expense*");
    }

    [Fact]
    public void SetRoundUpAmount_OnCreditCardCharge_Throws()
    {
        var expense = CreateCardCharge();

        var act = () => expense.SetRoundUpAmount(0.50m);

        act.Should().Throw<ArgumentException>().WithMessage("*not a credit-card charge*");
    }

    [Fact]
    public void SetRoundUpAmount_OnSettledExpense_Throws()
    {
        var expense = CreateSettledExpense();

        var act = () => expense.SetRoundUpAmount(0.50m);

        act.Should().Throw<ArgumentException>().WithMessage("*not a credit-card charge*");
    }

    [Fact]
    public void SetRoundUpAmount_OnNonRoundUpBank_ThrowsNamingTheBank()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Immediate", 10m, Casa, Barclays, null);

        var act = () => expense.SetRoundUpAmount(0.50m);

        act.Should().Throw<ArgumentException>().WithMessage("*Barclays*does not support round-up*");
    }

    [Fact]
    public void SetRoundUpAmount_Null_AlwaysSucceedsRegardlessOfShape()
    {
        var immediate = CreateImmediateExpense();
        var charge = CreateCardCharge();

        immediate.SetRoundUpAmount(null);
        charge.SetRoundUpAmount(null);

        immediate.RoundUpAmount.Should().BeNull();
        charge.RoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void SetRoundUpAmount_Null_ClearsAPreviouslySetAmount()
    {
        var expense = CreateImmediateExpense();
        expense.SetRoundUpAmount(0.60m);

        expense.SetRoundUpAmount(null);

        expense.RoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_ChangingValue_LeavesRoundUpAmountUnchanged()
    {
        var expense = CreateImmediateExpense();
        expense.SetRoundUpAmount(0.60m);

        expense.UpdateDetails(expense.Date, expense.Description, 20m, expense.Category, expense.PaymentSourceAccount, expense.CreditCard);

        expense.RoundUpAmount.Should().Be(0.60m);
    }

    [Fact]
    public void IsInvestment_InvestimentoCategory_IsTrue()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Trading212 top-up", 100m, Investimento, Chase, null);

        expense.IsInvestment.Should().BeTrue();
    }

    public static IEnumerable<object[]> NonInvestmentCategories()
    {
        yield return new object[] { Mercado };
        yield return new object[] { Casa };
        yield return new object[] { Reserva };
    }

    [Theory]
    [MemberData(nameof(NonInvestmentCategories))]
    public void IsInvestment_OtherCategories_IsFalse(Category category)
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Not investment", 100m, category, Chase, null);

        expense.IsInvestment.Should().BeFalse();
    }

    [Fact]
    public void ReportingDate_ImmediatePayment_IsDate()
    {
        var expense = CreateImmediateExpense();

        expense.ReportingDate.Should().Be(expense.Date);
    }

    [Fact]
    public void ReportingDate_WithAReportingMonth_IsThatMonthNotTheDate()
    {
        var expense = Expense.Create(
            new DateOnly(2026, 4, 3), "From the pot", -120m, Extras, Chase, creditCard: null, reportingMonth: new DateOnly(2026, 3, 17));

        using (new AssertionScope())
        {
            expense.ReportingMonth.Should().Be(new DateOnly(2026, 3, 1));
            expense.ReportingDate.Should().Be(new DateOnly(2026, 3, 1));
            expense.ListingDate.Should().Be(new DateOnly(2026, 4, 3));
        }
    }

    [Fact]
    public void ReportingDate_UnpaidCardCharge_IsInvoiceDate()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 28), "Charge near cutoff", 10m, Extras, null, ChaseMaster4023);

        expense.ReportingDate.Should().Be(expense.InvoiceDate);
        expense.ReportingDate.Should().NotBe(expense.Date);
    }

    [Fact]
    public void ReportingDate_SettledCardCharge_IsInvoiceDate()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 28), "Charge near cutoff", 10m, Extras, null, ChaseMaster4023);
        expense.Settle(Barclays, new DateOnly(2026, 8, 5));

        expense.ReportingDate.Should().Be(new DateOnly(2026, 7, 1));
        expense.ReportingDate.Should().NotBe(expense.Date);
    }

    [Fact]
    public void ReportingDate_LegacyUnpaidChargeWithoutInvoiceDate_FallsBackToDateInsteadOfThrowing()
    {
        var expense = SimulateLegacyCardExpense(CreateCardCharge());

        var act = () => expense.ReportingDate;

        act.Should().NotThrow();
        expense.ReportingDate.Should().Be(expense.Date);
    }

    [Fact]
    public void Create_OnAnInactiveBank_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Shop", 10m, Casa, TestAccounts.Bank("Closed", isActive: false), null);

        act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
    }

    [Fact]
    public void UpdateDetails_MovingOntoAnInactiveBank_ThrowsAndKeepsTheBank()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(expense.Date, "Moved", 10m, Casa, TestAccounts.Bank("Closed", isActive: false), null);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
            expense.PaymentSourceAccount.Should().Be(Chase);
        }
    }

    [Fact]
    public void UpdateDetails_OnItsOwnInactiveBank_Succeeds()
    {
        var closed = TestAccounts.Bank("Closed");
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Shop", 10m, Casa, closed, null);
        closed.SetActive(false);

        expense.UpdateDetails(expense.Date, "Corrected", 12m, Casa, closed, null);

        using (new AssertionScope())
        {
            expense.Description.Should().Be("Corrected");
            expense.PaymentSourceAccount.Should().Be(closed);
        }
    }

    [Fact]
    public void Settle_FromAnInactiveBank_ThrowsAndLeavesTheChargeUnsettled()
    {
        var charge = CreateCardCharge();

        var act = () => charge.Settle(TestAccounts.Bank("Closed", isActive: false), new DateOnly(2026, 7, 31));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
            charge.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
        }
    }

    [Fact]
    public void Unsettle_WhenTheBankIsNowInactive_Succeeds()
    {
        var bank = TestAccounts.Bank("Closing");
        var charge = CreateCardCharge();
        charge.Settle(bank, new DateOnly(2026, 7, 31));
        bank.SetActive(false);

        charge.Unsettle();

        charge.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
    }

    [Fact]
    public void Create_WithABankAsTheCard_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Charge", 10m, Extras, null, Chase);

        act.Should().Throw<ArgumentException>().WithMessage("Chase is not a card account.");
    }

    [Fact]
    public void UpdateDetails_MovingOntoABankAsTheCard_ThrowsAndKeepsTheCard()
    {
        var expense = CreateCardCharge();

        var act = () => expense.UpdateDetails(new DateOnly(2026, 7, 1), "Charge", 10m, Extras, null, Barclays);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Barclays is not a card account.");
            expense.CreditCard.Should().BeSameAs(ChaseMaster4023);
        }
    }

    [Fact]
    public void Create_WithASavingsAccountAsThePaymentSource_LowersItsBalanceByTheValue()
    {
        var savings = TestAccounts.Savings("Rainy Day Save");

        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Trading 212", 15.45m, Casa, savings, null);

        using (new AssertionScope())
        {
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.ImmediatePayment);
            expense.ContributionTo(savings).Should().Be(-15.45m);
            expense.SuggestedRoundUpAmount.Should().BeNull();
            expense.SuggestedCashbackAmount.Should().BeNull();
        }
    }

    [Fact]
    public void Settle_FromASavingsAccount_ThrowsAndStaysACharge()
    {
        var expense = CreateCardCharge();

        var act = () => expense.Settle(TestAccounts.Savings("Rainy Day Save"), new DateOnly(2026, 7, 31));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(Account.PaysExpensesOnlyMessage("Rainy Day Save"));
            expense.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
        }
    }

    [Fact]
    public void Create_WithACardAccountAsThePaymentSource_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Shop", 10m, Casa, BaAmex, null);

        act.Should().Throw<ArgumentException>().WithMessage("BaAmex is a card account and can't pay.");
    }

    [Fact]
    public void UpdateDetails_MovingThePaymentSourceOntoACardAccount_ThrowsAndKeepsTheBank()
    {
        var expense = CreateImmediateExpense();

        var act = () => expense.UpdateDetails(new DateOnly(2026, 7, 1), "Immediate", 10m, Casa, BaAmex, null);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("BaAmex is a card account and can't pay.");
            expense.PaymentSourceAccount.Should().BeSameAs(Chase);
        }
    }

    [Fact]
    public void Settle_WithACardAccount_ThrowsAndLeavesTheChargeUnpaid()
    {
        var charge = CreateCardCharge();

        var act = () => charge.Settle(BaAmex, new DateOnly(2026, 7, 31));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("BaAmex is a card account and can't pay.");
            charge.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
        }
    }

    [Fact]
    public void ContributionTo_UnpaidCharge_IsMinusValueOnItsCardAndZeroOnAnotherCard()
    {
        var charge = CreateCardCharge();

        using (new AssertionScope())
        {
            charge.ContributionTo(ChaseMaster4023).Should().Be(-10m);
            charge.ContributionTo(BaAmex).Should().Be(0m);
        }
    }

    [Fact]
    public void ChangesLockedFields_OnlyDescriptionCategoryOrTitheDiffer_IsFalse()
    {
        var charge = CreateCardCharge();

        charge.ChangesLockedFields(charge.Date, charge.Value, null, ChaseMaster4023, null, null).Should().BeFalse();
        charge.ChangesLockedFields(charge.Date, charge.Value, null, ChaseMaster4023, new DateOnly(2026, 7, 15), null).Should().BeFalse();
    }

    public static TheoryData<string> LockedFieldChanges => new() { "date", "value", "bank", "card", "invoice month", "round-up" };

    [Theory]
    [MemberData(nameof(LockedFieldChanges))]
    public void ChangesLockedFields_AnyLockedFieldDiffers_IsTrue(string change)
    {
        var charge = CreateCardCharge();

        var changes = change switch
        {
            "date" => charge.ChangesLockedFields(charge.Date.AddDays(1), charge.Value, null, ChaseMaster4023, null, null),
            "value" => charge.ChangesLockedFields(charge.Date, charge.Value + 1m, null, ChaseMaster4023, null, null),
            "bank" => charge.ChangesLockedFields(charge.Date, charge.Value, Barclays, null, null, null),
            "card" => charge.ChangesLockedFields(charge.Date, charge.Value, null, BaAmex, null, null),
            "invoice month" => charge.ChangesLockedFields(charge.Date, charge.Value, null, ChaseMaster4023, new DateOnly(2026, 8, 1), null),
            _ => charge.ChangesLockedFields(charge.Date, charge.Value, null, ChaseMaster4023, null, 0.5m)
        };

        changes.Should().BeTrue();
    }

    [Fact]
    public void MoveToStatement_UnpaidChargeToALaterMonth_MovesItsInvoiceMonth()
    {
        var charge = Expense.Create(new DateOnly(2026, 9, 10), "Taxi", 30m, Mercado, null, BaAmex);

        charge.MoveToStatement(new DateOnly(2026, 10, 15));

        charge.InvoiceDate.Should().Be(new DateOnly(2026, 10, 1));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(8)]
    public void MoveToStatement_SameOrEarlierMonth_Throws(int month)
    {
        var charge = Expense.Create(new DateOnly(2026, 9, 10), "Taxi", 30m, Mercado, null, BaAmex);

        var act = () => charge.MoveToStatement(new DateOnly(2026, month, 1));

        act.Should().Throw<ArgumentException>().WithMessage(Expense.LaterUnpaidStatementMessage);
    }

    [Fact]
    public void MoveToStatement_BankExpense_Throws()
    {
        var expense = Expense.Create(new DateOnly(2026, 9, 10), "Lidl", 30m, Mercado, Barclays, null);

        var act = () => expense.MoveToStatement(new DateOnly(2026, 10, 1));

        act.Should().Throw<ArgumentException>().WithMessage(Expense.OnlyUnpaidChargeMovesMessage);
    }

    [Fact]
    public void MoveToStatement_InactiveCard_Throws()
    {
        var card = TestAccounts.CreditCard("Closed card");
        var charge = Expense.Create(new DateOnly(2026, 9, 10), "Taxi", 30m, Mercado, null, card);
        card.SetActive(false);

        var act = () => charge.MoveToStatement(new DateOnly(2026, 10, 1));

        act.Should().Throw<ArgumentException>().WithMessage("Credit card 'Closed card' is inactive and cannot be used for new entries.");
    }

    [Fact]
    public void SuggestedRoundUpAmount_ImmediatePaymentFromARoundUpBank_OffersTheSuggestion()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Coffee", 2.30m, Casa, Chase, null);

        expense.SuggestedRoundUpAmount.Should().Be(0.70m);
    }

    [Fact]
    public void SuggestedRoundUpAmount_RoundUpAlreadySet_IsNull()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Coffee", 2.30m, Casa, Chase, null);
        expense.SetRoundUpAmount(0.70m);

        expense.SuggestedRoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void SuggestedRoundUpAmount_CardChargeOrSettledCardExpense_IsNull()
    {
        var charge = Expense.Create(new DateOnly(2026, 7, 1), "Coffee", 2.30m, Extras, null, ChaseMaster4023);
        var settled = Expense.Create(new DateOnly(2026, 7, 1), "Coffee", 2.30m, Extras, null, ChaseMaster4023);
        settled.Settle(Chase, new DateOnly(2026, 7, 31));

        using var _ = new AssertionScope();
        charge.SuggestedRoundUpAmount.Should().BeNull();
        settled.SuggestedRoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void SuggestedRoundUpAmount_BankWithoutRoundUp_IsNull()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Coffee", 2.30m, Casa, Barclays, null);

        expense.SuggestedRoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void SuggestedRoundUpAmount_Reimbursement_IsNull()
    {
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Refund", -2.30m, Casa, Chase, null);

        expense.SuggestedRoundUpAmount.Should().BeNull();
    }

    [Fact]
    public void Create_OnAnInactiveCard_Throws()
    {
        var act = () => Expense.Create(new DateOnly(2026, 7, 1), "Charge", 10m, Extras, null, TestAccounts.CreditCard("Retired", isActive: false));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void InvoiceDateAfterUpdate_SettledExpenseWithoutARequestedInvoice_KeepsItsInvoiceDate()
    {
        var expense = CreateSettledExpense();

        expense.InvoiceDateAfterUpdate(new DateOnly(2026, 9, 15), ChaseMaster4023).Should().Be(expense.InvoiceDate);
    }

    private static readonly DateOnly OfferPurchaseDate = new(2026, 10, 4);
    private static readonly DateOnly OfferEnd = new(2027, 2, 4);

    private static Account TrackedCard() =>
        TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));

    private static Expense OfferCharge(Account card, decimal value = 102.94m) =>
        Expense.Create(OfferPurchaseDate, "Robert Dyas", value, Extras, null, card);

    private static Expense ChargeWithOffer(Account card)
    {
        var expense = OfferCharge(card);
        expense.SetOfferEndDate(OfferEnd);
        return expense;
    }

    private static Expense SettledOfferCharge(Account card)
    {
        var expense = OfferCharge(card);
        expense.Settle(Barclays, new DateOnly(2026, 10, 31));
        return expense;
    }

    [Fact]
    public void SetOfferEndDate_OnATrackedCard_SetsIt()
    {
        var expense = OfferCharge(TrackedCard());

        expense.SetOfferEndDate(OfferEnd);

        expense.OfferEndDate.Should().Be(OfferEnd);
    }

    [Fact]
    public void SetOfferEndDate_Null_RemovesTheOffer()
    {
        var expense = ChargeWithOffer(TrackedCard());

        expense.SetOfferEndDate(null);

        expense.OfferEndDate.Should().BeNull();
    }

    [Theory]
    [InlineData("refund", "A refund can't have an offer end date.")]
    [InlineData("bank expense", "Only a card charge can have a 0% offer.")]
    [InlineData("settled charge", "Only a card charge can have a 0% offer.")]
    [InlineData("pot-withdrawal charge", "Only a card charge can have a 0% offer.")]
    [InlineData("untracked card", "This card doesn't track 0% offers.")]
    [InlineData("below the minimum", "0% offers on this card need a purchase of at least £99.00.")]
    [InlineData("end on the charge date", "The offer must end after the purchase date.")]
    [InlineData("end before the charge date", "The offer must end after the purchase date.")]
    public void SetOfferEndDate_Rejected(string scenario, string message)
    {
        var card = TrackedCard();
        var (expense, endDate) = scenario switch
        {
            "refund" => (OfferCharge(card, -102.94m), OfferEnd),
            "bank expense" => (Expense.Create(OfferPurchaseDate, "Robert Dyas", 102.94m, Extras, Chase, null), OfferEnd),
            "settled charge" => (SettledOfferCharge(card), OfferEnd),
            "pot-withdrawal charge" => (Expense.Create(OfferPurchaseDate, "Pot", 102.94m, Extras, null, card, operationId: Guid.NewGuid()), OfferEnd),
            "untracked card" => (OfferCharge(TestAccounts.CreditCard("Amex")), OfferEnd),
            "below the minimum" => (OfferCharge(card, 98.99m), OfferEnd),
            "end on the charge date" => (OfferCharge(card), OfferPurchaseDate),
            "end before the charge date" => (OfferCharge(card), OfferPurchaseDate.AddDays(-1)),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        var act = () => expense.SetOfferEndDate(endDate);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            expense.OfferEndDate.Should().BeNull();
        }
    }

    [Fact]
    public void SetOfferEndDate_AtTheMinimum_SetsIt()
    {
        var expense = OfferCharge(TrackedCard(), 99m);

        expense.SetOfferEndDate(OfferEnd);

        expense.OfferEndDate.Should().Be(OfferEnd);
    }

    [Fact]
    public void SetOfferEndDate_TheDayAfterTheChargeDate_SetsIt()
    {
        var expense = OfferCharge(TrackedCard());

        expense.SetOfferEndDate(OfferPurchaseDate.AddDays(1));

        expense.OfferEndDate.Should().Be(OfferPurchaseDate.AddDays(1));
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-05")]
    public void SetOfferEndDate_YearsAfterTheChargeDate_IsAccepted()
    {
        var expense = OfferCharge(TrackedCard());

        expense.SetOfferEndDate(new DateOnly(2031, 10, 4));

        expense.OfferEndDate.Should().Be(new DateOnly(2031, 10, 4));
    }

    [Fact]
    public void SetOfferEndDate_ChangingTheEndAfterTheCardMinimumWasRaised_KeepsTheOffer()
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(150m, 4));

        expense.SetOfferEndDate(new DateOnly(2027, 3, 4));

        expense.OfferEndDate.Should().Be(new DateOnly(2027, 3, 4));
    }

    [Fact]
    public void UpdateDetails_KeptOffer_ValueLoweredBelowTheMinimum_Throws()
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);

        var act = () => expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", 98.99m, Extras, null, card);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("0% offers on this card need a purchase of at least £99.00.");
            expense.Value.Should().Be(102.94m);
        }
    }

    [Fact]
    public void UpdateDetails_KeptOffer_ValueMadeNegative_Throws()
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);

        var act = () => expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", -102.94m, Extras, null, card);

        act.Should().Throw<ArgumentException>().WithMessage("A refund can't have an offer end date.");
    }

    [Theory]
    [InlineData(2027, 2, 4)]
    [InlineData(2027, 2, 5)]
    public void UpdateDetails_KeptOffer_DateOnOrAfterTheEndDate_Throws(int year, int month, int day)
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);

        var act = () => expense.UpdateDetails(new DateOnly(year, month, day), "Robert Dyas", 102.94m, Extras, null, card);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("The offer must end after the purchase date.");
            expense.Date.Should().Be(OfferPurchaseDate);
        }
    }

    [Fact]
    public void UpdateDetails_KeptOffer_CardChangedToAnUntrackedCard_Throws()
    {
        var expense = ChargeWithOffer(TrackedCard());

        var act = () => expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", 102.94m, Extras, null, TestAccounts.CreditCard("Amex"));

        act.Should().Throw<ArgumentException>().WithMessage("This card doesn't track 0% offers.");
    }

    [Fact]
    public void UpdateDetails_KeptOffer_MovedToABank_Throws()
    {
        var expense = ChargeWithOffer(TrackedCard());

        var act = () => expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", 102.94m, Extras, Chase, null);

        act.Should().Throw<ArgumentException>().WithMessage("Only a card charge can have a 0% offer.");
    }

    [Fact]
    public void UpdateDetails_KeptOffer_MinimumRaisedOnTheCardAfterwards_StillSaves()
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(150m, 4));

        expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas homeware", 102.94m, Extras, null, card);

        using (new AssertionScope())
        {
            expense.Description.Should().Be("Robert Dyas homeware");
            expense.OfferEndDate.Should().Be(OfferEnd);
        }
    }

    [Fact]
    public void UpdateDetails_KeptOffer_ValueRaised_KeepsTheOffer()
    {
        var card = TrackedCard();
        var expense = ChargeWithOffer(card);

        expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", 120m, Extras, null, card);

        using (new AssertionScope())
        {
            expense.Value.Should().Be(120m);
            expense.OfferEndDate.Should().Be(OfferEnd);
        }
    }

    [Fact]
    public void UpdateDetails_WithoutAnOffer_IgnoresTheOfferRules()
    {
        var card = TrackedCard();
        var expense = OfferCharge(card);

        expense.UpdateDetails(OfferPurchaseDate, "Robert Dyas", 10m, Extras, null, card);

        expense.Value.Should().Be(10m);
    }

    private static readonly DateOnly PendingChargeDate = new(2026, 12, 6);

    private static Account PendingCard()
    {
        var card = TestAccounts.CreditCard("Amex");
        card.SetTracksPendingCharges(true);
        return card;
    }

    private static Expense PendingCharge(Account card)
    {
        var expense = Expense.Create(PendingChargeDate, "Train tickets", 50m, Extras, null, card);
        expense.SetPending(true);
        return expense;
    }

    [Fact]
    public void SetPending_OnACardThatTracksThem_MarksAndClearsIt()
    {
        var expense = PendingCharge(PendingCard());
        var whilePending = expense.IsPending;

        expense.SetPending(false);

        using (new AssertionScope())
        {
            whilePending.Should().BeTrue();
            expense.IsPending.Should().BeFalse();
        }
    }

    [Theory]
    [Trait("AC", "P76-F02-pending-status-11")]
    [InlineData("bank expense", "Only an unpaid card charge can be pending.")]
    [InlineData("settled charge", "Only an unpaid card charge can be pending.")]
    [InlineData("pot withdrawal charge", "Only an unpaid card charge can be pending.")]
    [InlineData("refund", "Only an unpaid card charge can be pending.")]
    [InlineData("card without pending charges", "This card doesn't track pending charges.")]
    public void SetPending_Rejected(string scenario, string message)
    {
        var card = PendingCard();
        var expense = scenario switch
        {
            "bank expense" => CreateImmediateExpense(),
            "settled charge" => CreateSettledExpense(),
            "pot withdrawal charge" => Expense.Create(PendingChargeDate, "Flights", 50m, Extras, null, card, operationId: Guid.NewGuid()),
            "refund" => Expense.Create(PendingChargeDate, "Refund", -50m, Extras, null, card),
            "card without pending charges" => CreateCardCharge(),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        var act = () => expense.SetPending(true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            expense.IsPending.Should().BeFalse();
        }
    }

    [Fact]
    public void Confirm_APendingCharge_ClearsItOnce()
    {
        var expense = PendingCharge(PendingCard());

        expense.Confirm();
        var again = () => expense.Confirm();

        using (new AssertionScope())
        {
            expense.IsPending.Should().BeFalse();
            again.Should().Throw<ArgumentException>().WithMessage("This charge is not pending.");
        }
    }

    [Fact]
    public void Confirm_OnAnInactiveCard_Throws()
    {
        var card = PendingCard();
        var expense = PendingCharge(card);
        card.SetActive(false);

        var act = () => expense.Confirm();

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Credit card 'Amex' is inactive and cannot be used for new entries.");
            expense.IsPending.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData("refund", "Only an unpaid card charge can be pending.")]
    [InlineData("bank", "Only an unpaid card charge can be pending.")]
    [InlineData("card without pending charges", "This card doesn't track pending charges.")]
    public void UpdateDetails_PendingCharge_ChangedToOneThatCannotBePending_ThrowsAndChangesNothing(string change, string message)
    {
        var card = PendingCard();
        var expense = PendingCharge(card);
        var value = change == "refund" ? -50m : 50m;
        var bank = change == "bank" ? Chase : null;
        var newCard = change switch
        {
            "refund" => card,
            "bank" => null,
            _ => BaAmex
        };

        var act = () => expense.UpdateDetails(PendingChargeDate, "Train tickets", value, Extras, bank, newCard);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            expense.Value.Should().Be(50m);
            expense.CreditCard.Should().BeSameAs(card);
            expense.IsPending.Should().BeTrue();
        }
    }

    private static readonly DateOnly RefundDate = new(2026, 12, 4);

    private static Expense CardRefund(Account card) =>
        Expense.Create(RefundDate, "Wayfair refund", -80m, Extras, null, card);

    private static Expense DecidedRefund(Account card)
    {
        var refund = CardRefund(card);
        refund.DecideRefund([RefundTarget.ForStatement(2026, 12, 60m)]);
        return refund;
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-06")]
    [InlineData("bank refund", "Only a refund on a card that tracks part payments can be applied.")]
    [InlineData("purchase", "Only a refund on a card that tracks part payments can be applied.")]
    [InlineData("untracked card", "Only a refund on a card that tracks part payments can be applied.")]
    [InlineData("settled refund", "Only a refund on a card that tracks part payments can be applied.")]
    [InlineData("inactive card", "Credit card '*' is inactive and cannot be used for new entries.")]
    [InlineData("too much", "You can apply at most £80.00 of this refund.")]
    [InlineData("more than can be added up", "You can apply at most £80.00 of this refund.")]
    [InlineData("same statement twice", "This refund can't be applied there.")]
    [InlineData("card credit twice", "This refund can't be applied there.")]
    public void DecideRefund_Rejected_KeepsTheRefundUndecided(string scenario, string message)
    {
        var card = TrackedCard();
        var expense = scenario switch
        {
            "bank refund" => Expense.Create(RefundDate, "Refund", -80m, Extras, Chase, null),
            "purchase" => Expense.Create(RefundDate, "Purchase", 80m, Extras, null, card),
            "untracked card" => CardRefund(TestAccounts.CreditCard("Amex")),
            _ => CardRefund(card)
        };
        if (scenario == "settled refund")
        {
            expense.Settle(Chase, RefundDate);
        }
        else if (scenario == "inactive card")
        {
            card.SetActive(false);
        }

        RefundTarget[] targets = scenario switch
        {
            "more than can be added up" => [RefundTarget.ForStatement(2026, 12, decimal.MaxValue), RefundTarget.ForCardCredit(decimal.MaxValue)],
            "too much" => [RefundTarget.ForStatement(2026, 12, 60m), RefundTarget.ForCardCredit(20.01m)],
            "same statement twice" => [RefundTarget.ForStatement(2026, 12, 10m), RefundTarget.ForStatement(2026, 12, 20m)],
            "card credit twice" => [RefundTarget.ForCardCredit(10m), RefundTarget.ForCardCredit(20m)],
            _ => [RefundTarget.ForStatement(2026, 12, 10m)]
        };

        var act = () => expense.DecideRefund(targets);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            expense.RefundTargets.Should().BeNull();
        }
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-05")]
    [InlineData(null, 80)]
    [InlineData(80, 80)]
    [InlineData(60, 60)]
    [InlineData(0, 0)]
    public void ContributionTo_ACard_IsThePartOfTheRefundThatWasApplied(int? applied, int contribution)
    {
        var card = TrackedCard();
        var refund = CardRefund(card);
        if (applied is { } amount)
        {
            refund.DecideRefund(amount == 0 ? [] : [RefundTarget.ForStatement(2026, 12, amount)]);
        }

        refund.ContributionTo(card).Should().Be(contribution);
    }

    [Theory]
    [InlineData(5, 4, false)]
    [InlineData(5, 3, true)]
    [InlineData(null, 12, false)]
    [InlineData(null, 11, true)]
    public void IsDatedAfterClosingOf_ComparesTheDateWithTheClosingDayOrTheMonthEnd(int? closingDay, int closingDayOrMonth, bool expected)
    {
        var card = TrackedCard();
        card.SetStatementSchedule(StatementSchedule.Create(closingDay is null ? null : closingDayOrMonth, null));
        var month = closingDay is null ? closingDayOrMonth : RefundDate.Month;

        CardRefund(card).IsDatedAfterClosingOf(new DateOnly(2026, month, 1)).Should().Be(expected);
    }

    [Fact]
    public void WithoutRefundAppliedTo_LeavesOutThosePurchasesOnACopy()
    {
        var pending = Guid.NewGuid();
        var confirmed = Guid.NewGuid();
        var refund = CardRefund(TrackedCard());
        RefundTarget[] targets = [RefundTarget.ForOffer(pending, 40m), RefundTarget.ForOffer(confirmed, 20m), RefundTarget.ForCardCredit(5m)];
        refund.DecideRefund(targets);

        var copy = refund.WithoutRefundAppliedTo(new HashSet<Guid> { pending });

        using (new AssertionScope())
        {
            copy.RefundTargets.Should().Equal(targets[1], targets[2]);
            copy.Should().BeEquivalentTo(new { refund.Id, refund.Value, refund.Date, refund.CreditCard });
            refund.RefundTargets.Should().Equal(targets);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutRefundAppliedTo_OtherPurchases_IsTheSameRefund(bool isDecided)
    {
        var refund = isDecided ? DecidedRefund(TrackedCard()) : CardRefund(TrackedCard());

        refund.WithoutRefundAppliedTo(new HashSet<Guid> { Guid.NewGuid() }).Should().BeSameAs(refund);
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-12")]
    [InlineData("amount", false)]
    [InlineData("date", false)]
    [InlineData("card", false)]
    [InlineData("description and category", true)]
    public void UpdateDetails_ClearsTheRefundChoice_OnlyWhenItsAmountDateOrCardChanges(string change, bool keeps)
    {
        var card = TrackedCard();
        var refund = DecidedRefund(card);
        var (description, category) = keeps ? ("Renamed", Mercado) : ("Wayfair refund", Extras);

        refund.UpdateDetails(
            change == "date" ? RefundDate.AddDays(1) : RefundDate,
            description,
            change == "amount" ? -70m : -80m,
            category,
            null,
            change == "card" ? TrackedCard() : card);

        refund.HasDecidedRefund.Should().Be(keeps);
    }

    [Fact]
    public void MoveToStatement_KeepsTheRefundChoice()
    {
        var refund = DecidedRefund(TrackedCard());

        refund.MoveToStatement(new DateOnly(2027, 2, 1));

        refund.RefundTargets.Should().Equal(RefundTarget.ForStatement(2026, 12, 60m));
    }
}
