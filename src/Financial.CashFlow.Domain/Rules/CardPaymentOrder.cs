using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Rules;

public enum CardStatementStatus
{
    Open,
    NothingDue,
    Paid,
    PaidLate,
    Unpaid,
    Overdue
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
    EarlierStatements,
    Credit
}

public enum CardRefundStatus
{
    NotDecided,
    Applied,
    PartlyApplied,
    NotApplied,
    Check
}

public sealed record CardStatementFigures(
    int Year,
    int Month,
    CardStatement? Statement,
    DateOnly ClosingDate,
    ResolvedDueDate? DueDate,
    CardStatementStatus Status,
    decimal AmountPaid = 0m,
    decimal? StatementBalance = null,
    decimal? StandardBalance = null,
    decimal? MinimumPayment = null,
    MinimumPaymentSource? MinimumPaymentSource = null,
    decimal? RequiredAmount = null,
    decimal? RemainingRequired = null,
    decimal StandardOwed = 0m)
{
    public bool ClosedBeforeTracking => Statement?.IsClosed == true;
    public bool IsShort => RemainingRequired > 0m;
    public bool IsCovered => Status is CardStatementStatus.Paid or CardStatementStatus.PaidLate;
    public bool AwaitsPayment => Status is CardStatementStatus.Open or CardStatementStatus.Unpaid or CardStatementStatus.Overdue;
    public decimal MinimumStillToPay => Math.Max(0m, (MinimumPayment ?? 0m) - AmountPaid);
    public decimal AmountToPay => Status == CardStatementStatus.Open ? Math.Max(0m, StandardBalance ?? 0m) : RemainingRequired ?? 0m;
}

public sealed record CardOfferFigures(
    Expense Charge, decimal Amount, decimal AmountPaid, decimal AmountOwed, DateOnly EndDate, CardOfferStatus Status)
{
    public bool IsOpen => Status is CardOfferStatus.Open or CardOfferStatus.EndingSoon;
}

public sealed record CardPaymentLine(
    CardPaymentLineKind Kind, decimal Amount, int? Year = null, int? Month = null, Expense? Offer = null, decimal? OfferOwedAfter = null);

public sealed record CardPaymentAllocation(Transfer Payment, IReadOnlyList<CardPaymentLine> Lines, IReadOnlyList<Expense> CoveredWithdrawals);

public sealed record CardRefundFigures(Expense Refund, decimal Excess)
{
    public decimal NotApplied => Refund.RefundNotApplied;

    public CardRefundStatus Status => Refund.RefundTargets switch
    {
        null => CardRefundStatus.NotDecided,
        { Count: 0 } => CardRefundStatus.NotApplied,
        _ when Excess > 0m => CardRefundStatus.Check,
        _ when NotApplied > 0m => CardRefundStatus.PartlyApplied,
        _ => CardRefundStatus.Applied
    };
}

public sealed record CardPaymentPicture(
    IReadOnlyList<CardStatementFigures> Statements,
    IReadOnlyList<CardOfferFigures> Offers,
    IReadOnlyList<CardPaymentAllocation> Payments,
    IReadOnlyList<CardRefundFigures> Refunds,
    decimal Credit,
    decimal EarlierStatementsOwed)
{
    public CardStatementFigures? NextToPay => Statements.FirstOrDefault(statement => statement.AmountToPay > 0m);

    public decimal OffersOwedOn(DateOnly date) => Offers.Where(offer => offer.Charge.Date <= date).Sum(offer => offer.AmountOwed);

    public decimal PaidTowardsOffer(Guid chargeId) => Offers.FirstOrDefault(offer => offer.Charge.Id == chargeId)?.AmountPaid ?? 0m;

    public bool CoversWithdrawal(Guid operationId) =>
        Payments.Any(allocation => allocation.CoveredWithdrawals.Any(charge => charge.OperationId == operationId));

    public bool StillOwes(Expense withdrawalCharge) =>
        !CoversWithdrawal(withdrawalCharge.OperationId!.Value)
        && Statements.Any(statement => statement.StandardOwed > 0m
            && statement.Year == withdrawalCharge.InvoiceDate!.Value.Year
            && statement.Month == withdrawalCharge.InvoiceDate.Value.Month);

    public IReadOnlyList<CardPaymentLine> LinesOf(Guid paymentId) =>
        Payments.FirstOrDefault(allocation => allocation.Payment.Id == paymentId)?.Lines ?? [];
}

