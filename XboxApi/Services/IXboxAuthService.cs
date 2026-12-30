using XboxApi.Models;

namespace XboxApi.Services;

/// <summary>
/// Interface for Xbox authentication services
/// </summary>
public interface IXboxAuthService
{
    /// <summary>
    /// Starts a device code sign-in, which the user finishes on Microsoft's site
    /// </summary>
    /// <param name="username">The name to save the account under. By default, the one it already has, or its gamertag</param>
    /// <returns>The code to enter and the page to enter it on</returns>
    Task<DeviceSignIn> StartDeviceSignInAsync(string? username);
    
    /// <summary>
    /// Checks a device code sign-in once, and stores the user's tokens if it is finished
    /// </summary>
    /// <param name="flowId">The flow id returned when the sign-in was started</param>
    /// <returns>Xbox token data once the user has signed in, null while still waiting</returns>
    /// <exception cref="InvalidOperationException">The sign-in is unknown, expired or was declined</exception>
    Task<XboxTokenData?> PollDeviceSignInAsync(string flowId);
    
    /// <summary>
    /// Refreshes expired Xbox Live tokens for a user
    /// </summary>
    /// <param name="username">The username to refresh tokens for</param>
    /// <param name="rejectedXstsToken">A token Xbox Live has refused, which is replaced even if it has not expired</param>
    /// <returns>Refreshed Xbox token data</returns>
    Task<XboxTokenData> RefreshTokensAsync(string username, string? rejectedXstsToken = null);
    
    /// <summary>
    /// Whether Microsoft has refused to renew this user's sign-in, so only signing in again will help
    /// </summary>
    /// <param name="username">The username to check</param>
    bool NeedsSignIn(string username);
    
    /// <summary>
    /// Retrieves stored tokens for a user
    /// </summary>
    /// <param name="username">The username to get tokens for</param>
    /// <returns>Xbox token data if found, null otherwise</returns>
    Task<XboxTokenData?> GetTokensAsync(string username);
    
    /// <summary>
    /// Removes a user's authentication tokens
    /// </summary>
    /// <param name="username">The username to remove</param>
    /// <returns>True if user was removed, false if not found</returns>
    Task<bool> RemoveUserAsync(string username);
    
    /// <summary>
    /// Gets a list of all authenticated usernames
    /// </summary>
    /// <returns>List of authenticated usernames</returns>
    Task<List<string>> GetAuthenticatedUsersAsync();
    
    /// <summary>
    /// Retrieves the stored gamertag for a user
    /// </summary>
    /// <param name="username">The username to get gamertag for</param>
    /// <returns>Gamertag if found, null otherwise</returns>
    Task<string?> GetStoredGamertagAsync(string username);
    
    /// <summary>
    /// Loads authentication tokens from persistent storage
    /// </summary>
    Task LoadTokensAsync();
    
    /// <summary>
    /// Saves authentication tokens to persistent storage
    /// </summary>
    Task SaveTokensAsync();
    
    /// <summary>
    /// Gets authentication statistics for all users
    /// </summary>
    /// <returns>Tuple containing total users, expired tokens, and valid tokens counts</returns>
    (int totalUsers, int expiredTokens, int validTokens) GetAuthStats();
}