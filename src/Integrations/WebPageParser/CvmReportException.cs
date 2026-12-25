namespace Financial.Integrations.WebPageParser;

public enum CvmReportFailure
{
    Unavailable,
    FormatNotRecognised,
}

public sealed class CvmReportException : Exception
{
    public CvmReportException(CvmReportFailure failure, string fileName)
        : base(failure == CvmReportFailure.FormatNotRecognised
            ? "CVM file format not recognised."
            : "The CVM file could not be downloaded.")
    {
        Failure = failure;
        FileName = fileName;
    }

    public CvmReportFailure Failure { get; }

    public string FileName { get; }
}
