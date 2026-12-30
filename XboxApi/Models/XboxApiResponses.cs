using System.Text.Json.Serialization;

namespace XboxApi.Models;

// Xbox Live API Response Models
public class XboxProfile
{
    [JsonPropertyName("profileUsers")]
    public List<ProfileUser> ProfileUsers { get; set; } = new();
}

public class ProfileUser
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("hostId")]
    public string HostId { get; set; } = string.Empty;

    [JsonPropertyName("settings")]
    public List<ProfileSetting> Settings { get; set; } = new();
}

public class ProfileSetting
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public object Value { get; set; } = string.Empty;
}

public class XboxPresence
{
    [JsonPropertyName("xuid")]
    public string Xuid { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("devices")]
    public List<Device> Devices { get; set; } = new();

    [JsonPropertyName("lastSeen")]
    public LastSeen? LastSeen { get; set; }
}

public class LastSeen
{
    [JsonPropertyName("deviceType")]
    public string? DeviceType { get; set; }

    [JsonPropertyName("titleName")]
    public string? TitleName { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// The family group. Xbox also sends names, emails and purchase settings, which are deliberately not read.
/// </summary>
public class XboxFamily
{
    [JsonPropertyName("familyUsers")]
    public List<FamilyUser> FamilyUsers { get; set; } = new();
}

public class FamilyUser
{
    [JsonPropertyName("xuid")]
    public string? Xuid { get; set; }

    [JsonPropertyName("gamerTag")]
    public string? Gamertag { get; set; }

    [JsonPropertyName("role")]
    public string? Role { get; set; }
}

public class Device
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("titles")]
    public List<Title> Titles { get; set; } = new();
}

public class Title
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("placement")]
    public string Placement { get; set; } = string.Empty;

    [JsonPropertyName("activity")]
    public Activity? Activity { get; set; }
}

public class Activity
{
    [JsonPropertyName("richPresence")]
    public string RichPresence { get; set; } = string.Empty;
}

public class XboxFriends
{
    [JsonPropertyName("people")]
    public List<Friend> People { get; set; } = new();
}

public class Friend
{
    [JsonPropertyName("xuid")]
    public string Xuid { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("realName")]
    public string RealName { get; set; } = string.Empty;

    [JsonPropertyName("displayPicRaw")]
    public string DisplayPicRaw { get; set; } = string.Empty;

    [JsonPropertyName("presenceState")]
    public string PresenceState { get; set; } = string.Empty;

    [JsonPropertyName("presenceText")]
    public string PresenceText { get; set; } = string.Empty;
}

public class XboxGames
{
    [JsonPropertyName("titles")]
    public List<GameTitle> Titles { get; set; } = new();
}

public class GameTitle
{
    [JsonPropertyName("titleId")]
    public string TitleId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("displayImage")]
    public string DisplayImage { get; set; } = string.Empty;

    [JsonPropertyName("lastPlayed")]
    public DateTime? LastPlayed { get; set; }

    [JsonPropertyName("titleHistory")]
    public TitleHistory? TitleHistory { get; set; }

    [JsonPropertyName("achievement")]
    public GameAchievement? Achievement { get; set; }
}

/// <summary>
/// Progress in one game. Xbox also sends a total number of achievements, but it is 0 for many games.
/// </summary>
public class GameAchievement
{
    [JsonPropertyName("currentAchievements")]
    public int CurrentAchievements { get; set; }

    [JsonPropertyName("currentGamerscore")]
    public int CurrentGamerscore { get; set; }

    [JsonPropertyName("totalGamerscore")]
    public int TotalGamerscore { get; set; }
}

public class TitleHistory
{
    [JsonPropertyName("lastTimePlayed")]
    public DateTime? LastTimePlayed { get; set; }
}

// API Response Models
public class XboxStatusResponse
{
    public bool Success { get; set; } = true;
    public ActiveGame? ActiveGame { get; set; }
    public List<UserInGame> Users { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class ActiveGame
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? CoverArtUrl { get; set; }
    public string? DeviceType { get; set; }
    public string? RichPresence { get; set; }
    public int? CurrentGamerscore { get; set; }
    public int? TotalGamerscore { get; set; }
}

public class UserInGame
{
    public string Username { get; set; } = string.Empty;
    public string Gamertag { get; set; } = string.Empty;
    public string Game { get; set; } = string.Empty;
    public string? ProfilePicUrl { get; set; }
}

public class FamilyStatusResponse
{
    public bool Success { get; set; } = true;
    public string? Error { get; set; }
    public List<FamilyMemberStatus> Members { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class FamilyMemberStatus
{
    public string Gamertag { get; set; } = string.Empty;
    public string? Role { get; set; }
    public string State { get; set; } = string.Empty;
    public string? Game { get; set; }
    public string? CoverArtUrl { get; set; }
    public string? DeviceType { get; set; }
    public string? RichPresence { get; set; }
    public string? ProfilePicUrl { get; set; }
    public int? CurrentGamerscore { get; set; }
    public int? TotalGamerscore { get; set; }
    public DateTime? LastSeen { get; set; }
}

/// <summary>
/// One stretch of time someone spent in one game, accurate to about a minute
/// </summary>
public class PlaySession
{
    public string Gamertag { get; set; } = string.Empty;
    public string Game { get; set; } = string.Empty;
    public string? DeviceType { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }

    /// <summary>
    /// Whether the game was still being played at the last check or two
    /// </summary>
    public bool Ongoing => DateTimeOffset.UtcNow - End < TimeSpan.FromMinutes(3);

    public PlaySession Copy() => (PlaySession)MemberwiseClone();
}

public class HistoryResponse
{
    public bool Success { get; set; } = true;
    public List<PlaySession> Sessions { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class UserStatusResponse
{
    public bool Success { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public XboxProfile? Profile { get; set; }
    public XboxPresence? Presence { get; set; }
    public XboxGames? RecentGames { get; set; }
    public string? ProfileError { get; set; }
    public string? PresenceError { get; set; }
    public string? GamesError { get; set; }
}

public class ApiResponse<T>
{
    public bool Success { get; set; } = true;
    public T? Data { get; set; }
    public string? Error { get; set; }
    public string? Action { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class AuthenticatedUser
{
    public string Username { get; set; } = string.Empty;
    public string Gamertag { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool NeedsSignIn { get; set; }
    public DateTime? TokenExpiry { get; set; }
    public int TokenAge { get; set; }
    public int EstimatedRefreshDaysLeft { get; set; }
    public DateTime? AuthTimestamp { get; set; }
}