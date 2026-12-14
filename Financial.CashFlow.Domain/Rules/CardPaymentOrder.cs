using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;

namespace Financial.CashFlow.Domain.Rules;

public enum CardStatementStatus
{
    Open,
    NothingDue,
    Paid,
    PaidLate,
    Unpaid,
    Overdue,
    Settled
}

public enum MinimumPaymentSource
{
    Estimated,
    FromStatement
}

public enum CardOfferStatus
{
    Open,
    EndingSoon,
    PaidOff,
    EndedUnpaid
}

public enum CardPaymentLineKind
{
    Statement,
    Offer,
    NewPurchases,
    Credit
}

public sealed record CardStatementFigures(
    int Year,
    int Month,
    CardStatement? Statement,
    DateOnly ClosingDate,
    ResolvedDueDate? DueDate,
    bool ClosedBeforeTracking,
    decimal? StatementBalance,
    decimal? StandardBalance,
    decimal? MinimumPayment,
    MinimumPaymentSource? MinimumPaymentSource,
    decimal? RequiredAmount,
    decimal AmountPaid,
    decimal? RemainingRequired,
    CardStatementStatus Status)
{
    public bool IsShort => RemainingRequired > 0m;
}

public sealed record CardOfferFigures(
    Expense Charge, decimal Amount, decimal AmountPaid, decimal AmountOwed, DateOnly EndDate, CardOfferStatus Status);

public sealed record CardPaymentLine(
    CardPaymentLineKind Kind, decimal Amount, int? Year = null, int? Month = null, Expense? Offer = null, decimal? OfferOwedAfter = null);

public sealed record CardPaymentAllocation(Transfer Payment, IReadOnlyList<CardPaymentLine> Lines);

public sealed record CardPaymentPicture(
    IReadOnlyList<CardStatementFigures> Statements,
    IReadOnlyList<CardOfferFigures> Offers,
    IReadOnlyList<CardPaymentAllocation> Payments,
    decimal Credit,
    decimal TotalOwed);

public static class CardPaymentOrder
{
    public const int EndingSoonDays = 30;

    public static IReadOnlyList<Transfer> RecordedPaymentsOn(
        Account card, IEnumerable<Transfer> transfers, IEnumerable<CardStatement> statements)
    {
        var linked = statements.Select(statement => statement.PaymentTransferId).OfType<Guid>().ToHashSet();
        return transfers
            .Where(transfer => transfer.DestinationAccount.Id == card.Id
                && TransferPairRules.StatementPayment.Allows(transfer.SourceAccount, transfer.DestinationAccount)
                && !linked.Contains(transfer.Id))
            .ToList();
    }

    public static CardPaymentPicture For(
        Account card, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements, IEnumerable<Transfer> transfers, DateOnly today)
    {
        var statementList = statements.Where(statement => statement.CreditCard.Id == card.Id).ToList();
        var transferList = transfers.ToList();
        var walk = new CardPaymentWalk(card, ChargesOn(card, expenses), statementList, transferList, today);
        var payments = RecordedPaymentsOn(card, transferList, statementList)
            .Where(payment => payment.Date <= today)
            .OrderBy(payment => payment.Date)
            .ThenBy(payment => payment.Id)
            .ToList();
        return walk.Run(payments);
    }

    private static List<Expense> ChargesOn(Account card, IEnumerable<Expense> expenses) =>
        expenses.Where(expense => expense.IsUnpaidChargeOn(card) && expense.InvoiceDate is not null).ToList();

    private sealed class StatementState(int year, int month, DateOnly closingDate, CardStatement? stored)
    {
        public int Year { get; } = year;
        public int Month { get; } = month;
        public DateOnly ClosingDate { get; } = closingDate;
        public CardStatement? Stored { get; } = stored;
        public bool ClosedBeforeTracking => Stored?.IsClosed == true;
        public List<(DateOnly Date, decimal Value)> Items { get; } = [];
        public decimal Applied { get; set; }
        public bool IsClosed { get; set; }
        public decimal? StatementBalance { get; set; }
        public decimal? StandardAtClosing { get; set; }

        public decimal Total => Items.Sum(item => item.Value);

        public decimal BalanceOn(DateOnly date) =>
            (IsClosed ? Total : Items.Where(item => item.Date <= date).Sum(item => item.Value)) - Applied;

        public decimal OwedOn(DateOnly date) => Math.Max(0m, BalanceOn(date));
    }

    private sealed class OfferState(Expense charge)
    {
        public Expense Charge { get; } = charge;
        public decimal Paid { get; set; }
        public decimal Owed => Math.Max(0m, Charge.Value - Paid);
    }

