import re

file_path = '/root/xboxapi/XboxApi/Models/XboxApiResponses.cs'
with open(file_path, 'r') as f:
    content = f.read()

# 1. Vervang de directe (foute) properties door het slimme 'achievement' mapje
content = re.sub(
    r'\[JsonPropertyName\("earnedAchievements"\)\].*?public int TotalGamerscore \{ get; set; \}',
    r'''[System.Text.Json.Serialization.JsonPropertyName("achievement")]
    public GameAchievement? Achievement { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public int CurrentAchievements => Achievement?.CurrentAchievements ?? 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public int CurrentGamerscore => Achievement?.CurrentGamerscore ?? 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public int TotalGamerscore => Achievement?.TotalGamerscore ?? 0;''',
    content,
    flags=re.DOTALL
)

# 2. Voeg de nieuwe blauwdruk voor het mapje toe net boven TitleHistory
class_def = r'''
public class GameAchievement
{
    [System.Text.Json.Serialization.JsonPropertyName("currentAchievements")]
    public int CurrentAchievements { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("currentGamerscore")]
    public int CurrentGamerscore { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("totalGamerscore")]
    public int TotalGamerscore { get; set; }
}

public class TitleHistory'''

content = content.replace("public class TitleHistory", class_def)

with open(file_path, 'w') as f:
    f.write(content)

print("Blauwdruk (Models) succesvol gepatcht! Microsoft-mapje wordt nu geopend.")
