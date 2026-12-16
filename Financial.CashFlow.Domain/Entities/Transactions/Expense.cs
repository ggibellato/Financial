using Financial.Shared.Abstractions.Money;
using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Entities.Transactions;

public class Expense : IAccountTransaction
{
    public const decimal MinRoundUpAmount = 0.00m;
    public const decimal MaxRoundUpAmount = 0.99m;
    public const string OnlyUnpaidChargeMovesMessage = "Only an unpaid card charge can move to another statement.";
    public const string LaterUnpaidStatementMessage = "Charges can only move to a later, unpaid statement.";
    public const string CashbackRangeMessage = "Cashback must be between 0 and the expense value, with at most 2 decimal places.";
    public const string CashbackWithoutBankMessage = "Cashback only applies to an expense paid from a bank with cashback on.";
    public const string OfferOnRefundMessage = "A refund can't have an offer end date.";
    public const string OfferOnCardChargeOnlyMessage = "Only a card charge can have a 0% offer.";
    public const string CardDoesNotTrackOffersMessage = "This card doesn't track 0% offers.";
    public const string OfferEndsAfterPurchaseMessage = "The offer must end after the purchase date.";
    public const string CardDoesNotTrackPendingMessage = "This card doesn't track pending charges.";
    public const string PendingOnUnpaidChargeOnlyMessage = "Only an unpaid card charge can be pending.";
    public const string NotPendingMessage = "This charge is not pending.";
    public const string RefundOnTrackedCardOnlyMessage = "Only a refund on a card that tracks part payments can be applied.";
    public const string RefundTargetNotAllowedMessage = "This refund can't be applied there.";

