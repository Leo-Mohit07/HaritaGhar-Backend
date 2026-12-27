using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace HaritaGhar.API.Tests;

public sealed record ApiResponse(HttpStatusCode Status, JsonNode? Body)
{
    public string? Code => Body?["code"]?.GetValue<string>();

    public T Get<T>(string name) => Body![name]!.GetValue<T>();

    public ApiResponse ShouldSucceed()
    {
        ((int)Status).ShouldBeInRange(200, 299, Body?.ToJsonString());
        return this;
    }

    public void ShouldFail(HttpStatusCode status, string code)
    {
        Status.ShouldBe(status, Body?.ToJsonString());
        Code.ShouldBe(code);
    }
}

public sealed record MfaSetup(string Secret, string[] RecoveryCodes);

// One person using the API from one device.
public sealed class ApiSession(HttpClient client, ApiFixture fixture)
{
    public HttpClient Client => client;

    public Guid UserId { get; private set; }

    public string[] Roles { get; private set; } = [];

    private string _refreshToken = string.Empty;

    public async Task<ApiResponse> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1/{path}")
        {
            Content = body as HttpContent ?? (body is null ? null : JsonContent.Create(body))
        };
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return new ApiResponse(response.StatusCode, text.Length == 0 ? null : JsonNode.Parse(text));
    }

    public Task<ApiResponse> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public Task<ApiResponse> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<ApiResponse> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public Task<ApiResponse> TrySignInStaffAsync(string email, string password, string? code) =>
        PostAsync("auth/admin/login", new { email, password, code, deviceFingerprint = "browser" });

    public async Task SignInStaffAsync(string email, string password, string code) =>
        UseTokens((await TrySignInStaffAsync(email, password, code)).ShouldSucceed());

    public async Task<MfaSetup> SetUpMfaAsync(string email, string password)
    {
        var setup = (await PostAsync("auth/admin/mfa/setup", new { email, password })).ShouldSucceed();
        return new MfaSetup(setup.Get<string>("secret"), [.. setup.Body!["recoveryCodes"]!.AsArray().Select(code => code!.GetValue<string>())]);
    }

    public Task<ApiResponse> TryRefreshAsync() => PostAsync("auth/refresh", new { refreshToken = _refreshToken, deviceFingerprint = "phone" });

    // What the app does after creating a second profile, to get the new role into its access token.
    public async Task RefreshAsync() => UseTokens((await TryRefreshAsync()).ShouldSucceed());

    public async Task SignInByPhoneAsync(string phoneNumber, string role, string device = "phone")
    {
        var sent = (await PostAsync("auth/otp/send", new { phoneNumber })).ShouldSucceed();
        UseTokens((await PostAsync("auth/otp/verify", new
        {
            otpRequestId = sent.Get<Guid>("otpRequestId"),
            code = fixture.Otp.Codes[phoneNumber],
            role,
            deviceFingerprint = device,
            platform = "Android"
        })).ShouldSucceed());
    }

    public Task<ApiResponse> UploadDocumentAsync(string documentType, byte[] content) => PostAsync("partners/me/documents", new MultipartFormDataContent
    {
        { new StringContent(documentType), "documentType" },
        { new ByteArrayContent(content), "file", "anything.bin" }
    });

    private void UseTokens(ApiResponse tokens)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Get<string>("accessToken"));
        UserId = tokens.Get<Guid>("userId");
        Roles = [.. tokens.Body!["roles"]!.AsArray().Select(role => role!.GetValue<string>())];
        _refreshToken = tokens.Get<string>("refreshToken");
    }
}

// Written separately from the API's own version, the way a phone app would do it.
public static class Totp
{
    public static string Now(string secret, int stepsAhead = 0)
    {
        var bits = string.Concat(secret.Select(letter => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(letter), 2).PadLeft(5, '0')));
        byte[] key = [.. bits.Chunk(8).Select(chunk => Convert.ToByte(new string(chunk), 2))];

        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + stepsAhead);
        var hash = HMACSHA1.HashData(key, counter);
        var number = BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(hash[19] & 15)) & 0x7FFFFFFF;
        return (number % 1_000_000).ToString("D6");
    }
}