    private sealed class CardPaymentWalk
    {
        private readonly Account _card;
        private readonly List<Expense> _charges;
        private readonly List<Transfer> _transfers;
        private readonly DateOnly _today;
        private readonly List<StatementState> _statements;
        private readonly List<OfferState> _offers;
        private readonly List<CardPaymentAllocation> _allocations = [];
        private decimal _credit;

        public CardPaymentWalk(Account card, List<Expense> charges, List<CardStatement> stored, List<Transfer> transfers, DateOnly today)
        {
            _card = card;
            _charges = charges;
            _transfers = transfers;
            _today = today;
            _statements = BuildStatements(charges, stored);
            _offers = charges.Where(charge => charge.HasZeroPercentOffer).Select(charge => new OfferState(charge)).ToList();
            AddStandardItems();
        }

        public CardPaymentPicture Run(IReadOnlyList<Transfer> payments)
        {
            foreach (var (_, _, action) in Events(payments).OrderBy(e => e.Date).ThenBy(e => e.Order))
            {
                action();
            }

            _credit = Apply(_today, _credit, null);

            var figures = new StatementFiguresBuilder(_card, _statements, payments, LinkedPayment, _today).Build();
            return new(figures, OfferFigures(), _allocations, _credit, TotalOwed());
        }

        private List<StatementState> BuildStatements(List<Expense> charges, List<CardStatement> stored)
        {
            var months = charges.Select(charge => charge.InvoiceDate!.Value)
                .Concat(CreditRefunds().Select(refund => StatementMonthOf(refund.Date)))
                .Concat(stored.Select(statement => new DateOnly(statement.Year, statement.Month, 1)))
                .ToList();
            if (months.Count == 0)
            {
                return [];
            }

            var last = new[] { months.Max(), StatementMonthOf(_today) }.Max();
            var result = new List<StatementState>();
            for (var month = months.Min(); month <= last; month = month.AddMonths(1))
            {
                var storedStatement = stored.FirstOrDefault(statement => statement.Year == month.Year && statement.Month == month.Month);
                result.Add(new StatementState(month.Year, month.Month, ClosingDateOf(_card, month.Year, month.Month), storedStatement));
            }

            return result;
        }

        private void AddStandardItems()
        {
            foreach (var charge in _charges.Where(charge => !charge.HasZeroPercentOffer))
            {
                var statement = StatementFor(charge.InvoiceDate!.Value);
                if (statement is { ClosedBeforeTracking: false })
                {
                    statement.Items.Add((charge.Date, charge.Value));
                }
            }
        }

        private IEnumerable<(DateOnly Date, int Order, Action Action)> Events(IReadOnlyList<Transfer> payments)
        {
            foreach (var statement in _statements.Where(statement => statement.ClosedBeforeTracking && CreditDateOf(statement) <= _today))
            {
                yield return (CreditDateOf(statement), 0, () => _credit += CreditCarriedBy(statement));
            }

            foreach (var payment in payments)
            {
                yield return (payment.Date, 1, () => ApplyPayment(payment));
            }

            foreach (var refund in CreditRefunds().Where(refund => refund.Date <= _today))
            {
                yield return (refund.Date, 2, () => ApplyCreditRefund(refund));
            }

            foreach (var statement in _statements.Where(statement => statement.ClosingDate < _today && !statement.ClosedBeforeTracking))
            {
                yield return (statement.ClosingDate, 3, () => Close(statement));
            }
        }

        private void ApplyPayment(Transfer payment)
        {
            _credit = Apply(payment.Date, _credit, null);
            var lines = new List<CardPaymentLine>();
            var left = Apply(payment.Date, payment.Amount, lines);
            if (left > 0m)
            {
                lines.Add(new(CardPaymentLineKind.Credit, left));
                _credit += left;
            }

            _allocations.Add(new(payment, lines));
        }

        private void ApplyCreditRefund(Transfer refund)
        {
            var fromCredit = Math.Min(_credit, refund.Amount);
            _credit -= fromCredit;
            if (refund.Amount > fromCredit && StatementFor(StatementMonthOf(refund.Date)) is { ClosedBeforeTracking: false } statement)
            {
                statement.Items.Add((refund.Date, refund.Amount - fromCredit));
            }
        }

        private void Close(StatementState statement)
        {
            var overpaid = statement.Applied - statement.Total;
            if (overpaid > 0m)
            {
                _credit += overpaid;
                statement.Applied = statement.Total;
            }

            statement.IsClosed = true;
            _credit = Apply(statement.ClosingDate.AddDays(1), _credit, null);
            statement.StandardAtClosing = statement.OwedOn(statement.ClosingDate);
            statement.StatementBalance = ClosedStandardOwed() + OffersOwedOn(statement.ClosingDate);
        }

