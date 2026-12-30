using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using XboxApi.Controllers;
using XboxApi.Models;
using XboxApi.Services;

namespace XboxApi.Tests;

/// <summary>
/// One signed-in parent should see the whole family group. Xbox Live is stubbed with the response shapes it really returns.
/// </summary>
[Collection(AppCollection.Name)]
public sealed class FamilyStatusTests : IDisposable
{
    private readonly string _originalDirectory = Directory.GetCurrentDirectory();
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("xboxapi-tests-").FullName;
    private readonly FakeXbox _xbox = new();
    private readonly Dictionary<string, XboxTokenData> _signedIn = new();
    private WebApplicationFactory<AuthController>? _app;

    public FamilyStatusTests()
    {
        Directory.SetCurrentDirectory(_workDirectory);
        SignIn("parent@example.com", "ParentTag", "xsts-parent");
    }

    public void Dispose()
    {
        _app?.Dispose();
        Directory.SetCurrentDirectory(_originalDirectory);
        Directory.Delete(_workDirectory, recursive: true);
    }

    [Fact]
    public async Task Status_shows_a_child_who_never_signed_in()
    {
        var (status, body) = await GetAsync("/xbox/status");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Hunting Game", body.GetProperty("activeGame").GetProperty("name").GetString());
        Assert.Equal("Scarlett", body.GetProperty("activeGame").GetProperty("deviceType").GetString());
        var player = Assert.Single(body.GetProperty("users").EnumerateArray());
        Assert.Equal("KidPlaying", player.GetProperty("gamertag").GetString());
        Assert.Equal("KidPlaying", player.GetProperty("username").GetString());
        Assert.Equal("Hunting Game", player.GetProperty("game").GetString());
    }

    [Fact]
    public async Task Family_lists_people_who_are_playing_first()
    {
        var (_, body) = await GetAsync("/xbox/family");

        Assert.Equal("KidOffline", body.GetProperty("members").EnumerateArray().Last().GetProperty("gamertag").GetString());
    }

    [Fact]
    public async Task Cover_art_comes_from_xbox_for_each_persons_own_game()
    {
        var (_, status) = await GetAsync("/xbox/status");
        var (_, family) = await GetAsync("/xbox/family");

        // Store images are asked for at a small size, and never over plain http
        const string hunting = "https://store-images.s-microsoft.com/image/hunting?w=256&h=256";
        Assert.Equal(hunting, status.GetProperty("activeGame").GetProperty("coverArtUrl").GetString());
        Assert.Equal(hunting, Members(family)["KidPlaying"].GetProperty("coverArtUrl").GetString());

        // The other image host refuses a size, so its URL is left alone
        Assert.Equal("https://images-eds-ssl.xboxlive.com/image?url=phone", Members(family)["ParentTag"].GetProperty("coverArtUrl").GetString());
    }

    [Fact]
    public async Task Missing_cover_art_does_not_hide_what_is_being_played()
    {
        _xbox.ArtFails = true;

        var (code, status) = await GetAsync("/xbox/status");

        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Equal("Hunting Game", status.GetProperty("activeGame").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("activeGame").GetProperty("coverArtUrl").ValueKind);
    }

    [Fact]
    public async Task History_returns_recent_sessions_newest_first()
    {
        var now = DateTimeOffset.UtcNow;
        await File.WriteAllTextAsync("history.json", JsonSerializer.Serialize(new[]
        {
            new { Gamertag = "KidPlaying", Game = "Too Old", DeviceType = "Scarlett", Start = now.AddDays(-9), End = now.AddDays(-9).AddHours(1) },
            new { Gamertag = "KidPlaying", Game = "Yesterday", DeviceType = "Scarlett", Start = now.AddDays(-1), End = now.AddDays(-1).AddHours(2) },
            new { Gamertag = "KidPlaying", Game = "Right Now", DeviceType = "Scarlett", Start = now.AddMinutes(-20), End = now.AddSeconds(-30) }
        }));

        var (status, body) = await GetAsync("/xbox/history?days=7");

        Assert.Equal(HttpStatusCode.OK, status);
        var sessions = body.GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(new[] { "Right Now", "Yesterday" }, sessions.Select(s => s.GetProperty("game").GetString()));
        Assert.Equal(new[] { true, false }, sessions.Select(s => s.GetProperty("ongoing").GetBoolean()));
    }

