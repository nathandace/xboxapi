using Microsoft.Extensions.Logging.Abstractions;
using XboxApi.Models;
using XboxApi.Services;

namespace XboxApi.Tests;

[Collection(AppCollection.Name)]
public sealed class HistoryServiceTests : IDisposable
{
    private static readonly DateTimeOffset Evening = new(2026, 12, 29, 21, 0, 0, TimeSpan.Zero);

    private readonly string _originalDirectory = Directory.GetCurrentDirectory();
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("xboxapi-tests-").FullName;
    private HistoryService _history;

    public HistoryServiceTests()
    {
        Directory.SetCurrentDirectory(_workDirectory);
        _history = Open();
    }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(_originalDirectory);
        Directory.Delete(_workDirectory, recursive: true);
    }

    [Fact]
    public void Checks_a_minute_apart_make_one_session()
    {
        for (var minute = 0; minute <= 90; minute++)
        {
            See("Fortnite", minute);
        }

        var session = Assert.Single(All());
        Assert.Equal(Evening, session.Start);
        Assert.Equal(Evening.AddMinutes(90), session.End);
    }

    [Fact]
    public void Changing_game_starts_a_new_session()
    {
        See("Fortnite", 0);
        See("Fortnite", 1);
        See("Minecraft", 2);

        Assert.Equal(new[] { "Minecraft", "Fortnite" }, All().Select(s => s.Game));
        Assert.Equal(Evening.AddMinutes(1), All().Last().End);
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Only_a_short_gap_continues_the_session(int gapMinutes, int expectedSessions)
    {
        See("Fortnite", 0);
        See(null, 1);
        See("Fortnite", gapMinutes);

        Assert.Equal(expectedSessions, All().Count);
    }

    [Fact]
    public void Children_playing_at_once_are_recorded_separately()
    {
        for (var minute = 0; minute < 3; minute++)
        {
            _history.Record(new[] { Member("KidOne", "Fortnite"), Member("KidTwo", "Fortnite") }, Evening.AddMinutes(minute));
        }

        Assert.Equal(new[] { "KidOne", "KidTwo" }, All().Select(s => s.Gamertag).Order());
    }

    [Fact]
    public void A_session_continues_after_the_app_restarts()
    {
        See("Fortnite", 0);
        See("Fortnite", 6);
        _history = Open();
        See("Fortnite", 8);

        var session = Assert.Single(All());
        Assert.Equal(Evening, session.Start);
        Assert.Equal(Evening.AddMinutes(8), session.End);
    }

    [Fact]
    public void Sessions_are_dropped_after_ninety_days()
    {
        See("Old Game", 0);
        See("New Game", 60 * 24 * 91);

        Assert.Equal("New Game", Assert.Single(All()).Game);
    }

    [Fact]
    public void Nothing_is_written_when_nothing_has_changed()
    {
        See("Fortnite", 0);
        File.Delete("history.json");

        _history.Save();
        See(null, 30);

        Assert.False(File.Exists("history.json"));
    }

    [Fact]
    public void An_unreadable_file_is_kept_not_overwritten()
    {
        File.WriteAllText("history.json", "[{ broken");
        _history = Open();
        See("Fortnite", 0);

        Assert.Single(All());
        Assert.Equal("[{ broken", File.ReadAllText(Assert.Single(Directory.GetFiles(".", "history.json.unreadable-*"))));
    }

    private static HistoryService Open() => new(NullLogger<HistoryService>.Instance);

    private List<PlaySession> All() => _history.GetSessions(DateTimeOffset.MinValue);

    private void See(string? game, int minute) =>
        _history.Record(new[] { Member("KidOne", game) }, Evening.AddMinutes(minute));

    private static FamilyMemberStatus Member(string gamertag, string? game) =>
        new() { Gamertag = gamertag, Game = game, State = "Online", DeviceType = "Scarlett" };
}