        private decimal Apply(DateOnly date, decimal money, List<CardPaymentLine>? lines)
        {
            foreach (var statement in OrderedStatements(closed: true))
            {
                money = Pay(statement, date, money, CardPaymentLineKind.Statement, lines);
            }

            foreach (var offer in OffersOwedBy(date))
            {
                var amount = Math.Min(money, offer.Owed);
                offer.Paid += amount;
                money -= amount;
                if (amount > 0m)
                {
                    lines?.Add(new(CardPaymentLineKind.Offer, amount, Offer: offer.Charge, OfferOwedAfter: offer.Owed));
                }
            }

            foreach (var statement in OrderedStatements(closed: false))
            {
                money = Pay(statement, date, money, CardPaymentLineKind.NewPurchases, lines);
            }

            return money;
        }

        private static decimal Pay(
            StatementState statement, DateOnly date, decimal money, CardPaymentLineKind kind, List<CardPaymentLine>? lines)
        {
            var amount = Math.Min(money, statement.OwedOn(date));
            if (amount <= 0m)
            {
                return money;
            }

            statement.Applied += amount;
            lines?.Add(new(kind, amount, statement.Year, statement.Month));
            return money - amount;
        }

        private IEnumerable<StatementState> OrderedStatements(bool closed) =>
            _statements.Where(statement => !statement.ClosedBeforeTracking && statement.IsClosed == closed);

        private IEnumerable<OfferState> OffersOwedBy(DateOnly date) =>
            _offers
                .Where(offer => offer.Owed > 0m && offer.Charge.Date <= date)
                .OrderBy(offer => offer.Charge.OfferEndDate)
                .ThenBy(offer => offer.Charge.Date)
                .ThenBy(offer => offer.Charge.Id);

        private decimal ClosedStandardOwed() => OrderedStatements(closed: true).Sum(statement => statement.OwedOn(_today));

        private decimal OffersOwedOn(DateOnly date) => _offers.Where(offer => offer.Charge.Date <= date).Sum(offer => offer.Owed);

        private decimal TotalOwed() =>
            _statements.Where(statement => !statement.ClosedBeforeTracking).Sum(statement => statement.BalanceOn(_today))
            + _offers.Sum(offer => offer.Owed)
            - _credit;

        private List<CardOfferFigures> OfferFigures() =>
            _offers
                .Select(offer => new CardOfferFigures(
                    offer.Charge, offer.Charge.Value, offer.Paid, offer.Owed, offer.Charge.OfferEndDate!.Value, OfferStatus(offer)))
                .ToList();

        private CardOfferStatus OfferStatus(OfferState offer)
        {
            var endDate = offer.Charge.OfferEndDate!.Value;
            if (offer.Owed == 0m)
            {
                return CardOfferStatus.PaidOff;
            }

            if (endDate < _today)
            {
                return CardOfferStatus.EndedUnpaid;
            }

            return endDate.DayNumber - _today.DayNumber <= EndingSoonDays ? CardOfferStatus.EndingSoon : CardOfferStatus.Open;
        }

        private decimal CreditCarriedBy(StatementState statement) =>
            Math.Max(0m, (LinkedPayment(statement)?.Amount ?? 0m) - StandardChargesOf(statement).Sum(charge => charge.Value));

        private DateOnly CreditDateOf(StatementState statement) =>
            StandardChargesOf(statement)
                .Select(charge => charge.Date)
                .Append(LinkedPayment(statement)?.Date ?? statement.Stored!.SettledOn ?? statement.ClosingDate)
                .Max();

        private IEnumerable<Expense> StandardChargesOf(StatementState statement) =>
            _charges.Where(charge => !charge.HasZeroPercentOffer
                && charge.InvoiceDate!.Value.Year == statement.Year
                && charge.InvoiceDate.Value.Month == statement.Month);

        private Transfer? LinkedPayment(StatementState statement) =>
            _transfers.FirstOrDefault(transfer => transfer.Id == statement.Stored?.PaymentTransferId);

        private IEnumerable<Transfer> CreditRefunds() =>
            _transfers.Where(transfer => transfer.SourceAccount.Id == _card.Id && transfer.IsCreditRefund);

        private StatementState? StatementFor(DateOnly month) =>
            _statements.FirstOrDefault(statement => statement.Year == month.Year && statement.Month == month.Month);

        private DateOnly StatementMonthOf(DateOnly date) =>
            _card.StatementSchedule?.StatementMonthOf(date) ?? new DateOnly(date.Year, date.Month, 1);
    }