    [Fact]
    public async Task Family_lists_every_member_with_what_they_are_playing()
    {
        var (status, body) = await GetAsync("/xbox/family");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        var members = Members(body);
        Assert.Equal(new[] { "KidOffline", "KidPlaying", "ParentTag" }, members.Keys.Order());

        var playing = members["KidPlaying"];
        Assert.Equal("Child", playing.GetProperty("role").GetString());
        Assert.Equal("Online", playing.GetProperty("state").GetString());
        Assert.Equal("Hunting Game", playing.GetProperty("game").GetString());
        Assert.Equal("Scarlett", playing.GetProperty("deviceType").GetString());

        // Phones count here, although /xbox/status only reports consoles.
        Assert.Equal("Phone Game", members["ParentTag"].GetProperty("game").GetString());
        Assert.Equal("iOS", members["ParentTag"].GetProperty("deviceType").GetString());

        var offline = members["KidOffline"];
        Assert.Equal("Offline", offline.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, offline.GetProperty("game").ValueKind);
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 17, 9, 58, TimeSpan.Zero), offline.GetProperty("lastSeen").GetDateTimeOffset());
        Assert.EndsWith("Z", offline.GetProperty("lastSeen").GetString());
    }

    [Fact]
    public async Task Family_does_not_expose_emails_or_real_names()
    {
        var (_, body) = await GetAsync("/xbox/family");

        Assert.NotEmpty(Members(body));
        Assert.DoesNotContain("private-", body.GetRawText());
    }

    [Fact]
    public async Task A_child_who_also_signed_in_is_listed_once_under_their_own_username()
    {
        SignIn("kid@example.com", "KidPlaying", "xsts-kid");

        var (_, body) = await GetAsync("/xbox/status");

        var player = Assert.Single(body.GetProperty("users").EnumerateArray());
        Assert.Equal("kid@example.com", player.GetProperty("username").GetString());
    }

    [Fact]
    public async Task One_xbox_account_saved_under_two_usernames_is_listed_once()
    {
        SignIn("other-label@example.com", "ParentTag", "xsts-parent");

        var (_, body) = await GetAsync("/xbox/family");

        var gamertags = body.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("gamertag").GetString());
        Assert.Equal(new[] { "KidOffline", "KidPlaying", "ParentTag" }, gamertags.Order());
    }

    [Fact]
    public async Task Players_in_a_game_include_family()
    {
        var (_, body) = await GetAsync("/xbox/game/200/players");

        Assert.Equal(1, body.GetProperty("playerCount").GetInt32());
    }

    [Fact]
    public async Task When_the_family_lookup_fails_signed_in_accounts_still_work_and_family_says_so()
    {
        SignIn("kid@example.com", "KidPlaying", "xsts-kid");
        _xbox.FamilyFails = true;

        var (statusCode, status) = await GetAsync("/xbox/status");
        var (familyCode, family) = await GetAsync("/xbox/family");

        Assert.Equal(HttpStatusCode.OK, statusCode);
        Assert.Equal("Hunting Game", status.GetProperty("activeGame").GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.BadGateway, familyCode);
        Assert.False(family.GetProperty("success").GetBoolean());
        Assert.Contains("family", family.GetProperty("error").GetString());
        Assert.Equal(new[] { "KidPlaying", "ParentTag" }, Members(family).Keys.Order());
    }

    [Fact]
    public async Task A_rejected_xbox_token_is_replaced_even_if_microsofts_has_hours_left()
    {
        _signedIn["parent@example.com"].XstsToken = "xsts-expired";

        var (status, body) = await GetAsync("/xbox/presence/parent@example.com");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Online", body.GetProperty("data").GetProperty("state").GetString());
    }

    [Fact]
    public async Task The_recorder_saves_what_the_family_is_playing()
    {
        await GetAsync("/health");
        await _app!.Services.GetServices<IHostedService>().OfType<HistoryRecorder>().Single().RecordOnceAsync();

        var (_, body) = await GetAsync("/xbox/history");

        var games = body.GetProperty("sessions").EnumerateArray()
            .ToDictionary(s => s.GetProperty("gamertag").GetString()!, s => s.GetProperty("game").GetString());
        Assert.Equal(new Dictionary<string, string?> { ["KidPlaying"] = "Hunting Game", ["ParentTag"] = "Phone Game" }, games);
        Assert.Contains("Hunting Game", await File.ReadAllTextAsync("history.json"));
    }

    private void SignIn(string username, string gamertag, string xstsToken) => _signedIn[username] = new XboxTokenData
    {
        Username = username,
        Gamertag = gamertag,
        AccessToken = "access",
        RefreshToken = "refresh",
        XblToken = "xbl",
        XstsToken = xstsToken,
        UserHash = "hash",
        ExpiresAt = DateTimeOffset.UtcNow.AddHours(8).ToUnixTimeMilliseconds(),
        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
    };

    private static Dictionary<string, JsonElement> Members(JsonElement body) =>
        body.GetProperty("members").EnumerateArray().ToDictionary(m => m.GetProperty("gamertag").GetString()!);

    private async Task<(HttpStatusCode, JsonElement)> GetAsync(string url)
    {
        if (_app == null)
        {
            await File.WriteAllTextAsync("tokens.json", JsonSerializer.Serialize(_signedIn));
            _app = new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.AddHttpClient("XboxAuthClient").ConfigurePrimaryHttpMessageHandler(() => _xbox);
                    services.AddHttpClient(nameof(IXboxApiService)).ConfigurePrimaryHttpMessageHandler(() => _xbox);
                }));
        }

        var response = await _app.CreateClient().GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement);
    }

    private sealed class FakeXbox : HttpMessageHandler
    {
        private const string Parent = """
            {"xuid":"1","state":"Online","devices":[{"type":"iOS","titles":[{"id":"100","name":"Phone Game","placement":"Full","state":"Active"}]}]}
            """;
        private const string KidPlaying = """
            {"xuid":"2","state":"Online","devices":[{"type":"Scarlett","titles":[
              {"id":"1","name":"Home","placement":"Background","state":"Active"},
              {"id":"200","name":"Hunting Game","placement":"Full","state":"Active","activity":{"richPresence":"In the woods"}}]}]}
            """;
        private const string KidOffline = """
            {"xuid":"3","state":"Offline","lastSeen":{"deviceType":"Scarlett","titleId":"1","titleName":"Home","timestamp":"2026-12-30T17:09:58"}}
            """;

        public bool FamilyFails { get; set; }
        public bool ArtFails { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var token = request.Headers.TryGetValues("Authorization", out var values) ? values.Single() : "";
            if (token.EndsWith("xsts-expired"))
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            switch (request.RequestUri!.GetLeftPart(UriPartial.Path))
            {
                case "https://userpresence.xboxlive.com/users/me":
                    return Json(token.EndsWith("xsts-kid") ? KidPlaying : Parent);

                case "https://userpresence.xboxlive.com/users/batch":
                    var asked = JsonDocument.Parse(body).RootElement.GetProperty("users").EnumerateArray().Select(u => u.GetString());
                    return Json($"[{string.Join(",", asked.Select(xuid => xuid switch { "1" => Parent, "2" => KidPlaying, "3" => KidOffline, _ => throw new InvalidOperationException($"Unexpected xuid {xuid}") }))}]");

                case "https://accounts.xboxlive.com/family/memberXuid(1)":
                case "https://accounts.xboxlive.com/family/memberXuid(2)":
                    return FamilyFails
                        ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                        : Json("""
                            {"familyId":"9","familyUsers":[
                              {"xuid":"1","gamerTag":"ParentTag","role":"Admin","email":"private-1@example.com","firstName":"private-1"},
                              {"xuid":"3","gamerTag":"KidOffline","role":"Child","email":"private-3@example.com","firstName":"private-3"},
                              {"xuid":"2","gamerTag":"KidPlaying","role":"Child","email":"private-2@example.com","firstName":"private-2"},
                              {"xuid":null,"gamerTag":null,"role":"Child","email":"private-4@example.com","firstName":"private-4"}]}
                            """);

                case "https://titlehub.xboxlive.com/titles/batch/decoration/image":
                    var titleId = JsonDocument.Parse(body).RootElement.GetProperty("titleIds").EnumerateArray().Single().GetString();
                    return ArtFails
                        ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                        : Json(titleId == "200"
                            ? """{"titles":[{"titleId":"200","name":"Hunting Game","displayImage":"http://store-images.s-microsoft.com/image/hunting"}]}"""
                            : """{"titles":[{"titleId":"100","name":"Phone Game","displayImage":"https://images-eds-ssl.xboxlive.com/image?url=phone"}]}""");

                case "https://login.live.com/oauth20_token.srf":
                    return Json("""{"access_token":"access-2","refresh_token":"refresh-2","expires_in":86400}""");
                case "https://user.auth.xboxlive.com/user/authenticate":
                    return Json("""{"Token":"xbl-2"}""");
                case "https://xsts.auth.xboxlive.com/xsts/authorize":
                    return Json($$$"""{"Token":"xsts-2","NotAfter":"{{{DateTime.UtcNow.AddHours(16):O}}}","DisplayClaims":{"xui":[{"uhs":"hash"}]}}""");

                default:
                    throw new InvalidOperationException($"Unexpected request to {request.RequestUri}");
            }
        }

        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