    public Guid Id { get; private set; }
    public DateOnly Date { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public Category Category { get; private set; } = null!;
    public Account? PaymentSourceAccount { get; private set; }
    public Account? CreditCard { get; private set; }
    public DateOnly? ChargeDate { get; private set; }
    public DateOnly? InvoiceDate { get; private set; }
    public decimal? RoundUpAmount { get; private set; }
    public decimal? CashbackAmount { get; private set; }
    public bool CountsAsTithe { get; private set; } = true;
    public Guid? OperationId { get; private set; }
    public DateOnly? ReportingMonth { get; private set; }
    public DateOnly? OfferEndDate { get; private set; }
    public bool IsPending { get; private set; }
    public IReadOnlyList<RefundTarget>? RefundTargets { get; private set; }

    public ExpensePaymentStatus PaymentStatus =>
        CreditCard is null ? ExpensePaymentStatus.ImmediatePayment
        : PaymentSourceAccount is null ? ExpensePaymentStatus.CreditCardCharge
        : ExpensePaymentStatus.CreditCardSettled;

    public decimal RoundUpSuggestion => ComputeRoundUpSuggestion(Value);

    public static decimal ComputeRoundUpSuggestion(decimal value) =>
        value <= 0 ? 0m : MoneyRounding.ToCents(Math.Ceiling(value) - value);

    /// <summary>
    /// <see cref="RoundUpSuggestion"/>, but only when it is actually offerable: no round-up already
    /// set, paid directly from a bank (not a credit-card charge), a positive value, and that bank
    /// itself supports round-up.
    /// </summary>
    public decimal? SuggestedRoundUpAmount =>
        RoundUpAmount is not null
        || PaymentStatus != ExpensePaymentStatus.ImmediatePayment
        || Value <= 0
        || PaymentSourceAccount?.RoundsUp != true
            ? null
            : RoundUpSuggestion;

    public decimal? SuggestedCashbackAmount =>
        IsPaidFromCashbackBank && Value > 0 ? PaymentSourceAccount!.Cashback!.SuggestionFor(Value) : null;

    public bool IsInvestment => Category.IsInvestment;

    public DateOnly ReportingDate =>
        ReportingMonth
        ?? (CreditCard is not null && InvoiceDate is not null
            ? InvoiceDate.Value
            : Date);

    public DateOnly ListingDate => InvoiceDate ?? ChargeDate ?? Date;

    private Expense() { }

    public static Expense Create(
        DateOnly date,
        string description,
        decimal value,
        Category category,
        Account? paymentSourceAccount,
        Account? creditCard,
        DateOnly? invoiceDate = null,
        bool countsAsTithe = true,
        Guid? operationId = null,
        DateOnly? reportingMonth = null)
    {
        ValidateFields(description, value);
        ValidatePaymentShape(paymentSourceAccount, creditCard);
        ActiveAccountRule.EnsureUsable(null, paymentSourceAccount);

        return new()
        {
            Id = Guid.NewGuid(),
            Date = date,
            Description = description,
            Value = value,
            Category = category,
            PaymentSourceAccount = paymentSourceAccount,
            CreditCard = creditCard,
            ChargeDate = creditCard is not null ? date : null,
            InvoiceDate = creditCard is not null ? FirstOfMonth(invoiceDate ?? StatementMonthOf(creditCard, date)) : null,
            CountsAsTithe = countsAsTithe,
            OperationId = operationId,
            ReportingMonth = reportingMonth is { } month ? FirstOfMonth(month) : null
        };
    }

    public void UpdateDetails(
        DateOnly date,
        string description,
        decimal value,
        Category category,
        Account? paymentSourceAccount,
        Account? creditCard,
        bool countsAsTithe = true)
    {
        ValidateFields(description, value);
        if (OfferEndDate is { } offerEnd)
        {
            EnsureOfferFits(offerEnd, date, value, paymentSourceAccount, creditCard, checkMinimum: value != Value);
        }

        if (IsPending)
        {
            EnsureCanBePending(value, paymentSourceAccount, creditCard);
        }

        var changesRefund = date != Date || value != Value || creditCard?.Id != CreditCard?.Id;

        if (PaymentStatus == ExpensePaymentStatus.CreditCardSettled)
        {
            if (paymentSourceAccount?.Id != PaymentSourceAccount?.Id || creditCard?.Id != CreditCard?.Id)
            {
                throw new ArgumentException(
                    "A settled expense's payment fields cannot be changed; unmark its card statement paid first.");
            }
        }
        else
        {
            ValidatePaymentShape(paymentSourceAccount, creditCard);
            ActiveAccountRule.EnsureUsable(PaymentSourceAccount, paymentSourceAccount);

            InvoiceDate = InvoiceDateAfterUpdate(date, creditCard);
            ChargeDate = creditCard is not null ? date : null;
            if (paymentSourceAccount?.Id != PaymentSourceAccount?.Id)
            {
                CashbackAmount = null;
            }

            PaymentSourceAccount = paymentSourceAccount;
            CreditCard = creditCard;
        }

        Date = date;
        Description = description;
        Value = value;
        Category = category;
        CountsAsTithe = countsAsTithe;
        if (changesRefund)
        {
            ClearRefundChoice();
        }
    }

    public void Relabel(string description, Category category)
    {
        ValidateFields(description, Value);
        Description = description;
        Category = category;
    }

    public DateOnly? InvoiceDateAfterUpdate(DateOnly date, Account? creditCard, DateOnly? requestedInvoiceDate = null)
    {
        if (creditCard is not null && requestedInvoiceDate is { } requested)
        {
            return FirstOfMonth(requested);
        }

        if (PaymentStatus == ExpensePaymentStatus.CreditCardSettled)
        {
            return InvoiceDate;
        }

        if (creditCard is null)
        {
            return null;
        }

        if (PaymentStatus != ExpensePaymentStatus.CreditCardCharge)
        {
            return StatementMonthOf(creditCard, date);
        }

        var currentCard = CreditCard!;
        var dateOrCardChanges = date != Date || creditCard.Id != currentCard.Id;
        return dateOrCardChanges && InvoiceMonthFollowsDate(currentCard) ? StatementMonthOf(creditCard, date) : InvoiceDate;
    }

    private bool InvoiceMonthFollowsDate(Account currentCard) =>
        InvoiceDate == FirstOfMonth(Date) || InvoiceDate == StatementMonthOf(currentCard, Date);

    private static DateOnly StatementMonthOf(Account creditCard, DateOnly date) =>
        creditCard.StatementSchedule?.StatementMonthOf(date) ?? FirstOfMonth(date);

    public bool ChangesLockedFields(
        DateOnly date, decimal value, Account? paymentSourceAccount, Account? creditCard, DateOnly? requestedInvoiceDate, decimal? roundUpAmount) =>
        date != Date
        || value != Value
        || paymentSourceAccount?.Id != PaymentSourceAccount?.Id
        || creditCard?.Id != CreditCard?.Id
        || InvoiceDateAfterUpdate(date, creditCard, requestedInvoiceDate) != InvoiceDate
        || roundUpAmount != RoundUpAmount;

    public void Settle(Account paymentSourceAccount, DateOnly paymentDate)
    {
        if (PaymentStatus != ExpensePaymentStatus.CreditCardCharge)
        {
            throw new ArgumentException("Only an unsettled credit card charge can be settled.");
        }

        paymentSourceAccount.EnsureCanPayBills();
        ActiveAccountRule.EnsureUsable(null, paymentSourceAccount);
        PaymentSourceAccount = paymentSourceAccount;
        Date = paymentDate;
    }

    public void Unsettle()
    {
        if (PaymentStatus != ExpensePaymentStatus.CreditCardSettled)
        {
            throw new ArgumentException("Only a settled credit card expense can be unsettled.");
        }

        PaymentSourceAccount = null;
        Date = ChargeDate!.Value;
    }

    public void MoveToStatement(DateOnly invoiceDate)
    {
        if (PaymentStatus != ExpensePaymentStatus.CreditCardCharge)
        {
            throw new ArgumentException(OnlyUnpaidChargeMovesMessage);
        }

        if (FirstOfMonth(invoiceDate) <= InvoiceDate)
        {
            throw new ArgumentException(LaterUnpaidStatementMessage);
        }

        EnsureCardIsActive(CreditCard!);
        InvoiceDate = FirstOfMonth(invoiceDate);
    }

    public void SetInvoiceDate(DateOnly invoiceDate)
    {
        if (PaymentStatus != ExpensePaymentStatus.CreditCardCharge)
        {
            throw new ArgumentException(
                "Invoice date can only be changed on an unsettled credit card charge.");
        }

        InvoiceDate = FirstOfMonth(invoiceDate);
    }

    public void SetRoundUpAmount(decimal? amount)
    {
        if (amount is null)
        {
            RoundUpAmount = null;
            return;
        }

        if (PaymentStatus != ExpensePaymentStatus.ImmediatePayment)
        {
            throw new ArgumentException(
                "Round-up only applies to an expense paid directly from a bank, not a credit-card charge.");
        }

        if (!PaymentSourceAccount!.RoundsUp)
        {
            throw new ArgumentException($"Bank '{PaymentSourceAccount!.Name}' does not support round-up.");
        }

        if (Value <= 0)
        {
            throw new ArgumentException("Round-up does not apply to a negative (reimbursement) expense.");
        }

        if (amount < MinRoundUpAmount || amount > MaxRoundUpAmount)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Round-up amount must be between £{MinRoundUpAmount:F2} and £{MaxRoundUpAmount:F2}."));
        }

        RoundUpAmount = amount;
    }

