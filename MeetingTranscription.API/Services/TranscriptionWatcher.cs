namespace MeetingTranscription.API.Services;

/// <summary>
/// Фоновый наблюдатель: периодически просматривает папку на предмет новых
/// результатов транскрибации (папки с words.json + speakers.json) и
/// автоматически импортирует их в базу данных. Папка только читается.
/// </summary>
public class TranscriptionWatcher : BackgroundService
{
    private readonly ILogger<TranscriptionWatcher> _log;
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;

    public TranscriptionWatcher(
        ILogger<TranscriptionWatcher> log,
        IServiceScopeFactory scopes,
        IConfiguration config)
    {
        _log = log;
        _scopes = scopes;
        _config = config;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = _config.GetValue<int?>("Watch:IntervalSeconds") ?? 10;
        _log.LogInformation("Наблюдатель: папка {Folder}, интервал {Interval} с", WatchFolder(), interval);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(interval));
        do
        {
            try
            {
                await ScanAsync();
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Ошибка просмотра папки");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken) is true);
    }

    private string WatchFolder() =>
        _config["Watch:Folder"] ?? Path.Combine(AppContext.BaseDirectory, "watch");

    private async Task ScanAsync()
    {
        var root = WatchFolder();
        if (!Directory.Exists(root)) return;

        using var scope = _scopes.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<TranscriptionImportService>();

        foreach (var dir in EnumerateCandidateDirectories(root))
        {
            try
            {
                var result = await importer.ImportFolderAsync(dir);
                if (result is null) continue;
                _log.LogInformation(result.Created
                    ? "Автоимпорт: встреча «{Title}», реплик: {Utterances}"
                    : "Автоимпорт: догружены реплики встречи «{Title}»: {Utterances}",
                    result.Title, result.Utterances);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Не удалось импортировать {Dir}", dir);
            }
        }
    }

    /// <summary>Обход каталогов с обрезкой поддеревьев служебных папок на любом уровне.</summary>
    private static IEnumerable<string> EnumerateCandidateDirectories(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            List<string> children;
            try
            {
                children = Directory.EnumerateDirectories(current).ToList();
            }
            catch (Exception)
            {
                // Недоступный каталог пропускаем целиком
                continue;
            }
            foreach (var dir in children)
            {
                // Служебные и тяжёлые деревья пропускаем целиком, не заходя внутрь
                var name = Path.GetFileName(dir);
                if (name is ".venv" or ".git" or "runs" or "hf-cache" or "obj" or "bin") continue;
                yield return dir;
                pending.Push(dir);
            }
        }
    }
}