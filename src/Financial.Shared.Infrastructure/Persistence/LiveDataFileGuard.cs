namespace Financial.Shared.Infrastructure.Persistence;

public static class LiveDataFileGuard
{
    public const string CashFlowDataFile = "data/data-cashflow.json";
    public const string InvestmentDataFile = "data/data-investment.json";

    private const string RepositoryMarkerFile = "src/Financial.slnx";

    public static bool IsLiveDataFile(string path, string startDirectory, string liveDataRelativePath)
    {
        var repositoryRoot = FindRepositoryRoot(startDirectory);
        if (repositoryRoot is null)
        {
            return false;
        }

        return IsSamePath(path, Path.Combine(repositoryRoot, liveDataRelativePath));
    }

    public static bool IsSamePath(string path, string otherPath) =>
        string.Equals(Path.GetFullPath(path), Path.GetFullPath(otherPath), StringComparison.OrdinalIgnoreCase);

    private static string? FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, RepositoryMarkerFile)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
