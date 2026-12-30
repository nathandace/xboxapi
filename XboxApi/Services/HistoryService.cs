using System.Text.Json;
using XboxApi.Models;

namespace XboxApi.Services;

public class HistoryService : IHistoryService
{
    /// <summary>
    /// A game seen again within this time continues the same session. This covers restarts of the app or the game.
    /// </summary>
    private static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Sessions under way are written this often, not every minute, to spare a Raspberry Pi's SD card
    /// </summary>
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    private readonly object _lock = new();
    private readonly string _filePath;
    private readonly ILogger<HistoryService> _logger;
    private List<PlaySession> _sessions = new();
    private DateTimeOffset _lastSave;
    private bool _changed;

    /// <summary>
    /// Initializes a new instance of the HistoryService class and loads any saved history
    /// </summary>
    /// <param name="logger">Logger instance</param>
    public HistoryService(ILogger<HistoryService> logger)
    {
        _logger = logger;
        _filePath = Path.Combine(Directory.GetCurrentDirectory(), "history.json");
        Load();
    }

    /// <inheritdoc />
    public void Record(IEnumerable<FamilyMemberStatus> members, DateTimeOffset at)
    {
        lock (_lock)
        {
            var started = false;

            foreach (var member in members.Where(member => member.Game != null))
            {
                var latest = _sessions.LastOrDefault(session => session.Gamertag == member.Gamertag);
                if (latest != null && latest.Game == member.Game && latest.DeviceType == member.DeviceType && at - latest.End <= MaxGap)
                {
                    if (at > latest.End)
                    {
                        latest.End = at;
                        _changed = true;
                    }

                    continue;
                }

                _sessions.Add(new PlaySession
                {
                    Gamertag = member.Gamertag,
                    Game = member.Game!,
                    DeviceType = member.DeviceType,
                    Start = at,
                    End = at
                });
                started = true;
                _changed = true;
            }

            if (started || at - _lastSave >= SaveInterval)
            {
                _changed |= _sessions.RemoveAll(session => session.End < at - Retention) > 0;
                _lastSave = at;
                Save();
            }
        }
    }

    /// <inheritdoc />
    public List<PlaySession> GetSessions(DateTimeOffset since)
    {
        lock (_lock)
        {
            return _sessions
                .Where(session => session.End >= since)
                .OrderByDescending(session => session.Start)
                .Select(session => session.Copy())
                .ToList();
        }
    }

    /// <inheritdoc />
    public void Save()
    {
        lock (_lock)
        {
            if (!_changed)
            {
                return;
            }

            try
            {
                // Write beside the file and swap it in, so losing power cannot leave half a history
                var temporary = _filePath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(_sessions));
                File.Move(temporary, _filePath, overwrite: true);
                _changed = false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save play history");
            }
        }
    }

    private void Load()
    {
        if (!File.Exists(_filePath))
        {
            return;
        }

        try
        {
            _sessions = JsonSerializer.Deserialize<List<PlaySession>>(File.ReadAllText(_filePath)) ?? new();
        }
        catch (JsonException ex)
        {
            // Keep the unreadable file, because the next save would replace it
            var backup = $"{_filePath}.unreadable-{DateTime.UtcNow:yyyyMMddHHmmss}";
            File.Move(_filePath, backup);
            _logger.LogError(ex, "Play history could not be read. It was kept as {Backup} and a new one started", backup);
        }
    }
}
