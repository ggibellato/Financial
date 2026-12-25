using Financial.Investment.Application.DTOs;
using Financial.Investment.BalanceHoldingMigration.CommandLine;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.InvestmentBalanceHoldingMigration.Tests.CommandLine;

[Trait("Category", "Unit")]
public class MigrationArgumentsTests
{
    private static readonly string DataPath = Path.Combine(Path.GetTempPath(), "copy", "data-investment.json");

    [Fact]
    public void TryParse_AllFlags_ReadsEveryValue()
    {
        var parsed = MigrationArguments.TryParse(
            ["--data", DataPath, "--holding", "XPI/Previdência/Grão ARCA", "--holding", "XPI/Inco/Inco/2024", "--write", "--quantity-at", "retrieved-at"],
            out var arguments, out var refusal);

        using (new AssertionScope())
        {
            parsed.Should().BeTrue();
            refusal.Should().BeNull();
            arguments!.DataPath.Should().Be(DataPath);
            arguments.Holdings.Should().Equal(new HoldingReference("XPI", "Previdência", "Grão ARCA"), new HoldingReference("XPI", "Inco", "Inco/2024"));
            arguments.Write.Should().BeTrue();
            arguments.QuantityBasis.Should().Be(MigratedQuantityBasis.RetrievedAt);
        }
    }

    [Fact]
    public void TryParse_DataAndOneHolding_IsADryRunWithNoBasis()
    {
        MigrationArguments.TryParse(["--holding", "XPI/Default/GRAO", "--data", DataPath, "--quantity-at", "snapshot-date"], out var arguments, out _).Should().BeTrue();

        using (new AssertionScope())
        {
            arguments!.Write.Should().BeFalse();
            arguments.QuantityBasis.Should().Be(MigratedQuantityBasis.SnapshotDate);
        }
    }

    [Fact]
    public void TryParse_RelativeDataPath_IsMadeAbsolute()
    {
        MigrationArguments.TryParse(["--data", "copy.json", "--holding", "XPI/Default/GRAO"], out var arguments, out _);

        arguments!.DataPath.Should().Be(Path.GetFullPath("copy.json"));
    }

    [Theory]
    [InlineData()]
    [InlineData("--data", "x.json")]
    [InlineData("--holding", "XPI/Default/GRAO")]
    [InlineData("--data", "x.json", "--holding", "XPI/GRAO")]
    [InlineData("--data", "x.json", "--holding", "XPI//GRAO")]
    [InlineData("--data", "x.json", "--holding", " /Default/GRAO")]
    [InlineData("--data", "x.json", "--holding", "XPI/Default/")]
    [InlineData("--data", "x.json", "--data", "y.json", "--holding", "XPI/Default/GRAO")]
    [InlineData("--data", "x.json", "--holding", "XPI/Default/GRAO", "--write", "--write")]
    [InlineData("--data", "x.json", "--holding", "XPI/Default/GRAO", "--quantity-at", "today")]
    [InlineData("--data", "x.json", "--holding", "XPI/Default/GRAO", "--quantity-at", "retrieved-at", "--quantity-at", "snapshot-date")]
    [InlineData("--data", "--holding", "XPI/Default/GRAO")]
    [InlineData("--data", "x.json", "--holding")]
    [InlineData("--data", "x.json", "--holding", "XPI/Default/GRAO", "--force")]
    public void TryParse_InvalidArguments_RefusesWithTheUsageLine(params string[] args)
    {
        var parsed = MigrationArguments.TryParse(args, out var arguments, out var refusal);

        using (new AssertionScope())
        {
            parsed.Should().BeFalse();
            arguments.Should().BeNull();
            refusal.Should().Be(MigrationArguments.UsageLine);
        }
    }
}
