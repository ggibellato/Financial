using System.Globalization;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class RefundTargetTests
{
    private static readonly Guid ChargeId = new("6f1e0000-0000-0000-0000-000000000001");

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("10.001")]
    public void EveryKind_RejectsAnAmountThatIsNotAPositiveNumberOfPennies(string text)
    {
        var amount = decimal.Parse(text, CultureInfo.InvariantCulture);
        Action[] creations =
        [
            () => RefundTarget.ForOffer(ChargeId, amount),
            () => RefundTarget.ForStatement(2026, 12, amount),
            () => RefundTarget.ForCardCredit(amount)
        ];

        using (new AssertionScope())
        {
            foreach (var create in creations)
            {
                create.Should().Throw<ArgumentException>().WithMessage("Enter an amount greater than 0, or untick the row.");
            }
        }
    }

    [Fact]
    public void OnlyATargetWithoutAChargeOrStatement_IsCardCredit()
    {
        using (new AssertionScope())
        {
            RefundTarget.ForCardCredit(0.01m).IsCardCredit.Should().BeTrue();
            RefundTarget.ForOffer(ChargeId, 0.01m).IsCardCredit.Should().BeFalse();
            RefundTarget.ForStatement(2026, 12, 0.01m).IsCardCredit.Should().BeFalse();
        }
    }
}
