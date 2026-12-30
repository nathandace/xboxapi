using Microsoft.AspNetCore.Mvc;
using XboxApi.Models;
using XboxApi.Services;

namespace XboxApi.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly IXboxAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// Initializes a new instance of the AuthController class
    /// </summary>
    /// <param name="authService">The Xbox authentication service</param>
    /// <param name="logger">The logger instance</param>
    public AuthController(IXboxAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// Start signing a user in with a code they enter on Microsoft's site
    /// </summary>
    /// <param name="username">The username to authenticate</param>
    /// <returns>The code, the page to enter it on, and the flow id to poll with</returns>
    [HttpPost("device")]
    public async Task<ActionResult<ApiResponse<DeviceSignIn>>> StartDeviceSignIn([FromQuery] string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return BadRequest(new ApiResponse<DeviceSignIn>
            {
                Success = false,
                Error = "Username is required"
            });
        }

        try
        {
            return Ok(new ApiResponse<DeviceSignIn>
            {
                Success = true,
                Data = await _authService.StartDeviceSignInAsync(username)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start sign-in for user {Username}", username);
            return StatusCode(500, new ApiResponse<DeviceSignIn>
            {
                Success = false,
                Error = "Failed to start sign-in with Microsoft"
            });
        }
    }

    /// <summary>
    /// Check whether the user has finished signing in
    /// </summary>
    /// <param name="flowId">The flow id returned when the sign-in was started</param>
    /// <returns>Status "pending" or "complete"; an error if the sign-in expired or was declined</returns>
    [HttpPost("device/poll")]
    public async Task<ActionResult<ApiResponse<object>>> PollDeviceSignIn([FromQuery] string flowId)
    {
        if (string.IsNullOrWhiteSpace(flowId))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Error = "Flow id is required"
            });
        }

        try
        {
            var tokens = await _authService.PollDeviceSignInAsync(flowId);

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Data = tokens == null
                    ? new { Status = "pending" }
                    : new { Status = "complete", tokens.Username, tokens.Gamertag }
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("Sign-in ended without tokens: {Message}", ex.Message);
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Error = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete sign-in");
            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Error = "Authentication failed"
            });
        }
    }

    /// <summary>
    /// Check authentication status for a user
    /// </summary>
    /// <param name="username">The username to check</param>
    /// <returns>Authentication status</returns>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<object>>> GetAuthStatus([FromQuery] string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Error = "Username is required"
            });
        }

        try
        {
            var tokens = await _authService.GetTokensAsync(username);
            
            if (tokens == null)
            {
                return Ok(new ApiResponse<object>
                {
                    Success = true,
                    Data = new { Authenticated = false, Message = "No tokens found for user" }
                });
            }

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Data = new
                {
                    Authenticated = !tokens.IsExpired,
                    tokens.Username,
                    tokens.Gamertag,
                    TokenExpiry = DateTimeOffset.FromUnixTimeMilliseconds(tokens.ExpiresAt),
                    tokens.IsExpired,
                    tokens.IsExpiringSoon
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get auth status for user {Username}", username);
            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Error = "Failed to get authentication status"
            });
        }
    }

    /// <summary>
    /// Refresh tokens for a user
    /// </summary>
    /// <param name="username">The username to refresh tokens for</param>
    /// <returns>Success confirmation</returns>
    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<object>>> RefreshTokens([FromQuery] string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Error = "Username is required"
            });
        }

        try
        {
            var tokens = await _authService.RefreshTokensAsync(username);
            
            return Ok(new ApiResponse<object>
            {
                Success = true,
                Data = new
                {
                    Message = "Tokens refreshed successfully",
                    tokens.Username,
                    tokens.Gamertag,
                    TokenExpiry = DateTimeOffset.FromUnixTimeMilliseconds(tokens.ExpiresAt)
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new ApiResponse<object>
            {
                Success = false,
                Error = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh tokens for user {Username}", username);
            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Error = "Failed to refresh tokens"
            });
        }
    }
}