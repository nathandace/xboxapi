using Microsoft.AspNetCore.Mvc;
using XboxApi.Models;
using XboxApi.Services;

namespace XboxApi.Controllers;

[ApiController]
[Route("xbox")]
public class XboxController : ControllerBase
{
    private readonly IXboxApiService _xboxApiService;
    private readonly IXboxAuthService _authService;
    private readonly ILogger<XboxController> _logger;

    public XboxController(
        IXboxApiService xboxApiService, 
        IXboxAuthService authService,
        ILogger<XboxController> logger)
    {
        _xboxApiService = xboxApiService;
        _authService = authService;
        _logger = logger;
    }

    [HttpGet("status")]
    public async Task<ActionResult<XboxStatusResponse>> GetCombinedStatus()
    {
        var response = await _xboxApiService.GetCombinedStatusAsync();

        // Als er GEEN game actief is (Id is "none" of Name is "No Game"), reset de stats naar 0 en skip de zoektocht
        if (response?.ActiveGame == null || 
            response.ActiveGame.Id == "none" || 
            response.ActiveGame.Name == "No Game")
        {
            if (response?.ActiveGame != null)
            {
                response.ActiveGame.CurrentAchievements = 0;
                response.ActiveGame.CurrentGamerscore = 0;
                response.ActiveGame.TotalGamerscore = 0;
            }
            return Ok(response);
        }

        try
        {
            var users = await _authService.GetAuthenticatedUsersAsync();
            var firstUser = users.FirstOrDefault();
            if (firstUser != null)
            {
                var gamesHist = await _xboxApiService.GetGamesAsync(firstUser);
                if (gamesHist?.Titles != null)
                {
                    // Alleen zoeken als er echt een game draait
                    var currentHist = gamesHist.Titles.FirstOrDefault(t => 
                        !string.IsNullOrEmpty(t.Name) && 
                        (t.Name.Contains(response.ActiveGame.Name, StringComparison.OrdinalIgnoreCase) || 
                         response.ActiveGame.Name.Contains(t.Name, StringComparison.OrdinalIgnoreCase) ||
                         (response.ActiveGame.Name.Contains("Forza", StringComparison.OrdinalIgnoreCase) && t.Name.Contains("Horizon 6", StringComparison.OrdinalIgnoreCase))));

                    if (currentHist != null)
                    {
                        response.ActiveGame.CurrentAchievements = currentHist.CurrentAchievements;
                        response.ActiveGame.CurrentGamerscore = currentHist.CurrentGamerscore;
                        response.ActiveGame.TotalGamerscore = currentHist.TotalGamerscore;
                    }

                    // Vul de gamerscore in het hoofdprofiel
                    var firstProfile = response.Users?.FirstOrDefault();
                    if (firstProfile != null && currentHist != null)
                    {
                        firstProfile.GamerScore = currentHist.CurrentGamerscore.ToString();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Fout bij het koppelen van de data: {ex.Message}");
        }

        return Ok(response);
    }
}
