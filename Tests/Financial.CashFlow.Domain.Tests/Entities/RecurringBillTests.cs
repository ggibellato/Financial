using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class RecurringBillTests
{
    [Fact]
    public void Create_AssignsAllFieldsANewIdAndDefaultsStatusToUnset()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, "Direct debit", "12345678901", 1621m);

        using (new AssertionScope())
        {
            bill.Id.Should().NotBeEmpty();
            bill.DueDay.Should().Be(10);
            bill.Description.Should().Be("INSS");
            bill.Value.Should().Be(850m);
            bill.Area.Should().Be(Area.Brasil);
            bill.Note.Should().Be("Direct debit");
            bill.NitNumber.Should().Be("12345678901");
            bill.MinimumWageValue.Should().Be(1621m);
            bill.Status.Should().Be(BillStatus.Unset);
            bill.LastPaidCategoryId.Should().BeNull();
        }
    }

    [Fact]
    public void MarkPaid_WithACategory_SetsPaidAndReplacesTheCategoryRememberedFromAnEarlierPayment()
    {
        var bill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        var latestCategoryId = Guid.Parse("0b7d4f3e-2c1a-4e9b-8f6d-5a3c2b1e0d9f");
        bill.MarkPaid(Guid.Parse("9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b"));
        bill.ResetToUnset();

        bill.MarkPaid(latestCategoryId);

        using (new AssertionScope())
        {
            bill.Status.Should().Be(BillStatus.Paid);
            bill.LastPaidCategoryId.Should().Be(latestCategoryId);
        }
    }

    [Fact]
    public void MarkPaid_WithoutACategory_SetsPaidAndKeepsTheRememberedCategory()
    {
        var bill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        var rememberedCategoryId = Guid.Parse("0b7d4f3e-2c1a-4e9b-8f6d-5a3c2b1e0d9f");
        bill.MarkPaid(rememberedCategoryId);
        bill.ResetToUnset();

        bill.MarkPaid(null);

        using (new AssertionScope())
        {
            bill.Status.Should().Be(BillStatus.Paid);
            bill.LastPaidCategoryId.Should().Be(rememberedCategoryId);
        }
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-05")]
    public void ReplaceRememberedCategory_WhenItIsTheRememberedOne_RemembersTheReplacement()
    {
        var remembered = Guid.Parse("9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b");
        var replacement = Guid.Parse("0b7d4f3e-2c1a-4e9b-8f6d-5a3c2b1e0d9f");
        var bill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        bill.MarkPaid(remembered);

        bill.ReplaceRememberedCategory(remembered, replacement);

        bill.LastPaidCategoryId.Should().Be(replacement);
    }

    [Theory]
    [InlineData("9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b")]
    [InlineData(null)]
    public void ReplaceRememberedCategory_WhenItIsNotTheRememberedOne_KeepsWhatItRemembers(string? remembered)
    {
        Guid? rememberedId = remembered is null ? null : Guid.Parse(remembered);
        var bill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        bill.MarkPaid(rememberedId);

        bill.ReplaceRememberedCategory(Guid.Parse("1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f"), Guid.Parse("0b7d4f3e-2c1a-4e9b-8f6d-5a3c2b1e0d9f"));

        bill.LastPaidCategoryId.Should().Be(rememberedId);
    }

    [Fact]
    public void Create_WithoutNitNumberOrMinimumWageValue_AllowsBothNull()
    {
        var bill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);

        bill.NitNumber.Should().BeNull();
        bill.MinimumWageValue.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Create_WithDueDayOutOfRange_Throws(int dueDay)
    {
        var act = () => RecurringBill.Create(dueDay, "INSS", 850m, Area.Brasil, string.Empty, null, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Due day must be between 1 and 31*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankDescription_Throws(string description)
    {
        var act = () => RecurringBill.Create(10, description, 850m, Area.Brasil, string.Empty, null, null);

        act.Should().Throw<ArgumentException>().WithMessage("*Description is required*");
    }


    [Fact]
    public void Update_ChangesEveryField()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);

        bill.Update(15, "INSS Renamed", 900m, Area.UK, "Updated note", "12345678901", 1621m, BillStatus.Paid);

        using (new AssertionScope())
        {
            bill.DueDay.Should().Be(15);
            bill.Description.Should().Be("INSS Renamed");
            bill.Value.Should().Be(900m);
            bill.Area.Should().Be(Area.UK);
            bill.Note.Should().Be("Updated note");
            bill.NitNumber.Should().Be("12345678901");
            bill.MinimumWageValue.Should().Be(1621m);
            bill.Status.Should().Be(BillStatus.Paid);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Update_WithDueDayOutOfRange_ThrowsAndLeavesPriorValuesUntouched(int dueDay)
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);

        var act = () => bill.Update(dueDay, "INSS Renamed", 900m, Area.UK, "Updated note", null, null, BillStatus.Paid);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("*Due day must be between 1 and 31*");
            bill.DueDay.Should().Be(10);
            bill.Description.Should().Be("INSS");
            bill.Status.Should().Be(BillStatus.Unset);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_WithBlankDescription_ThrowsAndLeavesPriorValuesUntouched(string description)
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);

        var act = () => bill.Update(15, description, 900m, Area.UK, "Updated note", null, null, BillStatus.Paid);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("*Description is required*");
            bill.DueDay.Should().Be(10);
            bill.Description.Should().Be("INSS");
        }
    }

    [Fact]
    public void ResetToUnset_SetsStatusBackToUnsetWithoutChangingValue()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        bill.Update(10, "INSS", 900m, Area.Brasil, string.Empty, null, null, BillStatus.Paid);

        bill.ResetToUnset();

        bill.Status.Should().Be(BillStatus.Unset);
        bill.Value.Should().Be(900m);
    }

    [Theory]
    [InlineData(BillStatus.Unset)]
    [InlineData(BillStatus.Scheduled)]
    [InlineData(BillStatus.Paid)]
    public void SetStatus_ChangesStatusOnly_LeavesOtherFieldsUntouched(BillStatus target)
    {
        var bill = RecurringBill.Create(10, "Council Tax", 120m, Area.UK, "Direct debit", null, null);

        bill.SetStatus(target);

        using (new AssertionScope())
        {
            bill.Status.Should().Be(target);
            bill.DueDay.Should().Be(10);
            bill.Description.Should().Be("Council Tax");
            bill.Value.Should().Be(120m);
            bill.Area.Should().Be(Area.UK);
            bill.Note.Should().Be("Direct debit");
            bill.NitNumber.Should().BeNull();
            bill.MinimumWageValue.Should().BeNull();
        }
    }

    [Fact]
    public void SetStatus_ToCurrentStatus_IsANoOpAndSucceeds()
    {
        var bill = RecurringBill.Create(10, "Council Tax", 120m, Area.UK, string.Empty, null, null);

        bill.SetStatus(BillStatus.Unset);

        bill.Status.Should().Be(BillStatus.Unset);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(31)]
    public void Create_DueDayAtTheEdgesOfTheMonth_IsAllowed(int dueDay)
    {
        var bill = RecurringBill.Create(dueDay, "Council Tax", 120m, Area.UK, string.Empty, null, null);

        bill.DueDay.Should().Be(dueDay);
    }
}
