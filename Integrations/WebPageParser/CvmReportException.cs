namespace Financial.Integrations.WebPageParser;

public enum CvmReportFailure
{
    Unavailable,
    FormatNotRecognised,
}

public sealed class CvmReportException : Exception
{
    public const string FormatNotRecognisedMessage = "CVM daily report format not recognised.";
    public const string UnavailableMessage = "The CVM daily report could not be downloaded.";

    public CvmReportException(CvmReportFailure failure, string monthFile)
        : base(failure == CvmReportFailure.FormatNotRecognised ? FormatNotRecognisedMessage : UnavailableMessage)
    {
        Failure = failure;
        MonthFile = monthFile;
    }

    public CvmReportFailure Failure { get; }

    public string MonthFile { get; }
}
