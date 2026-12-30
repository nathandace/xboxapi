using System.Text.Json.Serialization;

namespace XboxApi.Models;

public class XboxTokenData
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("expires_at")]
    public long ExpiresAt { get; set; }

    [JsonPropertyName("xbl_token")]
    public string XblToken { get; set; } = string.Empty;

    [JsonPropertyName("xsts_token")]
    public string XstsToken { get; set; } = string.Empty;

    [JsonPropertyName("user_hash")]
    public string UserHash { get; set; } = string.Empty;

    [JsonPropertyName("gamertag")]
    public string? Gamertag { get; set; }

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    public bool IsExpired => DateTimeOffset.FromUnixTimeMilliseconds(ExpiresAt) <= DateTimeOffset.UtcNow;
    
    public bool IsExpiringSoon => DateTimeOffset.FromUnixTimeMilliseconds(ExpiresAt) <= DateTimeOffset.UtcNow.AddMinutes(10);
    
    public string AuthorizationHeader => $"XBL3.0 x={UserHash};{XstsToken}";
}

/// <summary>
/// What the user needs to finish a device code sign-in
/// </summary>
public class DeviceSignIn
{
    public string FlowId { get; init; } = string.Empty;
    public string UserCode { get; init; } = string.Empty;
    public string VerificationUri { get; init; } = string.Empty;
    public int Interval { get; init; }
    public int ExpiresIn { get; init; }
}

/// <summary>
/// Server-side record of a sign-in that is waiting for the user
/// </summary>
public class PendingDeviceSignIn
{
    public string Username { get; init; } = string.Empty;
    public string DeviceCode { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; init; }

    public bool IsExpired => ExpiresAt <= DateTimeOffset.UtcNow;
}

public class XboxApiConfig
{
    public const string ClientId = "000000004C12AE6F";
    public const string Scopes = "service::user.auth.xboxlive.com::MBI_SSL";
    public const string DeviceCodeEndpoint = "https://login.live.com/oauth20_connect.srf";
    public const string TokenEndpoint = "https://login.live.com/oauth20_token.srf";
}
