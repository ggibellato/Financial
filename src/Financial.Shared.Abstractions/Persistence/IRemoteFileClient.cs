namespace Financial.Shared.Abstractions.Persistence;

public interface IRemoteFileClient
{
    byte[] DownloadFileContent(string path);

    void UploadFileContent(string path, byte[] content, string contentType);
}
