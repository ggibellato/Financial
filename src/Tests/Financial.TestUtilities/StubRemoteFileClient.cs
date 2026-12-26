using System.Text;
using Financial.Shared.Abstractions.Persistence;

namespace Financial.TestUtilities;

public sealed class StubRemoteFileClient : IRemoteFileClient
{
    private readonly Func<string, string> _downloadContent;

    public StubRemoteFileClient(Func<string> downloadContent)
        : this(_ => downloadContent())
    {
    }

    public StubRemoteFileClient(Func<string, string> downloadContent)
    {
        _downloadContent = downloadContent;
    }

    public byte[] DownloadFileContent(string path) => Encoding.UTF8.GetBytes(_downloadContent(path));

    public void UploadFileContent(string path, byte[] content, string contentType) => throw new NotSupportedException();
}

public sealed class StubRemoteFileClientFactory : IRemoteFileClientFactory
{
    private readonly IRemoteFileClient _client;

    public StubRemoteFileClientFactory(IRemoteFileClient client)
    {
        _client = client;
    }

    public string? LastCredentialsPath { get; private set; }

    public IRemoteFileClient Create(string credentialsPath)
    {
        LastCredentialsPath = credentialsPath;
        return _client;
    }
}
