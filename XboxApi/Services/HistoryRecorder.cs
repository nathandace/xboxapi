namespace XboxApi.Services;

/// <summary>
/// Checks what the family is playing once a minute and records it, whether or not anyone has the page open
/// </summary>
public class HistoryRecorder : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHistoryService _history;
    private readonly ILogger<HistoryRecorder> _logger;

    /// <summary>
    /// Initializes a new instance of the HistoryRecorder class
    /// </summary>
    /// <param name="scopeFactory">Creates a scope for each check</param>
    /// <param name="history">Where sessions are recorded</param>
    /// <param name="logger">Logger instance</param>
    public HistoryRecorder(IServiceScopeFactory scopeFactory, IHistoryService history, ILogger<HistoryRecorder> logger)
    {
        _scopeFactory = scopeFactory;
        _history = history;
        _logger = logger;
    }

    /// <summary>
    /// Reads the family once and records who is playing
    /// </summary>
    public async Task RecordOnceAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var family = await scope.ServiceProvider.GetRequiredService<IXboxApiService>().GetFamilyStatusAsync();
        _history.Record(family.Members, family.Timestamp);
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        _history.Save();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RecordOnceAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to record play history");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The app is stopping
        }
    }
}
