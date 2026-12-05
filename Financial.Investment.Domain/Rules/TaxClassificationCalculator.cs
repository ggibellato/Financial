using System;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Domain.Rules;

public static class TaxClassificationCalculator
{
    public static TaxClassification CalculateForRealisedGain(RealisedGain record, DateTimeOffset createdAt) =>
        TaxClassification.CreateForRealisedGain(
            record.Id, ForCurrency(record.Currency), record.TaxYear, record.Proceeds, record.CostBasis, record.GainLoss, createdAt);

    public static TaxClassification CalculateForCredit(Credit credit, DateTimeOffset createdAt)
    {
        var jurisdiction = ForCurrency(credit.Currency);
        var taxYear = TaxYearCalculator.Calculate(credit.Date, credit.Currency.ToString());
        return TaxClassification.CreateForCredit(
            credit.Id, jurisdiction, taxYear, ForCreditType(credit.Type),
            credit.Value, credit.Withheld, credit.NetAmount, createdAt);
    }

    public static TaxClassification CalculateForCorporateAction(CorporateAction record, Currency currency, DateTimeOffset createdAt)
    {
        if (!record.IsReceivingRole)
        {
            throw new InvalidOperationException(
                $"CalculateForCorporateAction requires a {CorporateAction.CorporateActionType.Merger}/{CorporateAction.CorporateActionRole.Target} " +
                $"or {CorporateAction.CorporateActionType.SpinOff}/{CorporateAction.CorporateActionRole.New} record; " +
                $"corporate action {record.Id} is {record.Type}/{record.Role?.ToString() ?? "none"}.");
        }

        var jurisdiction = ForCurrency(currency);
        var taxYear = TaxYearCalculator.Calculate(record.EffectiveDate, currency.ToString());
        return TaxClassification.CreateForCorporateAction(
            record.Id, jurisdiction, taxYear, record.CarriedCostBasis!.Value, createdAt);
    }

    private static Jurisdiction ForCurrency(Currency currency) =>
        currency == Currency.BRL ? Jurisdiction.BR : Jurisdiction.UK;

    private static EventCategory ForCreditType(Credit.CreditType type) => type switch
    {
        Credit.CreditType.Dividend => EventCategory.Dividend,
        Credit.CreditType.Coupon => EventCategory.Interest,
        Credit.CreditType.JCP => EventCategory.Interest,
        Credit.CreditType.SecuritiesLendingIncome => EventCategory.SecuritiesLendingIncome,
        _ => EventCategory.Unrecognized
    };
}
