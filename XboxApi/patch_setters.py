file_path = '/root/xboxapi/XboxApi/Models/XboxApiResponses.cs'
with open(file_path, 'r') as f:
    content = f.read()

content = content.replace(
    "public int CurrentAchievements => Achievement?.CurrentAchievements ?? 0;",
    "private int? _currentAchievements;\n    public int CurrentAchievements { get => _currentAchievements ?? Achievement?.CurrentAchievements ?? 0; set => _currentAchievements = value; }"
)
content = content.replace(
    "public int CurrentGamerscore => Achievement?.CurrentGamerscore ?? 0;",
    "private int? _currentGamerscore;\n    public int CurrentGamerscore { get => _currentGamerscore ?? Achievement?.CurrentGamerscore ?? 0; set => _currentGamerscore = value; }"
)
content = content.replace(
    "public int TotalGamerscore => Achievement?.TotalGamerscore ?? 0;",
    "private int? _totalGamerscore;\n    public int TotalGamerscore { get => _totalGamerscore ?? Achievement?.TotalGamerscore ?? 0; set => _totalGamerscore = value; }"
)

with open(file_path, 'w') as f:
    f.write(content)
print("Schrijfrechten (setters) succesvol hersteld!")
