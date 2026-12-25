using System.Text;
using Financial.Shared.Abstractions.Persistence;

namespace Financial.TestUtilities;

public sealed class RecordingRemoteFileClient : IRemoteFileClient
{
    private readonly Func<string> _downloadContent;

    public RecordingRemoteFileClient(Func<string> downloadContent)
    {
        _downloadContent = downloadContent;
    }

    public int UploadCallCount { get; private set; }

    public string? LastUploadedContent { get; private set; }

    public byte[] DownloadFileContent(string path) => Encoding.UTF8.GetBytes(_downloadContent());

    public void UploadFileContent(string path, byte[] content, string contentType)
    {
        UploadCallCount++;
        LastUploadedContent = Encoding.UTF8.GetString(content);
    }
}