public static class CardPaymentOrder
{
    public const int EndingSoonDays = 30;

    public static IReadOnlyList<Transfer> RecordedPaymentsOn(
        Account card, IEnumerable<Transfer> transfers, IEnumerable<CardStatement> statements)
    {
        var linked = StatementPaymentIds(statements);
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

    public static CardPaymentPicture JustBefore(
        Expense refund, IEnumerable<Expense> expenses, IReadOnlyCollection<CardStatement> statements, IEnumerable<Transfer> transfers)
    {
        var linked = StatementPaymentIds(statements);
        return For(
            refund.CreditCard!,
            expenses.Where(expense => expense.Id != refund.Id),
            statements,
            transfers.Where(transfer => transfer.Date != refund.Date || linked.Contains(transfer.Id)),
            refund.Date);
    }

    private static HashSet<Guid> StatementPaymentIds(IEnumerable<CardStatement> statements) =>
        statements.Select(statement => statement.PaymentTransferId).OfType<Guid>().ToHashSet();

    private static List<Expense> ChargesOn(Account card, IEnumerable<Expense> expenses) =>
        expenses.Where(expense => expense.IsUnpaidChargeOn(card) && expense.InvoiceDate is not null).ToList();

    private sealed class StatementState(
        int year,
        int month,
        DateOnly closingDate,
        DateOnly nextClosingDate,
        ResolvedDueDate? dueDate,
        CardStatement? stored,
        Transfer? linkedPayment)
    {
        public int Year { get; } = year;
        public int Month { get; } = month;
        public DateOnly ClosingDate { get; } = closingDate;
        public DateOnly NextClosingDate { get; } = nextClosingDate;
        public ResolvedDueDate? DueDate { get; } = dueDate;
        public CardStatement? Stored { get; } = stored;
        public Transfer? LinkedPayment { get; } = linkedPayment;
        public bool ClosedBeforeTracking => Stored?.IsClosed == true;
        public List<(DateOnly Date, decimal Value)> Items { get; } = [];
        public decimal Applied { get; set; }
        public bool IsClosed { get; set; }
        public decimal StatementBalance { get; set; }
        public decimal StandardAtClosing { get; set; }
        public decimal Minimum { get; set; }
        public MinimumPaymentSource MinimumSource { get; set; }
        public decimal Required { get; set; }
        public decimal Paid { get; set; }
        public decimal Remaining { get; set; }
        public decimal CreditedSinceClosing { get; set; }
        public decimal RefundedSinceClosing { get; set; }
        public DateOnly? ClearedOn { get; set; }
        public decimal UnusedCredit { get; set; }
        public decimal PreTrackingShortfall { get; set; }

        public decimal Total => Items.Sum(item => item.Value);

        public decimal StandardOwed => Total - Applied;

        public decimal RequiredAfterRefunds =>
            Math.Min(Math.Max(StandardAtClosing - RefundedSinceClosing, Minimum), StatementBalance);

        public decimal BalanceOn(DateOnly date) =>
            (IsClosed ? Total : Items.Where(item => item.Date <= date).Sum(item => item.Value)) - Applied;

        public decimal OwedOn(DateOnly date) => Math.Max(0m, BalanceOn(date));

        public decimal Take(DateOnly date, decimal money)
        {
            var amount = Math.Min(money, OwedOn(date));
            Applied += amount;
            return amount;
        }

        public decimal TakeRefund(DateOnly date, decimal money)
        {
            var amount = Take(date, money);
            if (IsClosed)
            {
                RefundedSinceClosing += amount;
            }

            return amount;
        }

        public bool IsOnTime(DateOnly date) => DueDate is not { } due || date <= due.Date;

        public bool IsInWindow(DateOnly date) => date <= (DueDate?.Date ?? NextClosingDate);

        public bool IsMissedOn(DateOnly date) => date > NextClosingDate && !IsInWindow(date);
    }

    private sealed class OfferState(Expense charge)
    {
        public Expense Charge { get; } = charge;
        public decimal Paid { get; set; }
        public decimal Owed => Math.Max(0m, Charge.Value - Paid);

        public decimal Take(decimal money)
        {
            var amount = Math.Min(money, Owed);
            Paid += amount;
            return amount;
        }
    }

    private sealed class RefundState(Expense refund)
    {
        public Expense Refund { get; } = refund;
        public decimal Excess { get; set; }
    }

    private sealed class CardPaymentWalk
    {
        private readonly Account _card;
        private readonly List<Transfer> _creditRefunds;
        private readonly DateOnly _today;
        private readonly List<StatementState> _statements;
        private readonly List<OfferState> _offers;
        private readonly List<RefundState> _refunds;
        private readonly List<CardPaymentAllocation> _allocations = [];
        private readonly List<Expense> _uncoveredWithdrawals;
        private decimal _credit;

        public CardPaymentWalk(Account card, List<Expense> charges, List<CardStatement> stored, List<Transfer> transfers, DateOnly today)
        {
            _card = card;
            _today = today;
            _creditRefunds = transfers.Where(transfer => transfer.SourceAccount.Id == card.Id && transfer.IsCreditRefund).ToList();
            _statements = BuildStatements(charges, stored, transfers);
            _offers = charges
                .Where(charge => charge.HasZeroPercentOffer)
                .OrderBy(charge => charge.OfferEndDate)
                .ThenBy(charge => charge.Date)
                .ThenBy(charge => charge.Id)
                .Select(charge => new OfferState(charge))
                .ToList();
            _refunds = charges
                .Where(charge => charge.IsCardRefund)
                .OrderBy(charge => charge.Id)
                .Select(charge => new RefundState(charge))
                .ToList();
            _uncoveredWithdrawals = charges.Where(charge => charge.IsPotWithdrawalCharge).ToList();
            AddStandardItems(charges);
            ComparePreTrackingPayments();
        }

        public CardPaymentPicture Run(IReadOnlyList<Transfer> payments)
        {
            foreach (var (_, _, action) in Events(payments).OrderBy(e => e.Date).ThenBy(e => e.Order))
            {
                action();
            }

            SpendCredit(_today);

            var figures = _statements.Select(Figures).ToList();
            return new(figures, OfferFigures(), _allocations, RefundFigures(), _credit, EarlierStatementsOwed());
        }

        private List<StatementState> BuildStatements(List<Expense> charges, List<CardStatement> stored, List<Transfer> transfers)
        {
            var months = charges.Select(charge => charge.InvoiceDate!.Value)
                .Concat(_creditRefunds.Select(refund => _card.StatementMonthOf(refund.Date)))
                .Concat(stored.Select(statement => new DateOnly(statement.Year, statement.Month, 1)))
                .ToList();
            if (months.Count == 0)
            {
                return [];
            }

            var last = new[] { months.Max(), _card.StatementMonthOf(_today) }.Max();
            var result = new List<StatementState>();
            for (var month = months.Min(); month <= last; month = month.AddMonths(1))
            {
                var storedStatement = stored.FirstOrDefault(statement => statement.Year == month.Year && statement.Month == month.Month);
                var next = month.AddMonths(1);
                result.Add(new StatementState(
                    month.Year,
                    month.Month,
                    ClosingDateOf(month),
                    ClosingDateOf(next),
                    CardDueDate.ResolveFor(_card, month.Year, month.Month, storedStatement),
                    storedStatement,
                    transfers.FirstOrDefault(transfer => transfer.Id == storedStatement?.PaymentTransferId)));
            }

            return result;
        }

        private void AddStandardItems(List<Expense> charges)
        {
            foreach (var charge in charges.Where(charge => charge is { HasZeroPercentOffer: false, HasDecidedRefund: false }))
            {
                StatementFor(charge.InvoiceDate!.Value)?.Items.Add((charge.Date, charge.Value));
            }
        }

        private void ComparePreTrackingPayments()
        {
            foreach (var statement in PreTrackingStatements())
            {
                var overpaid = (statement.LinkedPayment?.Amount ?? 0m) - statement.Total;
                statement.UnusedCredit = Math.Max(0m, overpaid);
                statement.PreTrackingShortfall = Math.Max(0m, -overpaid);
            }

            CoverPreTrackingShortfalls();
        }

        private void CoverPreTrackingShortfalls()
        {
            foreach (var statement in PreTrackingStatements())
            {
                foreach (var earlier in _statements.Where(other => other.ClosingDate <= statement.ClosingDate))
                {
                    var used = Math.Min(statement.PreTrackingShortfall, earlier.UnusedCredit);
                    earlier.UnusedCredit -= used;
                    statement.PreTrackingShortfall -= used;
                }
            }
        }

        private void AddUnusedCredit(StatementState statement)
        {
            _credit += statement.UnusedCredit;
            statement.UnusedCredit = 0m;
        }

        private IEnumerable<(DateOnly Date, int Order, Action Action)> Events(IReadOnlyList<Transfer> payments)
        {
            foreach (var statement in PreTrackingStatements())
            {
                var date = PaymentComparisonDateOf(statement);
                if (date <= _today)
                {
                    yield return (date, 0, () => AddPreTrackingCredit(statement, date));
                }
            }

            var appliedRefunds = _refunds.Where(state => state.Refund.RefundTargets is { Count: > 0 } && state.Refund.Date <= _today);
            foreach (var sameDay in appliedRefunds.GroupBy(state => state.Refund.Date))
            {
                yield return (sameDay.Key, 1, () => ApplyRefunds(sameDay.Key, sameDay));
            }

            foreach (var payment in payments)
            {
                yield return (payment.Date, 2, () => ApplyPayment(payment));
            }

            foreach (var refund in _creditRefunds.Where(refund => refund.Date <= _today))
            {
                yield return (refund.Date, 3, () => ApplyCreditRefund(refund));
            }

            foreach (var statement in _statements.Where(statement => statement.ClosingDate < _today && !statement.ClosedBeforeTracking))
            {
                yield return (statement.ClosingDate, 4, () => Close(statement));
            }
        }

        private void AddPreTrackingCredit(StatementState statement, DateOnly date)
        {
            AddUnusedCredit(statement);
            foreach (var closed in OrderedStatements(closed: true))
            {
                _credit = Pay(closed, date, _credit, null);
            }

            UpdateRemaining(date);
        }

        private void ApplyRefunds(DateOnly date, IEnumerable<RefundState> sameDay)
        {
            SpendCredit(date);
            foreach (var state in sameDay)
            {
                foreach (var target in state.Refund.RefundTargets!)
                {
                    ApplyRefundTarget(state, target, date);
                }
            }

            SpendRefundCredit(date);
        }

        private void SpendRefundCredit(DateOnly date)
        {
            foreach (var statement in OrderedStatements(closed: true))
            {
                _credit -= statement.TakeRefund(date, _credit);
            }

            SpendCredit(date);
        }

        private void ApplyRefundTarget(RefundState state, RefundTarget target, DateOnly date)
        {
            if (target.IsCardCredit)
            {
                _credit += target.Amount;
                return;
            }

            var excess = target.Amount - TakenBy(target, date);
            state.Excess += excess;
            _credit += excess;
        }

        private decimal TakenBy(RefundTarget target, DateOnly date)
        {
            if (target.ChargeId is { } chargeId)
            {
                return OffersOwedBy(date).FirstOrDefault(offer => offer.Charge.Id == chargeId)?.Take(target.Amount) ?? 0m;
            }

            return StatementFor(target.StatementMonth!.Value) is { ClosedBeforeTracking: false } statement
                ? statement.TakeRefund(date, target.Amount)
                : 0m;
        }

        private void SpendCredit(DateOnly date)
        {
            _credit = Apply(date, _credit, null);
            UpdateRemaining(date);
        }

        private void ApplyPayment(Transfer payment)
        {
            SpendCredit(payment.Date);
            CountTowardsStatements(payment);
            var lines = new List<CardPaymentLine>();
            var left = Apply(payment.Date, payment.Amount, lines);
            if (left > 0m)
            {
                lines.Add(new(CardPaymentLineKind.Credit, left));
                _credit += left;
            }

            _allocations.Add(new(payment, lines, CoverWithdrawals(payment.Date)));
            UpdateRemaining(payment.Date);
        }

        private List<Expense> CoverWithdrawals(DateOnly date)
        {
            var covered = _uncoveredWithdrawals.Where(charge => charge.Date <= date && OwesNothingOn(charge.InvoiceDate!.Value, date)).ToList();
            _uncoveredWithdrawals.RemoveAll(covered.Contains);
            return covered;
        }

        private bool OwesNothingOn(DateOnly month, DateOnly date) =>
            StatementFor(month) is { ClosedBeforeTracking: false } statement && statement.OwedOn(date) == 0m;

        private void CountTowardsStatements(Transfer payment)
        {
            var left = payment.Amount;
            var statementTakingTheRest = StatementTakingTheRestOn(payment.Date);
            foreach (var statement in OrderedStatements(closed: true))
            {
                var amount = Math.Min(left, statement.Remaining);
                statement.Paid += amount;
                statement.Remaining -= amount;
                left -= amount;
            }

            if (statementTakingTheRest is not null)
            {
                statementTakingTheRest.Paid += left;
            }
        }

        private void UpdateRemaining(DateOnly date)
        {
            foreach (var statement in OrderedStatements(closed: true))
            {
                var most = statement.Remaining == 0m ? 0m : MostItCanAskOn(statement, date);
                statement.Remaining = Math.Max(0m, Math.Min(statement.Remaining, most));
                if (statement.Remaining == 0m)
                {
                    statement.ClearedOn ??= date;
                }
            }
        }

        private decimal MostItCanAskOn(StatementState statement, DateOnly date)
        {
            var shortfall = statement.RequiredAfterRefunds - statement.Paid - (statement.IsMissedOn(date) ? statement.CreditedSinceClosing : 0m);
            var stillOwed = OrderedStatements(closed: true)
                .Where(other => other.ClosingDate <= statement.ClosingDate)
                .Sum(other => other.OwedOn(date)) + OffersOwedOn(statement.ClosingDate);
            return Math.Min(shortfall, stillOwed);
        }

        private StatementState? StatementTakingTheRestOn(DateOnly date)
        {
            var closed = OrderedStatements(closed: true).ToList();
            return closed.FirstOrDefault(statement => statement.Remaining > 0m && !statement.IsMissedOn(date))
                ?? closed.FirstOrDefault(statement => statement.IsInWindow(date));
        }

        private void ApplyCreditRefund(Transfer refund)
        {
            var fromCredit = Math.Min(_credit, refund.Amount);
            _credit -= fromCredit;
            var notFromCredit = refund.Amount - fromCredit;
            if (notFromCredit == 0m || StatementFor(_card.StatementMonthOf(refund.Date)) is not { } statement)
            {
                return;
            }

            if (statement.ClosedBeforeTracking)
            {
                statement.PreTrackingShortfall += notFromCredit;
                CoverPreTrackingShortfalls();
            }
            else
            {
                statement.Items.Add((refund.Date, notFromCredit));
            }
        }

        private void Close(StatementState statement)
        {
            var overpaid = statement.Applied - statement.Total;
            if (overpaid > 0m)
            {
                statement.UnusedCredit = overpaid;
                CoverPreTrackingShortfalls();
                AddUnusedCredit(statement);
                statement.Applied = statement.Total;
            }

            statement.IsClosed = true;
            _credit = Apply(statement.ClosingDate.AddDays(1), _credit, null);
            statement.StandardAtClosing = statement.OwedOn(statement.ClosingDate);
            statement.CreditedSinceClosing = 0m;
            statement.StatementBalance = ClosedStandardOwedOn(statement.ClosingDate) + OffersOwedOn(statement.ClosingDate);
            (statement.Minimum, statement.MinimumSource) = statement.Stored?.MinimumPayment is { } typed
                ? (typed, MinimumPaymentSource.FromStatement)
                : (_card.MinimumPayment?.Estimate(statement.StatementBalance) ?? 0m, MinimumPaymentSource.Estimated);
            statement.Required = statement.RequiredAfterRefunds;
            statement.Remaining = statement.Required;
            UpdateRemaining(statement.ClosingDate.AddDays(1));
        }

        private decimal Apply(DateOnly date, decimal money, List<CardPaymentLine>? lines)
        {
            foreach (var statement in OrderedStatements(closed: true))
            {
                money = Pay(statement, date, money, lines);
            }

            foreach (var offer in OffersOwedBy(date))
            {
                var amount = offer.Take(money);
                money -= amount;
                if (amount > 0m)
                {
                    lines?.Add(new(CardPaymentLineKind.Offer, amount, Offer: offer.Charge, OfferOwedAfter: offer.Owed));
                }
            }

            foreach (var statement in OrderedStatements(closed: false))
            {
                money = Pay(statement, date, money, lines);
            }

            return PayEarlierStatements(date, money, lines);
        }

        private decimal PayEarlierStatements(DateOnly date, decimal money, List<CardPaymentLine>? lines)
        {
            var left = money;
            foreach (var statement in PreTrackingStatements().Where(statement => PaymentComparisonDateOf(statement) <= date))
            {
                var amount = Math.Min(left, statement.PreTrackingShortfall);
                statement.PreTrackingShortfall -= amount;
                left -= amount;
            }

            if (left < money)
            {
                lines?.Add(new(CardPaymentLineKind.EarlierStatements, money - left));
            }

            return left;
        }

        private static decimal Pay(StatementState statement, DateOnly date, decimal money, List<CardPaymentLine>? lines)
        {
            var amount = statement.Take(date, money);
            if (amount == 0m)
            {
                return money;
            }

            if (lines is null)
            {
                statement.CreditedSinceClosing += amount;
            }

            var kind = statement.IsClosed ? CardPaymentLineKind.Statement : CardPaymentLineKind.NewPurchases;
            lines?.Add(new(kind, amount, statement.Year, statement.Month));
            return money - amount;
        }

        private IEnumerable<StatementState> OrderedStatements(bool closed) =>
            _statements.Where(statement => !statement.ClosedBeforeTracking && statement.IsClosed == closed);

        private IEnumerable<StatementState> PreTrackingStatements() => _statements.Where(statement => statement.ClosedBeforeTracking);

        private IEnumerable<OfferState> OffersOwedBy(DateOnly date) =>
            _offers.Where(offer => offer.Owed > 0m && offer.Charge.Date <= date);

        private decimal ClosedStandardOwedOn(DateOnly date) => OrderedStatements(closed: true).Sum(statement => statement.OwedOn(date));

        private decimal OffersOwedOn(DateOnly date) => _offers.Where(offer => offer.Charge.Date <= date).Sum(offer => offer.Owed);

        private decimal EarlierStatementsOwed() => _statements.Sum(statement => statement.PreTrackingShortfall);

        private List<CardOfferFigures> OfferFigures() =>
            _offers
                .Select(offer => new CardOfferFigures(
                    offer.Charge, offer.Charge.Value, offer.Paid, offer.Owed, offer.Charge.OfferEndDate!.Value, OfferStatus(offer)))
                .ToList();

        private List<CardRefundFigures> RefundFigures() =>
            _refunds
                .Where(state => StatementFor(state.Refund.InvoiceDate!.Value) is not { ClosedBeforeTracking: true })
                .Select(state => new CardRefundFigures(state.Refund, state.Excess))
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

        private static DateOnly PaymentComparisonDateOf(StatementState statement) =>
            statement.Items
                .Select(item => item.Date)
                .Append(statement.LinkedPayment?.Date ?? statement.Stored!.SettledOn ?? statement.ClosingDate)
                .Max();

        private StatementState? StatementFor(DateOnly month) =>
            _statements.FirstOrDefault(statement => statement.Year == month.Year && statement.Month == month.Month);

        private DateOnly ClosingDateOf(DateOnly month) =>
            _card.StatementSchedule?.ClosingDate(month.Year, month.Month) ?? month.AddMonths(1).AddDays(-1);

        private CardStatementFigures Figures(StatementState statement)
        {
            if (statement.ClosedBeforeTracking)
            {
                return FiguresOf(statement, CardStatementStatus.Paid) with { AmountPaid = statement.LinkedPayment?.Amount ?? 0m };
            }

            if (!statement.IsClosed)
            {
                return FiguresOf(statement, CardStatementStatus.Open) with
                {
                    StandardBalance = statement.BalanceOn(_today),
                    StandardOwed = statement.StandardOwed
                };
            }

            return FiguresOf(statement, ClosedStatus(statement)) with
            {
                AmountPaid = statement.Paid,
                StatementBalance = statement.StatementBalance,
                StandardBalance = statement.StandardAtClosing,
                MinimumPayment = statement.Minimum,
                MinimumPaymentSource = statement.MinimumSource,
                RequiredAmount = statement.Required,
                RemainingRequired = statement.Remaining,
                StandardOwed = statement.StandardOwed
            };
        }

        private static CardStatementFigures FiguresOf(StatementState statement, CardStatementStatus status) =>
            new(statement.Year, statement.Month, statement.Stored, statement.ClosingDate, statement.DueDate, status);

        private CardStatementStatus ClosedStatus(StatementState statement)
        {
            if (statement.Required == 0m)
            {
                return CardStatementStatus.NothingDue;
            }

            if (statement.ClearedOn is { } clearedOn)
            {
                return statement.IsOnTime(clearedOn) ? CardStatementStatus.Paid : CardStatementStatus.PaidLate;
            }

            return statement.IsOnTime(_today) ? CardStatementStatus.Unpaid : CardStatementStatus.Overdue;
        }
    }
}
