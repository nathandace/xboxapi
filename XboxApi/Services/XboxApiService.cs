using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using XboxApi.Models;

namespace XboxApi.Services;

public class XboxApiService : IXboxApiService
{
    private readonly HttpClient _httpClient;
    private readonly IXboxAuthService _authService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<XboxApiService> _logger;
    private const int CacheExpirationSeconds = 30;
    private static readonly TimeSpan FamilyCacheDuration = TimeSpan.FromHours(1);
    private static readonly TimeSpan ProgressCacheDuration = TimeSpan.FromMinutes(5);
    private static readonly string[] XboxDeviceTypes = { "Scarlett", "XboxOne", "XboxSeriesX", "Xbox360", "XboxSeriesS" };

    /// <summary>
    /// Initializes a new instance of the XboxApiService class
    /// </summary>
    /// <param name="httpClient">HTTP client for making API requests</param>
    /// <param name="authService">Xbox authentication service</param>
    /// <param name="cache">Memory cache for response caching</param>
    /// <param name="logger">Logger instance</param>
    public XboxApiService(
        HttpClient httpClient, 
        IXboxAuthService authService, 
        IMemoryCache cache,
        ILogger<XboxApiService> logger)
    {
        _httpClient = httpClient;
        _authService = authService;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves Xbox profile information for a user
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <returns>Xbox profile data including gamertag, gamerscore, etc.</returns>
    public async Task<XboxProfile> GetProfileAsync(string username)
    {
        return await MakeAuthenticatedApiCallAsync<XboxProfile>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get,
                    "https://profile.xboxlive.com/users/me/profile/settings?settings=Gamertag,Gamerscore,AccountTier,TenureLevel,XboxOneRep,PreferredColor,RealName,Bio,Location,ModernGamertag,ModernGamertagSuffix,UniqueModernGamertag");
                
                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "3");
                request.Headers.Add("Accept", "application/json");