    private sealed class StatementFiguresBuilder(
        Account card,
        List<StatementState> statements,
        IReadOnlyList<Transfer> payments,
        Func<StatementState, Transfer?> linkedPayment,
        DateOnly today)
    {
        private readonly Dictionary<StatementState, (decimal Total, decimal ByDueDate)> _paid = [];

        public List<CardStatementFigures> Build()
        {
            CountPayments();
            return statements.Select(Figures).ToList();
        }

        private void CountPayments()
        {
            foreach (var payment in payments)
            {
                if (CountedTowards(payment.Date) is not { } statement)
                {
                    continue;
                }

                var (total, byDueDate) = PaidTowards(statement);
                var onTime = DueDateOf(statement) is not { } due || payment.Date <= due;
                _paid[statement] = (total + payment.Amount, byDueDate + (onTime ? payment.Amount : 0m));
            }
        }

        private StatementState? CountedTowards(DateOnly date)
        {
            var candidates = statements
                .Where(statement => statement.IsClosed && statement.ClosingDate < date)
                .Where(statement => IsInWindow(statement, date) || (date <= NextClosingDate(statement) && IsShort(statement)))
                .ToList();
            return candidates.FirstOrDefault(IsShort) ?? candidates.FirstOrDefault(statement => IsInWindow(statement, date));
        }

        private bool IsInWindow(StatementState statement, DateOnly date) => date <= (DueDateOf(statement) ?? NextClosingDate(statement));

        private bool IsShort(StatementState statement) => PaidTowards(statement).Total < RequiredAmount(statement);

        private (decimal Total, decimal ByDueDate) PaidTowards(StatementState statement) => _paid.GetValueOrDefault(statement);

        private CardStatementFigures Figures(StatementState statement)
        {
            var dueDate = CardDueDate.ResolveFor(card, statement.Year, statement.Month, statement.Stored);
            var figures = new CardStatementFigures(
                statement.Year, statement.Month, statement.Stored, statement.ClosingDate, dueDate, statement.ClosedBeforeTracking,
                null, null, null, null, null, 0m, null, CardStatementStatus.Open);

            if (statement.ClosedBeforeTracking)
            {
                return figures with
                {
                    AmountPaid = linkedPayment(statement)?.Amount ?? 0m,
                    Status = statement.Stored!.IsSettled ? CardStatementStatus.Settled : CardStatementStatus.Paid
                };
            }

            return statement.IsClosed ? ClosedFigures(statement, figures) : figures with { StandardBalance = statement.BalanceOn(today) };
        }

        private CardStatementFigures ClosedFigures(StatementState statement, CardStatementFigures figures)
        {
            var (minimum, source) = MinimumOf(statement);
            var required = RequiredAmount(statement);
            var (paid, byDueDate) = PaidTowards(statement);
            return figures with
            {
                StatementBalance = statement.StatementBalance,
                StandardBalance = statement.StandardAtClosing,
                MinimumPayment = minimum,
                MinimumPaymentSource = source,
                RequiredAmount = required,
                AmountPaid = paid,
                RemainingRequired = Math.Max(0m, required - paid),
                Status = Status(statement, required, paid, byDueDate)
            };
        }

        private CardStatementStatus Status(StatementState statement, decimal required, decimal paid, decimal byDueDate)
        {
            if (required == 0m)
            {
                return CardStatementStatus.NothingDue;
            }

            if (byDueDate >= required)
            {
                return CardStatementStatus.Paid;
            }

            if (paid >= required)
            {
                return CardStatementStatus.PaidLate;
            }

            return DueDateOf(statement) is { } due && due < today ? CardStatementStatus.Overdue : CardStatementStatus.Unpaid;
        }

        private decimal RequiredAmount(StatementState statement)
        {
            var balance = statement.StatementBalance ?? 0m;
            return Math.Min(Math.Max(statement.StandardAtClosing ?? 0m, MinimumOf(statement).Amount), balance);
        }

        private (decimal Amount, MinimumPaymentSource Source) MinimumOf(StatementState statement) =>
            statement.Stored?.MinimumPayment is { } typed
                ? (typed, MinimumPaymentSource.FromStatement)
                : (card.MinimumPayment?.Estimate(statement.StatementBalance ?? 0m) ?? 0m, MinimumPaymentSource.Estimated);

        private DateOnly? DueDateOf(StatementState statement) =>
            CardDueDate.ResolveFor(card, statement.Year, statement.Month, statement.Stored)?.Date;

        private DateOnly NextClosingDate(StatementState statement)
        {
            var next = new DateOnly(statement.Year, statement.Month, 1).AddMonths(1);
            return ClosingDateOf(card, next.Year, next.Month);
        }
    }

    private static DateOnly ClosingDateOf(Account card, int year, int month) =>
        card.StatementSchedule?.ClosingDate(year, month) ?? new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
}
