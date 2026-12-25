using System;
using Financial.CashFlow.Domain.Enums;

namespace Financial.CashFlow.Domain.Entities;

public class RecurringBill
{
    public const int MinDueDay = 1;
    public const int MaxDueDay = 31;

    public Guid Id { get; private set; }
    public int DueDay { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public Area Area { get; private set; }
    public string Note { get; private set; } = string.Empty;
    public string? NitNumber { get; private set; }
    public decimal? MinimumWageValue { get; private set; }
    public BillStatus Status { get; private set; }
    public Guid? LastPaidCategoryId { get; private set; }

    private RecurringBill() { }

    public static RecurringBill Create(
        int dueDay,
        string description,
        decimal value,
        Area area,
        string note,
        string? nitNumber,
        decimal? minimumWageValue)
    {
        Validate(dueDay, description);

        return new()
        {
            Id = Guid.NewGuid(),
            DueDay = dueDay,
            Description = description,
            Value = value,
            Area = area,
            Note = note,
            NitNumber = nitNumber,
            MinimumWageValue = minimumWageValue,
            Status = BillStatus.Unset
        };
    }

    public void Update(
        int dueDay,
        string description,
        decimal value,
        Area area,
        string note,
        string? nitNumber,
        decimal? minimumWageValue,
        BillStatus status)
    {
        Validate(dueDay, description);

        DueDay = dueDay;
        Description = description;
        Value = value;
        Area = area;
        Note = note;
        NitNumber = nitNumber;
        MinimumWageValue = minimumWageValue;
        Status = status;
    }

    public void ResetToUnset() => Status = BillStatus.Unset;

    public void SetStatus(BillStatus status) => Status = status;

    public void MarkPaid(Guid? paymentCategoryId)
    {
        Status = BillStatus.Paid;
        LastPaidCategoryId = paymentCategoryId ?? LastPaidCategoryId;
    }

    public void ReplaceRememberedCategory(Guid from, Guid to)
    {
        if (LastPaidCategoryId == from)
        {
            LastPaidCategoryId = to;
        }
    }

    private static void Validate(int dueDay, string description)
    {
        if (dueDay < MinDueDay || dueDay > MaxDueDay)
        {
            throw new ArgumentException($"Due day must be between {MinDueDay} and {MaxDueDay}.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Description is required.");
        }
    }
}