    public void SetCashbackAmount(decimal? amount)
    {
        if (amount is not { } cashback)
        {
            CashbackAmount = null;
            return;
        }

        if (cashback < 0 || cashback > Value || MoneyRounding.ToCents(cashback) != cashback)
        {
            throw new ArgumentException(CashbackRangeMessage);
        }

        if (cashback != CashbackAmount && !IsPaidFromCashbackBank)
        {
            throw new ArgumentException(CashbackWithoutBankMessage);
        }

        CashbackAmount = cashback;
    }

    public void SetOfferEndDate(DateOnly? endDate)
    {
        if (endDate is { } end)
        {
            EnsureOfferFits(end, Date, Value, PaymentSourceAccount, CreditCard, checkMinimum: OfferEndDate is null);
        }

        OfferEndDate = endDate;
    }

    public void SetPending(bool pending)
    {
        if (pending)
        {
            EnsureCanBePending(Value, PaymentSourceAccount, CreditCard);
        }

        IsPending = pending;
    }

    public void Confirm()
    {
        if (!IsPending)
        {
            throw new ArgumentException(NotPendingMessage);
        }

        EnsureCardIsActive(CreditCard!);
        IsPending = false;
    }

    public void DecideRefund(IReadOnlyCollection<RefundTarget> targets)
    {
        if (!IsRefundOnTrackedCard)
        {
            throw new ArgumentException(RefundOnTrackedCardOnlyMessage);
        }

        EnsureCardIsActive(CreditCard!);
        if (targets.Any(target => target.Amount > -Value) || targets.Sum(target => target.Amount) > -Value)
        {
            throw new ArgumentException(RefundLimitMessage(-Value));
        }

        if (targets.DistinctBy(target => (target.ChargeId, target.StatementMonth)).Count() != targets.Count)
        {
            throw new ArgumentException(RefundTargetNotAllowedMessage);
        }

        RefundTargets = [.. targets];
    }

    public void ClearRefundChoice() => RefundTargets = null;

    public static string RefundLimitMessage(decimal refundAmount) =>
        FormattableString.Invariant($"You can apply at most £{refundAmount:F2} of this refund.");

    private void EnsureCanBePending(decimal value, Account? paymentSourceAccount, Account? creditCard)
    {
        if (creditCard is null || paymentSourceAccount is not null || OperationId is not null || value < 0)
        {
            throw new ArgumentException(PendingOnUnpaidChargeOnlyMessage);
        }

        if (!creditCard.TracksPendingCharges)
        {
            throw new ArgumentException(CardDoesNotTrackPendingMessage);
        }
    }

    public static string OfferMinimumMessage(decimal minimumPurchase) =>
        FormattableString.Invariant($"0% offers on this card need a purchase of at least £{minimumPurchase:F2}.");

