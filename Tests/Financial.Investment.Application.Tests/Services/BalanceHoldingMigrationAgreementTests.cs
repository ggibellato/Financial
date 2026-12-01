using Financial.Investment.Application.Services;
using FluentAssertions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class BalanceHoldingMigrationAgreementTests
{
    [Theory]
    [InlineData(null, null, true)]
    [InlineData(2100.00, 2100.01, true)]
    [InlineData(2100.01, 2100.00, true)]
    [InlineData(2100.00, 2100.02, false)]
    [InlineData(2100.00, null, false)]
    [InlineData(null, 2100.00, false)]
    public void Agrees_WithinOneCentOrBothMissing(double? before, double? after, bool expected)
    {
        BalanceHoldingMigrationService.Agrees((decimal?)before, (decimal?)after).Should().Be(expected);
    }
}
