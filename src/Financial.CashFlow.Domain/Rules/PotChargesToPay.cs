using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;

namespace Financial.CashFlow.Domain.Rules;

public static class PotChargesToPay
{
    public static IReadOnlyList<Expense> On(
        Account card,
        IReadOnlyCollection<Expense> expenses,
        IReadOnlyCollection<CardStatement> statements,
        IReadOnlyCollection<Transfer> transfers,
        DateOnly today,
        CardPaymentPicture? picture = null)
    {
        var unpaid = CardChargeFilter.ChargesFor(expenses, card)
            .Where(charge => charge.IsPotWithdrawalCharge && charge.IsUnpaidChargeOn(card) && !CardChargeFilter.IsOnPaidStatement(charge, statements))
            .ToList();
        if (unpaid.Count == 0)
        {
            return unpaid;
        }

        if (!card.TracksPartPayments)
        {
            return OnUnpaidStatements(unpaid, CardStatementLedger.For(card, expenses, statements, transfers, today.Year, today.Month));
        }

        picture ??= CardPaymentOrder.For(card, expenses, statements, transfers, today);
        return unpaid.Where(picture.StillOwes).ToList();
    }

    private static List<Expense> OnUnpaidStatements(IEnumerable<Expense> charges, IEnumerable<CardStatementLedgerMonth> ledger)
    {
        var unpaidMonths = ledger.Where(row => row.IsUnpaid).Select(row => (row.Year, row.Month)).ToHashSet();
        return charges.Where(charge => unpaidMonths.Contains((charge.InvoiceDate!.Value.Year, charge.InvoiceDate.Value.Month))).ToList();
    }
}
