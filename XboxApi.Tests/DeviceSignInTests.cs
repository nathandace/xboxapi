using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using XboxApi.Controllers;

namespace XboxApi.Tests;

/// <summary>
/// Drives sign-in through the app's own HTTP endpoints, with Microsoft and Xbox Live stubbed.
/// The stubbed error bodies are the ones login.live.com really returns.
/// </summary>
[Collection(AppCollection.Name)]
public sealed class DeviceSignInTests : IDisposable
{
    private const string User = "player@example.com";

    private readonly string _originalDirectory = Directory.GetCurrentDirectory();
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("xboxapi-tests-").FullName;
    private readonly FakeMicrosoft _microsoft = new();
    private readonly WebApplicationFactory<AuthController> _app;
    private readonly HttpClient _client;

    public DeviceSignInTests()
    {
        // The app keeps tokens.json in the current directory, so give each test its own.
        Directory.SetCurrentDirectory(_workDirectory);

        _app = new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddHttpClient("XboxAuthClient").ConfigurePrimaryHttpMessageHandler(() => _microsoft)));
        _client = _app.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        Directory.SetCurrentDirectory(_originalDirectory);
        Directory.Delete(_workDirectory, recursive: true);
    }

    [Fact]
    public async Task Start_returns_a_code_to_enter_and_keeps_the_device_code_private()
    {
        var (status, body) = await PostAsync($"/auth/device?username={User}");

        Assert.Equal(HttpStatusCode.OK, status);
        var data = body.GetProperty("data");
        Assert.Equal("ABCD1234", data.GetProperty("userCode").GetString());
        Assert.Equal("https://www.microsoft.com/link", data.GetProperty("verificationUri").GetString());
        Assert.Equal(5, data.GetProperty("interval").GetInt32());
        Assert.DoesNotContain("device-code-1", body.GetRawText());
    }

    [Fact]
    public async Task Poll_reports_pending_until_the_user_finishes_then_stores_the_tokens()
    {
        var flowId = await StartAsync();

        var (pendingStatus, pending) = await PollAsync(flowId);
        Assert.Equal(HttpStatusCode.OK, pendingStatus);
        Assert.Equal("pending", pending.GetProperty("data").GetProperty("status").GetString());
        Assert.False(await IsAuthenticatedAsync());

        _microsoft.PollError = null;
        var (doneStatus, done) = await PollAsync(flowId);

        Assert.Equal(HttpStatusCode.OK, doneStatus);
        Assert.Equal("complete", done.GetProperty("data").GetProperty("status").GetString());
        Assert.Equal(User, done.GetProperty("data").GetProperty("username").GetString());
        Assert.Equal("TestGamer", done.GetProperty("data").GetProperty("gamertag").GetString());
        Assert.True(await IsAuthenticatedAsync());
        Assert.Contains("refresh-1", await File.ReadAllTextAsync(Path.Combine(_workDirectory, "tokens.json")));
        Assert.Equal("device-code-1", _microsoft.LastTokenRequest["device_code"]);
    }

    [Theory]
    [InlineData("authorization_declined", "declined")]
    [InlineData("expired_token", "expired")]
    public async Task Poll_ends_the_sign_in_when_microsoft_does(string microsoftError, string expectedMessage)
    {
        var flowId = await StartAsync();
        _microsoft.PollError = microsoftError;

        var (status, body) = await PollAsync(flowId);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(expectedMessage, body.GetProperty("error").GetString());

        // The sign-in is over: polling again must not reach Microsoft.
        var callsBefore = _microsoft.TokenCalls;
        var (secondStatus, _) = await PollAsync(flowId);
        Assert.Equal(HttpStatusCode.BadRequest, secondStatus);
        Assert.Equal(callsBefore, _microsoft.TokenCalls);
    }

    [Fact]
    public async Task Poll_rejects_an_unknown_sign_in()
    {
        var (status, _) = await PollAsync("no-such-flow");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(0, _microsoft.TokenCalls);
    }

    [Fact]
    public async Task Tokens_from_a_device_sign_in_are_refreshed_where_they_were_issued()
    {
        _microsoft.ExpiresIn = 60; // Inside the ten-minute "expiring soon" window.
        var flowId = await StartAsync();
        _microsoft.PollError = null;
        await PollAsync(flowId);

        var (status, _) = await PostAsync($"/auth/refresh?username={User}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("refresh_token", _microsoft.LastTokenRequest["grant_type"]);
        Assert.Equal("refresh-1", _microsoft.LastTokenRequest["refresh_token"]);
    }

    [Fact]
    public async Task Tokens_expire_with_the_xbox_token_when_that_ends_first()
    {
        // Real lifetimes: Microsoft says 24 hours, but the Xbox token inside lasts 16.
        _microsoft.ExpiresIn = 86400;
        var flowId = await StartAsync();
        _microsoft.PollError = null;
        await PollAsync(flowId);

        var json = await _client.GetStringAsync($"/auth/status?username={User}");
        var expiry = JsonDocument.Parse(json).RootElement.GetProperty("data").GetProperty("tokenExpiry").GetDateTimeOffset();

        Assert.InRange(expiry - DateTimeOffset.UtcNow, TimeSpan.FromHours(15.9), TimeSpan.FromHours(16.1));
    }

    [Fact]
    public async Task Without_a_username_the_account_is_saved_under_its_gamertag()
    {
        await SignInAsync("/auth/device");

        var account = Assert.Single(await AccountsAsync());
        Assert.Equal("TestGamer", account.GetProperty("username").GetString());
        Assert.False(account.GetProperty("needsSignIn").GetBoolean());
    }

    [Fact]
    public async Task Signing_in_again_updates_the_saved_account_instead_of_adding_another()
    {
        await SignInAsync($"/auth/device?username={User}");
        await SignInAsync("/auth/device");

        var account = Assert.Single(await AccountsAsync());
        Assert.Equal(User, account.GetProperty("username").GetString());
    }

    [Fact]
    public async Task An_account_microsoft_refuses_to_refresh_needs_sign_in_until_it_gets_one()
    {
        _microsoft.ExpiresIn = 60;
        await SignInAsync("/auth/device");
        _microsoft.PollError = "invalid_grant";
        await PostAsync("/auth/refresh?username=TestGamer");

        Assert.True(Assert.Single(await AccountsAsync()).GetProperty("needsSignIn").GetBoolean());

        await SignInAsync("/auth/device");
        Assert.False(Assert.Single(await AccountsAsync()).GetProperty("needsSignIn").GetBoolean());
    }

    private async Task SignInAsync(string startUrl)
    {
        _microsoft.PollError = null;
        var (status, body) = await PostAsync(startUrl);
        Assert.Equal(HttpStatusCode.OK, status);
        var (pollStatus, _) = await PollAsync(body.GetProperty("data").GetProperty("flowId").GetString()!);
        Assert.Equal(HttpStatusCode.OK, pollStatus);
    }

    private async Task<List<JsonElement>> AccountsAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync("/api/users")).RootElement.EnumerateArray().ToList();

    private async Task<string> StartAsync()
    {
        var (status, body) = await PostAsync($"/auth/device?username={User}");
        Assert.Equal(HttpStatusCode.OK, status);
        return body.GetProperty("data").GetProperty("flowId").GetString()!;
    }

    private Task<(HttpStatusCode, JsonElement)> PollAsync(string flowId) =>
        PostAsync($"/auth/device/poll?flowId={flowId}");

    private async Task<bool> IsAuthenticatedAsync()
    {
        var json = await _client.GetStringAsync($"/auth/status?username={User}");
        return JsonDocument.Parse(json).RootElement.GetProperty("data").GetProperty("authenticated").GetBoolean();
    }

    private async Task<(HttpStatusCode, JsonElement)> PostAsync(string url)
    {
        var response = await _client.PostAsync(url, null);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement);
    }

    /// <summary>
    /// Answers like Microsoft and Xbox Live. Any URL the app should not call fails the test.
    /// </summary>
    private sealed class FakeMicrosoft : HttpMessageHandler
    {
        // The only scope Microsoft grants this client ID by device code, although it issues codes for others.
        private const string GrantedScope = "service::user.auth.xboxlive.com::MBI_SSL";
        private const string ScopeRefused = """{"error":"invalid_grant","error_description":"The request was denied because one or more scopes requested are unauthorized or expired."}""";

        private string? _requestedScope;

        public string? PollError { get; set; } = "authorization_pending";
        public int ExpiresIn { get; set; } = 3600;
        public int TokenCalls { get; private set; }
        public Dictionary<string, string> LastTokenRequest { get; private set; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);

            switch (request.RequestUri!.GetLeftPart(UriPartial.Path))
            {
                case "https://login.live.com/oauth20_connect.srf":
                    _requestedScope = HttpUtility.ParseQueryString(body)["scope"];
                    return Json(HttpStatusCode.OK, """
                        {"user_code":"ABCD1234","device_code":"device-code-1","verification_uri":"https://www.microsoft.com/link","interval":5,"expires_in":900}
                        """);

                case "https://login.live.com/oauth20_token.srf":
                    TokenCalls++;
                    var form = HttpUtility.ParseQueryString(body);
                    LastTokenRequest = form.AllKeys.ToDictionary(key => key!, key => form[key]!);
                    if (PollError != null)
                    {
                        return Json(HttpStatusCode.BadRequest, $$"""{"error":"{{PollError}}","error_description":"From Microsoft."}""");
                    }

                    // A refresh names its own scope; a device code carries the one it was requested with.
                    return (form["scope"] ?? _requestedScope) != GrantedScope
                        ? Json(HttpStatusCode.BadRequest, ScopeRefused)
                        : Json(HttpStatusCode.OK, $$"""{"access_token":"access-1","refresh_token":"refresh-1","expires_in":{{ExpiresIn}}}""");

                case "https://user.auth.xboxlive.com/user/authenticate":
                    // Tokens for that scope are presented as "t=" tickets; "d=" is for Azure app tokens.
                    var ticket = JsonDocument.Parse(body).RootElement.GetProperty("Properties").GetProperty("RpsTicket").GetString();
                    return ticket != "t=access-1"
                        ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                        : Json(HttpStatusCode.OK, """{"Token":"xbl-1"}""");

                case "https://xsts.auth.xboxlive.com/xsts/authorize":
                    return Json(HttpStatusCode.OK, $$$"""{"Token":"xsts-1","NotAfter":"{{{DateTime.UtcNow.AddHours(16):O}}}","DisplayClaims":{"xui":[{"uhs":"hash-1"}]}}""");

                case "https://profile.xboxlive.com/users/me/profile/settings":
                    return Json(HttpStatusCode.OK, """{"profileUsers":[{"id":"1","settings":[{"id":"Gamertag","value":"TestGamer"}]}]}""");

                default:
                    throw new InvalidOperationException($"Unexpected request to {request.RequestUri}");
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
