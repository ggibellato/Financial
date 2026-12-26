using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class DevelopmentDataFilesTests
{
    private static readonly string RepositoryRoot = RepoRoot.Find();
    private static readonly string ApiProjectDirectory = Path.Combine(RepositoryRoot, "src", "Financial.Api");
    private static readonly string ApiOutputDirectory = Path.Combine(ApiProjectDirectory, "bin", "Debug", "net10.0");

    [Theory]
    [InlineData("Investment", "data/dev/data-investment.json")]
    [InlineData("CashFlow", "data/dev/data-cashflow.json")]
    public void DevelopmentSettings_OpenTheDevelopmentCopy(string section, string developmentCopy)
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(ApiProjectDirectory, "appsettings.Development.json"))
            .Build();

        var opened = Path.Combine(ApiOutputDirectory, configuration[$"{section}:DataJsonFile"]!);

        LiveDataFileGuard.IsSamePath(opened, Path.Combine(RepositoryRoot, developmentCopy)).Should().BeTrue();
    }
}
