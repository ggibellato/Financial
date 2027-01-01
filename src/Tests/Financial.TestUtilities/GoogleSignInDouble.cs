using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Financial.TestUtilities;

public sealed class GoogleSignInDouble : IDisposable
{
    public const string ClientId = "this-app.apps.googleusercontent.com";

    private static readonly TimeSpan ProofLife = TimeSpan.FromHours(1);

    private readonly RSA _key = RSA.Create(2048);
    private readonly string _keyId;

    public GoogleSignInDouble(string keyId = "google-key-1")
    {
        _keyId = keyId;
    }

    public string KeysJson => KeysJsonOf(this);

    public int KeyReads { get; private set; }

    public static string KeysJsonOf(params GoogleSignInDouble[] signers) =>
        JsonSerializer.Serialize(new { keys = signers.Select(signer => signer.PublicKey()) });

    public HttpMessageHandler KeysHandler(Func<HttpResponseMessage>? answer = null) => new FakeHttpMessageHandler(_ =>
    {
        KeyReads++;
        return answer?.Invoke() ?? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(KeysJson) };
    });

    public string ProofFor(
        string? email,
        string audience = ClientId,
        string issuer = "https://accounts.google.com",
        DateTimeOffset? madeAt = null,
        object? emailVerified = null,
        string algorithm = "RS256")
    {
        var issuedAt = madeAt ?? TestClock.Default;
        var claims = new Dictionary<string, object?>
        {
            ["iss"] = issuer,
            ["aud"] = audience,
            ["sub"] = "1234567890",
            ["email"] = email,
            ["email_verified"] = emailVerified ?? true,
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            ["exp"] = (issuedAt + ProofLife).ToUnixTimeSeconds()
        };
        return Sign(new { alg = algorithm, kid = _keyId, typ = "JWT" }, claims);
    }

    public string Sign(object header, object claims)
    {
        var content = $"{Encode(JsonSerializer.SerializeToUtf8Bytes(header))}.{Encode(JsonSerializer.SerializeToUtf8Bytes(claims))}";
        var signature = _key.SignData(Encoding.ASCII.GetBytes(content), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{content}.{Encode(signature)}";
    }

    public void Dispose() => _key.Dispose();

    private object PublicKey()
    {
        var key = _key.ExportParameters(includePrivateParameters: false);
        return new { kty = "RSA", use = "sig", alg = "RS256", kid = _keyId, n = Encode(key.Modulus!), e = Encode(key.Exponent!) };
    }

    private static string Encode(byte[] bytes) => Base64Url.EncodeToString(bytes);
}
