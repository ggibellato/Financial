using System.Collections.Concurrent;
using System.Net;

namespace Financial.TestUtilities;

public sealed class FakeCvmServer
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new();
    private readonly ConcurrentQueue<string> _requests = new();

    public FakeCvmServer()
    {
        Handler = new FakeHttpMessageHandler(request =>
        {
            var fileName = request.RequestUri!.Segments[^1];
            _requests.Enqueue(fileName);
            if (IsDown)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            return _files.TryGetValue(fileName, out var zip)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        });
    }

    public HttpMessageHandler Handler { get; }

    public IReadOnlyList<string> Requests => _requests.ToArray();

    public bool IsDown { get; set; }

    public void Serve(string fileName, byte[] zip) => _files[fileName] = zip;
}