                return await _httpClient.SendAsync(request);
            });
    }

    /// <summary>
    /// Retrieves Xbox presence information for a user
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <returns>Xbox presence data including online status and current activity</returns>
    public async Task<XboxPresence> GetPresenceAsync(string username)
    {
        return await MakeAuthenticatedApiCallAsync<XboxPresence>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get,
                    "https://userpresence.xboxlive.com/users/me?level=all");
                
                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "3");
                request.Headers.Add("Accept", "application/json");

                return await _httpClient.SendAsync(request);
            });
    }

    /// <summary>
    /// Retrieves Xbox friends list for a user
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <returns>Xbox friends list data</returns>
    public async Task<XboxFriends> GetFriendsAsync(string username)
    {
        return await MakeAuthenticatedApiCallAsync<XboxFriends>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get,
                    "https://social.xboxlive.com/users/me/people");
                
                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "5");
                request.Headers.Add("Accept", "application/json");

                return await _httpClient.SendAsync(request);
            });
    }

    /// <summary>
    /// Retrieves the games someone played recently, with their progress in each
    /// </summary>
    /// <param name="name">An authenticated username, or the gamertag of anyone in the family group</param>
    /// <returns>Recent games, newest first</returns>
    public async Task<XboxGames> GetGamesAsync(string name)
    {
        var player = (await GetHouseholdAsync()).Players.FirstOrDefault(p => p.Gamertag.Equals(name, StringComparison.OrdinalIgnoreCase));

        // Unlike the other services, this one does not accept "me"
        var xuid = player?.Presence.Xuid ?? (await GetPresenceAsync(name)).Xuid;
        return await GetTitlesAsync(player?.ReadBy ?? name, xuid, "titlehistory/decoration/achievement,image");
    }

    /// <summary>
    /// Asks Xbox about the games one person has played
    /// </summary>
    /// <param name="username">The authenticated username to ask as</param>
    /// <param name="xuid">Xbox user id of the person</param>
    /// <param name="query">Which titles, and what to include about them</param>
    /// <returns>The matching titles</returns>
    private async Task<XboxGames> GetTitlesAsync(string username, string xuid, string query)
    {
        return await MakeAuthenticatedApiCallAsync<XboxGames>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get,
                    $"https://titlehub.xboxlive.com/users/xuid({xuid})/titles/{query}");

                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "2");
                request.Headers.Add("Accept", "application/json");
                request.Headers.Add("Accept-Language", "en-US");

                return await _httpClient.SendAsync(request);
            });
    }

    /// <summary>
    /// Retrieves comprehensive status information for a user
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <returns>Combined user status including profile, presence, and games</returns>
    public async Task<UserStatusResponse> GetUserStatusAsync(string username)
    {
        var response = new UserStatusResponse
        {
            Username = username,
            Timestamp = DateTime.UtcNow
        };

        // Use Task.WhenAll for parallel execution but handle errors individually
        var tasks = new[]
        {
            ExecuteSafelyAsync(() => GetProfileAsync(username)),
            ExecuteSafelyAsync(() => GetPresenceAsync(username)),
            ExecuteSafelyAsync(() => GetGamesAsync(username))
        };

        var results = await Task.WhenAll(tasks);

        // Process results
        if (results[0].IsSuccess)
            response.Profile = results[0].Result as XboxProfile;
        else
            response.ProfileError = results[0].Error;

        if (results[1].IsSuccess)
            response.Presence = results[1].Result as XboxPresence;
        else
            response.PresenceError = results[1].Error;

        if (results[2].IsSuccess)
            response.RecentGames = results[2].Result as XboxGames;
        else
            response.GamesError = results[2].Error;

        return response;
    }

    /// <summary>
    /// Retrieves what each member of the family group is doing, on any device
    /// </summary>
    /// <returns>Every family member's status, with an error if some could not be read</returns>
    public async Task<FamilyStatusResponse> GetFamilyStatusAsync()
    {
        var household = await GetHouseholdAsync();
        var members = await Task.WhenAll(household.Players.Select(async player =>
        {
            var active = FindActiveTitle(player.Presence, XboxDeviceTypes.Contains)
                ?? FindActiveTitle(player.Presence, _ => true);
            var coverArt = active == null ? Task.FromResult<string?>(null) : GetCoverArtAsync(household, active.Value.Title.Id);
            var progress = active == null ? null : await GetProgressAsync(player, active.Value.Title.Id);

            return new FamilyMemberStatus
            {
                Gamertag = player.Gamertag,
                Role = player.Role,
                State = player.Presence.State,
                Game = active?.Title.Name,
                CoverArtUrl = await coverArt,
                ProfilePicUrl = player.ProfilePicUrl,
                CurrentGamerscore = progress?.CurrentGamerscore,
                TotalGamerscore = progress?.TotalGamerscore,
                DeviceType = active?.Device.Type ?? player.Presence.Devices.FirstOrDefault()?.Type ?? player.Presence.LastSeen?.DeviceType,
                RichPresence = active?.Title.Activity?.RichPresence,
                // Xbox sends UTC without saying so
                LastSeen = player.Presence.LastSeen is { } seen ? DateTime.SpecifyKind(seen.Timestamp, DateTimeKind.Utc) : null
            };
        }));

        return new FamilyStatusResponse
        {
            Success = household.Error == null,
            Error = household.Error,
            Timestamp = household.ReadAt,
            Members = members
                .OrderByDescending(member => member.Game != null)
                .ThenByDescending(member => member.State != "Offline")
                .ThenByDescending(member => member.LastSeen)
                .ToList()
        };
    }

    /// <summary>
    /// Looks up a game's cover art on Xbox, remembering the answer because the page and Home Assistant ask every minute
    /// </summary>
    /// <param name="household">The household, whose sign-in is used to ask</param>
    /// <param name="titleId">Xbox title id of the game</param>
    /// <returns>URL of a square image, or null if there is none</returns>
    private async Task<string?> GetCoverArtAsync(Household household, string titleId)
    {
        var cacheKey = $"cover_art_{titleId}";
        if (_cache.TryGetValue(cacheKey, out string? cached) || household.ReadBy == null)
        {
            return cached;
        }

        string? url = null;
        try
        {
            var games = await MakeAuthenticatedApiCallAsync<XboxGames>(
                household.ReadBy,
                async (authHeader) =>
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://titlehub.xboxlive.com/titles/batch/decoration/image")
                    {
                        Content = JsonContent.Create(new { pfns = (string[]?)null, titleIds = new[] { titleId } })
                    };

                    request.Headers.Add("Authorization", authHeader);
                    request.Headers.Add("x-xbl-contract-version", "2");
                    request.Headers.Add("Accept", "application/json");
                    request.Headers.Add("Accept-Language", "en-US");

                    return await _httpClient.SendAsync(request);
                });

            url = ToCoverArtUrl(games.Titles.FirstOrDefault()?.DisplayImage);
        }
        catch (Exception ex)
        {
            // Pictures are optional, so never let them hide what is being played
            _logger.LogWarning(ex, "Failed to get cover art for title {TitleId}", titleId);
        }

        _cache.Set(cacheKey, url, url == null ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1));
        return url;
    }

    /// <summary>
    /// Looks up how far someone is through a game, remembering the answer for a few minutes
    /// </summary>
    /// <param name="player">The person playing</param>
    /// <param name="titleId">Xbox title id of the game</param>
    /// <returns>Their progress, or null if it is hidden or the game has no gamerscore</returns>
    private async Task<GameAchievement?> GetProgressAsync(Player player, string titleId)
    {
        var cacheKey = $"progress_{player.Presence.Xuid}_{titleId}";
        if (_cache.TryGetValue(cacheKey, out GameAchievement? cached))
        {
            return cached;
        }

        GameAchievement? progress = null;
        try
        {
            var games = await GetTitlesAsync(player.ReadBy, player.Presence.Xuid, $"titleid({titleId})/decoration/achievement");
            progress = games.Titles.FirstOrDefault()?.Achievement is { TotalGamerscore: > 0 } found ? found : null;
        }
        catch (Exception ex)
        {
            // Like pictures, optional
            _logger.LogWarning(ex, "Failed to get progress in title {TitleId}", titleId);
        }

        _cache.Set(cacheKey, progress, ProgressCacheDuration);
        return progress;
    }

    /// <summary>
    /// Looks up profile pictures, remembering the answer because they rarely change
    /// </summary>
    /// <param name="username">The authenticated username to ask as</param>
    /// <param name="xuids">Xbox user ids of the people</param>
    /// <returns>Picture URL by Xbox user id, without anyone whose picture could not be read</returns>
    private async Task<Dictionary<string, string>> GetProfilePicturesAsync(string username, List<string> xuids)
    {
        var cacheKey = $"profile_pictures_{string.Join(",", xuids.Order())}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, string>? cached))
        {
            return cached!;
        }

        var pictures = new Dictionary<string, string>();
        try
        {
            var profiles = await MakeAuthenticatedApiCallAsync<XboxProfile>(
                username,
                async (authHeader) =>
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://profile.xboxlive.com/users/batch/profile/settings")
                    {
                        Content = JsonContent.Create(new { userIds = xuids, settings = new[] { "GameDisplayPicRaw" } })
                    };

                    request.Headers.Add("Authorization", authHeader);
                    request.Headers.Add("x-xbl-contract-version", "3");
                    request.Headers.Add("Accept", "application/json");

                    return await _httpClient.SendAsync(request);
                });

            foreach (var profile in profiles.ProfileUsers)
            {
                var url = ToSecureUrl(profile.Settings.FirstOrDefault(setting => setting.Id == "GameDisplayPicRaw")?.Value?.ToString());
                if (url != null)
                {
                    // The original is 1080 pixels wide and can be over a megabyte
                    pictures[profile.Id] = url.Contains('?') ? url + "&w=208&h=208" : url;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get profile pictures");
        }

        _cache.Set(cacheKey, pictures, FamilyCacheDuration);
        return pictures;
    }

    /// <summary>
    /// Makes a cover art URL secure and, where the host can resize, small
    /// </summary>
    /// <param name="displayImage">The image URL from Xbox, up to 2160 pixels wide</param>
    /// <returns>The URL to show, or null if there is no usable image</returns>
    private static string? ToCoverArtUrl(string? displayImage)
    {
        var url = ToSecureUrl(displayImage);
        return url != null && new Uri(url) is { Host: "store-images.s-microsoft.com", Query: "" } ? url + "?w=256&h=256" : url;
    }

    /// <summary>
    /// Makes an image URL use https
    /// </summary>
    /// <param name="url">The URL from Xbox, which is often plain http</param>
    /// <returns>The secure URL, or null if there is none</returns>
    private static string? ToSecureUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            return null;
        }

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "https://" + url[7..] : url;
    }

    /// <summary>
    /// Retrieves combined Xbox status for all signed-in users and their family groups
    /// </summary>
    /// <returns>Combined status showing active games and players</returns>
    public async Task<XboxStatusResponse> GetCombinedStatusAsync()
    {
        // Check cache first
        const string cacheKey = "xbox_combined_status";
        if (_cache.TryGetValue(cacheKey, out XboxStatusResponse? cachedResponse))
        {
            return cachedResponse!;
        }

        var users = await _authService.GetAuthenticatedUsersAsync();
        if (!users.Any())
        {
            var emptyResponse = new XboxStatusResponse
            {
                Success = true,
                ActiveGame = new ActiveGame
                {
                    Id = "none",
                    Name = "No Game",
                    CoverArtUrl = null,
                    DeviceType = "none",
                    RichPresence = null
                },
                Users = new List<UserInGame>(),
                Timestamp = DateTime.UtcNow
            };
            _cache.Set(cacheKey, emptyResponse, TimeSpan.FromSeconds(CacheExpirationSeconds));
            return emptyResponse;
        }

        var household = await GetHouseholdAsync();
        var activeUsers = household.Players.Select(FindActiveGame).Where(u => u != null).ToList();

        var response = new XboxStatusResponse
        {
            Success = true,
            Timestamp = DateTime.UtcNow
        };
        
        if (activeUsers.Any())
        {
            var firstUser = activeUsers.First()!;
            var coverArt = GetCoverArtAsync(household, firstUser.GameId);
            var progress = await GetProgressAsync(firstUser.Player, firstUser.GameId);
            response.ActiveGame = new ActiveGame
            {
                Id = firstUser.GameId,
                Name = firstUser.GameName,
                CoverArtUrl = await coverArt,
                CurrentGamerscore = progress?.CurrentGamerscore,
                TotalGamerscore = progress?.TotalGamerscore,
                DeviceType = firstUser.DeviceType,
                RichPresence = firstUser.RichPresence
            };

            response.Users = activeUsers.Select(u => ToUserInGame(u!)).ToList();
        }
        else
        {
            // No active game - provide a consistent structure for Home Assistant
            response.ActiveGame = new ActiveGame
            {
                Id = "none",
                Name = "No Game",
                CoverArtUrl = null,
                DeviceType = "none",
                RichPresence = null
            };
            response.Users = new List<UserInGame>();
        }

        _cache.Set(cacheKey, response, TimeSpan.FromSeconds(CacheExpirationSeconds));
        return response;
    }

    /// <summary>
    /// Retrieves all players currently playing a specific game
    /// </summary>
    /// <param name="gameId">The Xbox game ID to search for</param>
    /// <returns>List of users currently playing the specified game</returns>
    public async Task<List<UserInGame>> GetPlayersInGameAsync(string gameId)
    {
        var household = await GetHouseholdAsync();
        return household.Players
            .Select(FindActiveGame)
            .Where(game => game?.GameId == gameId)
            .Select(game => ToUserInGame(game!))
            .ToList();
    }

    /// <summary>
    /// Gets the presence of every signed-in user and everyone in their family groups, each person once
    /// </summary>
    /// <returns>Signed-in users first, then family, with an error if anyone could not be read</returns>
    private async Task<Household> GetHouseholdAsync()
    {
        const string cacheKey = "xbox_household";
        if (_cache.TryGetValue(cacheKey, out Household? cached))
        {
            return cached!;
        }

        var usernames = await _authService.GetAuthenticatedUsersAsync();
        var signedInResults = await Task.WhenAll(usernames.Select(GetSignedInPlayerAsync));

        // Usernames are only labels, so one Xbox account can be saved under several
        var signedIn = signedInResults.OfType<Player>().DistinctBy(player => player.Presence.Xuid).ToList();
        var families = await Task.WhenAll(signedIn.Select(GetFamilyPlayersAsync));

        // The same person can be in several families. A sign-in that may see their activity beats one that may not.
        var family = families.OfType<List<Player>>().SelectMany(players => players)
            .GroupBy(player => player.Presence.Xuid)
            .Select(group => group.OrderByDescending(p => p.Presence.State != "Offline").ThenByDescending(p => p.Presence.LastSeen != null).First())
            .ToDictionary(player => player.Presence.Xuid);

        var signedInXuids = signedIn.Select(player => player.Presence.Xuid).ToHashSet();
        var everyone = signedIn
            .Select(player => player with { Role = family.GetValueOrDefault(player.Presence.Xuid)?.Role })
            .Concat(family.Values.Where(player => !signedInXuids.Contains(player.Presence.Xuid)))
            .ToList();

        if (everyone.Count > 0)
        {
            var pictures = await GetProfilePicturesAsync(everyone[0].ReadBy, everyone.Select(player => player.Presence.Xuid).ToList());
            everyone = everyone.Select(player => player with { ProfilePicUrl = pictures.GetValueOrDefault(player.Presence.Xuid) }).ToList();
        }

        var error = signedInResults.Contains(null) ? "Could not read presence for every signed-in account"
            : families.Any(players => players == null) ? "Could not read the family group"
            : null;

        var household = new Household(everyone, error, DateTime.UtcNow, signedIn.FirstOrDefault()?.Username);
        _cache.Set(cacheKey, household, TimeSpan.FromSeconds(CacheExpirationSeconds));
        return household;
    }

    /// <summary>
    /// Gets a signed-in user's own presence
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <returns>The player, or null if Xbox Live could not be read</returns>
    private async Task<Player?> GetSignedInPlayerAsync(string username)
    {
        try
        {
            var gamertag = await _authService.GetStoredGamertagAsync(username) ?? username;
            return new Player(username, gamertag, null, await GetPresenceAsync(username), username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get presence for user {Username}", username);
            return null;
        }
    }

    /// <summary>
    /// Gets the presence of everyone in a signed-in user's family group, including that user
    /// </summary>
    /// <param name="signedIn">The signed-in player whose family to read</param>
    /// <returns>The family members, or null if Xbox Live could not be read</returns>
    private async Task<List<Player>?> GetFamilyPlayersAsync(Player signedIn)
    {
        try
        {
            var members = (await GetFamilyAsync(signedIn.Username, signedIn.Presence.Xuid))
                .Where(member => !string.IsNullOrEmpty(member.Xuid) && !string.IsNullOrEmpty(member.Gamertag))
                .ToDictionary(member => member.Xuid!);
            if (members.Count == 0)
            {
                return new List<Player>();
            }

            var presences = await GetPresenceBatchAsync(signedIn.Username, members.Keys);
            return presences
                .Where(presence => members.ContainsKey(presence.Xuid))
                .Select(presence => new Player(members[presence.Xuid].Gamertag!, members[presence.Xuid].Gamertag!, members[presence.Xuid].Role, presence, signedIn.Username))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read the family group for user {Username}", signedIn.Username);
            return null;
        }
    }

    /// <summary>
    /// Retrieves the members of a user's family group. Microsoft does not document this endpoint.
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <param name="xuid">That user's Xbox user id</param>
    /// <returns>Family members, cached because the group rarely changes</returns>
    private async Task<List<FamilyUser>> GetFamilyAsync(string username, string xuid)
    {
        var cacheKey = $"xbox_family_{xuid}";
        if (_cache.TryGetValue(cacheKey, out List<FamilyUser>? cached))
        {
            return cached!;
        }

        var family = await MakeAuthenticatedApiCallAsync<XboxFamily>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get,
                    $"https://accounts.xboxlive.com/family/memberXuid({xuid})");

                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "2");
                request.Headers.Add("Accept", "application/json");

                return await _httpClient.SendAsync(request);
            });

        _cache.Set(cacheKey, family.FamilyUsers, FamilyCacheDuration);
        return family.FamilyUsers;
    }

    /// <summary>
    /// Retrieves presence for several people in one call
    /// </summary>
    /// <param name="username">The authenticated username</param>
    /// <param name="xuids">Xbox user ids to look up</param>
    /// <returns>Presence for each person, as far as their privacy settings allow</returns>
    private async Task<List<XboxPresence>> GetPresenceBatchAsync(string username, IEnumerable<string> xuids)
    {
        return await MakeAuthenticatedApiCallAsync<List<XboxPresence>>(
            username,
            async (authHeader) =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "https://userpresence.xboxlive.com/users/batch")
                {
                    Content = JsonContent.Create(new { users = xuids, level = "all" })
                };

                request.Headers.Add("Authorization", authHeader);
                request.Headers.Add("x-xbl-contract-version", "3");
                request.Headers.Add("Accept", "application/json");

                return await _httpClient.SendAsync(request);
            });
    }

    /// <summary>
    /// Makes an authenticated API call to Xbox Live services
    /// </summary>
    /// <typeparam name="T">The expected response type</typeparam>
    /// <param name="username">The authenticated username</param>
    /// <param name="apiCall">Function that makes the API call with authentication header</param>
    /// <returns>Deserialized response of type T</returns>
    private async Task<T> MakeAuthenticatedApiCallAsync<T>(
        string username, 
        Func<string, Task<HttpResponseMessage>> apiCall)
    {
        var tokens = await _authService.GetTokensAsync(username);
        if (tokens == null)
        {
            throw new UnauthorizedAccessException($"No tokens found for user: {username}");
        }

        // Check if token needs refresh
        if (tokens.IsExpiringSoon)
        {
            tokens = await _authService.RefreshTokensAsync(username);
        }

        var response = await apiCall(tokens.AuthorizationHeader);
        
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            _logger.LogWarning("Received 401 for {Username}, attempting token refresh", username);
            tokens = await _authService.RefreshTokensAsync(username, tokens.XstsToken);
            response = await apiCall(tokens.AuthorizationHeader);
        }

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        
        return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException($"Failed to deserialize response of type {typeof(T).Name}");
    }

    /// <summary>
    /// Executes an operation safely, catching and logging any exceptions
    /// </summary>
    /// <typeparam name="T">The expected result type</typeparam>
    /// <param name="operation">The operation to execute</param>
    /// <returns>Safe result containing either the result or error information</returns>
    private async Task<SafeResult> ExecuteSafelyAsync<T>(Func<Task<T>> operation)
    {
        try
        {
            var result = await operation();
            return new SafeResult { IsSuccess = true, Result = result };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Operation failed safely");
            return new SafeResult { IsSuccess = false, Error = ex.Message };
        }
    }

    /// <summary>
    /// Finds the game a player is currently playing on an Xbox console
    /// </summary>
    /// <param name="player">The player and their presence</param>
    /// <returns>Active game information if found, null otherwise</returns>
    private static ActiveGameInfo? FindActiveGame(Player player)
    {
        if (FindActiveTitle(player.Presence, XboxDeviceTypes.Contains) is not { } active)
        {
            return null;
        }

        return new ActiveGameInfo
        {
            Player = player,
            GameId = active.Title.Id,
            GameName = active.Title.Name,
            DeviceType = active.Device.Type,
            RichPresence = active.Title.Activity?.RichPresence
        };
    }

    private static UserInGame ToUserInGame(ActiveGameInfo active) => new()
    {
        Username = active.Player.Username,
        Gamertag = active.Player.Gamertag,
        Game = active.GameName,
        ProfilePicUrl = active.Player.ProfilePicUrl
    };

    /// <summary>
    /// Finds the title in the foreground on the first matching device
    /// </summary>
    /// <param name="presence">Xbox presence data</param>
    /// <param name="includeDevice">Which device types to look at</param>
    /// <returns>The device and title, or null if nothing but the home screen is open</returns>
    private static (Device Device, Title Title)? FindActiveTitle(XboxPresence presence, Func<string, bool> includeDevice)
    {
        foreach (var device in presence.Devices.Where(device => includeDevice(device.Type)))
        {
            var title = device.Titles.FirstOrDefault(t => t.Placement == "Full" && t.State == "Active" && t.Name != "Home");
            if (title != null)
            {
                return (device, title);
            }
        }

        return null;
    }

    /// <param name="ReadBy">The authenticated username whose sign-in can see this person</param>
    private record Player(string Username, string Gamertag, string? Role, XboxPresence Presence, string ReadBy, string? ProfilePicUrl = null);

    private record Household(List<Player> Players, string? Error, DateTime ReadAt, string? ReadBy);

    private class SafeResult
    {
        public bool IsSuccess { get; init; }
        public object? Result { get; init; }
        public string? Error { get; init; }
    }

    private class ActiveGameInfo
    {
        public required Player Player { get; init; }
        public string GameId { get; init; } = string.Empty;
        public string GameName { get; init; } = string.Empty;
        public string? DeviceType { get; init; }
        public string? RichPresence { get; init; }
    }
}