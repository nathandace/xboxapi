import sys

file_path = '/root/xboxapi/XboxApi/Services/XboxApiService.cs'
with open(file_path, 'r') as f:
    content = f.read()
    
start_str = "public async Task<XboxGames> GetGamesAsync(string username)"
end_str = "public async Task<AchievementTitlesResponse> GetAchievementTitlesAsync"

start_idx = content.find(start_str)
end_idx = content.find(end_str)

if start_idx != -1 and end_idx != -1:
    new_method = r"""public async Task<XboxGames> GetGamesAsync(string username)
    {
        string xuid = "";
        
        // Stap 1: Haal stiekem het XUID op via de werkende Profile-endpoint
        await MakeAuthenticatedApiCallAsync<object>(username, async (authHeader) => {
            var req = new HttpRequestMessage(HttpMethod.Get, "https://profile.xboxlive.com/users/me/profile/settings");
            req.Headers.Add("Authorization", authHeader);
            req.Headers.Add("x-xbl-contract-version", "3");
            var res = await _httpClient.SendAsync(req);
            var str = await res.Content.ReadAsStringAsync();
            var match = System.Text.RegularExpressions.Regex.Match(str, "\"id\"\\s*:\\s*\"(\\d+)\"");
            if (match.Success) xuid = match.Groups[1].Value;
            return res;
        });

        if (string.IsNullOrEmpty(xuid)) throw new Exception("Kon XUID niet ophalen uit profiel!");

        // Stap 2: Gebruik het gestolen XUID om de échte gameslijst op te vragen!
        return await MakeAuthenticatedApiCallAsync<XboxGames>(username, async (authHeader) => {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://titlehub.xboxlive.com/users/xuid({xuid})/titles/titlehistory/decoration/achievement,detail?maxItems=30");
            request.Headers.Add("Authorization", authHeader);
            request.Headers.Add("x-xbl-contract-version", "2");
            request.Headers.Add("Accept", "application/json");
            request.Headers.Add("Accept-Language", "en-US");
            var response = await _httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception($"TitleHub Fout: {response.StatusCode} - {err}"); }
            return response;
        });
    }

    """
    content = content[:start_idx] + new_method + content[end_idx:]
    with open(file_path, 'w') as f:
        f.write(content)
    print("Patch succesvol toegepast! Slimme XUID-zoeker is geactiveerd.")
else:
    print("Fout: Kon de methode niet vinden.")
