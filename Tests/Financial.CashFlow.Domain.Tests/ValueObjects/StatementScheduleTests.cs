using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class StatementScheduleTests
{
    [Theory]
    [InlineData(0, null, "Enter a day from 1 to 28.")]
    [InlineData(29, null, "Enter a day from 1 to 28.")]
    [InlineData(5, 0, "Enter a number of days from 1 to 60.")]
    [InlineData(5, 61, "Enter a number of days from 1 to 60.")]
    [InlineData(null, 25, "Set the statement closing day before the due days.")]
    public void Create_OutOfRange_Throws(int? closingDay, int? dueDays, string message)
    {
        var act = () => StatementSchedule.Create(closingDay, dueDays);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(28, 1)]
    [InlineData(5, 60)]
    public void Create_WithinRange_KeepsBothValues(int closingDay, int? dueDays)
    {
        var schedule = StatementSchedule.Create(closingDay, dueDays);

        using (new AssertionScope())
        {
            schedule!.ClosingDay.Should().Be(closingDay);
            schedule.DueDays.Should().Be(dueDays);
        }
    }

    [Fact]
    public void Create_WithNeitherValue_IsNoSchedule()
    {
        StatementSchedule.Create(null, null).Should().BeNull();
    }

    [Theory]
    [InlineData(2026, 11, 5, 2026, 11)]
    [InlineData(2026, 11, 6, 2026, 12)]
    [InlineData(2026, 12, 31, 2027, 1)]
    [InlineData(2026, 11, 1, 2026, 11)]
    public void StatementMonthOf_ClosingDay5(int year, int month, int day, int statementYear, int statementMonth)
    {
        var schedule = StatementSchedule.Create(5, null)!;

        schedule.StatementMonthOf(new DateOnly(year, month, day)).Should().Be(new DateOnly(statementYear, statementMonth, 1));
    }

    [Fact]
    public void ClosingDate_IsTheClosingDayOfTheStatementMonth()
    {
        StatementSchedule.Create(5, null)!.ClosingDate(2026, 11).Should().Be(new DateOnly(2026, 11, 5));
    }

    [Fact]
    public void CalculatedDueDate_25Days()
    {
        var schedule = StatementSchedule.Create(5, 25)!;

        using (new AssertionScope())
        {
            schedule.CalculatedDueDate(2026, 11).Should().Be(new DateOnly(2026, 11, 30));
            schedule.CalculatedDueDate(2026, 12).Should().Be(new DateOnly(2026, 12, 30));
        }
    }

    [Fact]
    public void CalculatedDueDate_WithoutDueDays_IsNull()
    {
        StatementSchedule.Create(5, null)!.CalculatedDueDate(2026, 11).Should().BeNull();
    }

    [Fact]
    public void DueDateWindow_ClosingDay20()
    {
        var window = StatementSchedule.Create(20, null)!.DueDateWindow(2026, 11);

        using (new AssertionScope())
        {
            window.Earliest.Should().Be(new DateOnly(2026, 11, 21));
            window.Latest.Should().Be(new DateOnly(2027, 1, 19));
        }
    }
}
