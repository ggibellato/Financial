namespace Financial.Integrations.WebPageParser;

public enum CvmReportFailure
{
    Unavailable,
    FormatNotRecognised,
}

public sealed class CvmReportException : Exception
{
    public CvmReportException(CvmReportFailure failure, string monthFile)
        : base(failure == CvmReportFailure.FormatNotRecognised
            ? "CVM daily report format not recognised."
            : "The CVM daily report could not be downloaded.")
    {
        Failure = failure;
        MonthFile = monthFile;
    }

    public CvmReportFailure Failure { get; }

    public string MonthFile { get; }
}