    private void EnsureOfferFits(
        DateOnly endDate, DateOnly purchaseDate, decimal value, Account? paymentSourceAccount, Account? creditCard, bool checkMinimum)
    {
        if (value < 0)
        {
            throw new ArgumentException(OfferOnRefundMessage);
        }

        if (creditCard is null || paymentSourceAccount is not null || OperationId is not null)
        {
            throw new ArgumentException(OfferOnCardChargeOnlyMessage);
        }

        if (creditCard.ZeroPercentOffers is not { } rule)
        {
            throw new ArgumentException(CardDoesNotTrackOffersMessage);
        }

        if (checkMinimum && !rule.Allows(value))
        {
            throw new ArgumentException(OfferMinimumMessage(rule.MinimumPurchase));
        }

        if (endDate <= purchaseDate)
        {
            throw new ArgumentException(OfferEndsAfterPurchaseMessage);
        }
    }

    private decimal? AppliedRefund => RefundTargets?.Sum(target => target.Amount);

    private bool IsPaidFromCashbackBank =>
        PaymentStatus == ExpensePaymentStatus.ImmediatePayment && PaymentSourceAccount?.EarnsCashback == true;

    public bool IsPotWithdrawalCharge => CreditCard is not null && OperationId is not null;

    public bool HasZeroPercentOffer => OfferEndDate is not null;

    public bool IsCardRefund => Value < 0 && PaymentStatus == ExpensePaymentStatus.CreditCardCharge;

    public bool IsRefundOnTrackedCard => IsCardRefund && CreditCard!.TracksPartPayments;

    public bool HasDecidedRefund => RefundTargets is not null;

    public decimal RefundNotApplied => -Value - AppliedRefund ?? 0m;

    public bool IsRefundAppliedTo(Guid chargeId) => RefundTargets?.Any(target => target.ChargeId == chargeId) == true;

    public bool IsDatedAfterClosingOf(DateOnly statementMonth) => statementMonth < StatementMonthOf(CreditCard!, Date);

    public Expense WithoutRefundAppliedTo(IReadOnlySet<Guid> chargeIds)
    {
        if (RefundTargets?.Any(AppliesToOneOfThem) != true)
        {
            return this;
        }

        var copy = (Expense)MemberwiseClone();
        copy.RefundTargets = RefundTargets.Where(target => !AppliesToOneOfThem(target)).ToList();
        return copy;

        bool AppliesToOneOfThem(RefundTarget target) => target.ChargeId is { } chargeId && chargeIds.Contains(chargeId);
    }

    public bool IsUnpaidChargeOn(Account card) =>
        PaymentStatus == ExpensePaymentStatus.CreditCardCharge && CreditCard!.Id == card.Id;

    public decimal ContributionTo(Account account) =>
        PaymentSourceAccount?.Id == account.Id ? -(Value + (RoundUpAmount ?? 0))
        : IsUnpaidChargeOn(account) ? AppliedRefund ?? -Value
        : RoundUpRoutedTo(account) + CashbackRoutedTo(account);

    public decimal RoundUpRoutedTo(Account account) =>
        RoutedTo(account, RoundUpAmount, bank => bank.RoundUpDestination);

    public decimal CashbackRoutedTo(Account account) =>
        RoutedTo(account, CashbackAmount, bank => bank.CashbackDestination);

    private decimal RoutedTo(Account account, decimal? amount, Func<Account, MoneyDestination?> destinationOf) =>
        amount is > 0m and var routed
        && account.Savings is not null
        && PaymentStatus == ExpensePaymentStatus.ImmediatePayment
        && destinationOf(PaymentSourceAccount!)?.IsAccount(account.Id) == true
            ? routed
            : 0m;

    private static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private static void ValidateFields(string description, decimal value)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Description is required.");
        }

        if (value == 0)
        {
            throw new ArgumentException("Value must not be zero.");
        }
    }

    private static void ValidatePaymentShape(Account? paymentSourceAccount, Account? creditCard)
    {
        if (paymentSourceAccount is null && creditCard is null)
        {
            throw new ArgumentException("An expense requires either a payment source or a card tag.");
        }

        if (paymentSourceAccount is not null && creditCard is not null)
        {
            throw new ArgumentException(
                "An expense cannot have both a payment source and a card tag; a settled expense is only produced by marking its card statement paid.");
        }

        if (creditCard is not null)
        {
            CardAccountRule.EnsureIsCard(creditCard);
            EnsureCardIsActive(creditCard);
        }

        paymentSourceAccount?.EnsureCanPay();
    }

    private static void EnsureCardIsActive(Account creditCard)
    {
        if (!creditCard.IsActive)
        {
            throw new ArgumentException(
                $"Credit card '{creditCard.Name}' is inactive and cannot be used for new entries.");
        }
    }
}
