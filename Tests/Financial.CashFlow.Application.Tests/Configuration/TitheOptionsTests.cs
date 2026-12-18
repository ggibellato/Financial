using Financial.CashFlow.Application.Configuration;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Configuration;

[Trait("Category", "Unit")]
public class TitheOptionsTests
{
    [Fact]
    public void AValidMonth_IsValidAndStartsOnItsFirstDay()
    {
        var options = new TitheOptions { InvestmentIncomeFrom = "2027-01" };

        using (new AssertionScope())
        {
            options.IsValid.Should().BeTrue();
            options.InvestmentIncomeStartMonth.Should().Be(new DateOnly(2027, 1, 1));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AMissingMonth_IsValidAndHasNoStartMonth(string? value)
    {
        var options = new TitheOptions { InvestmentIncomeFrom = value };

        using (new AssertionScope())
        {
            options.IsValid.Should().BeTrue();
            options.InvestmentIncomeStartMonth.Should().BeNull();
        }
    }

    [Theory]
    [InlineData("2027-1")]
    [InlineData("2027-13")]
    [InlineData("01-2027")]
    [InlineData("2027-01-01")]
    [InlineData("January 2027")]
    public void AMonthNotInTheYearMonthFormat_IsInvalid(string value)
    {
        var options = new TitheOptions { InvestmentIncomeFrom = value };

        using (new AssertionScope())
        {
            options.IsValid.Should().BeFalse();
            options.InvestmentIncomeStartMonth.Should().BeNull();
        }
    }
}
