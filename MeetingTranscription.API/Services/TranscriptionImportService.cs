using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Data;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.API.Services;

/// <summary>
/// Импорт результатов транскрибации:
/// — из файлов конвейера в папке (words.json, speakers.json, transcript.md);
/// — из файлов, выбранных пользователем в web-интерфейсе (api/import).
/// Многошаговые импорты выполняются в транзакции: «удалить прежнее + добавить новое»
/// либо применяется целиком, либо не применяется вовсе.
/// </summary>
public class TranscriptionImportService
{
    private readonly MeetingTranscriptionContext _db;
    private readonly IRepository<Meeting> _meetings;
    private readonly IRepository<Recording> _recordings;
    private readonly IRepository<Word> _words;
    private readonly IRepository<VoiceInterval> _voiceIntervals;
    private readonly IRepository<Speaker> _speakers;
    private readonly IUtteranceRepository _utterances;
    private readonly ILogger<TranscriptionImportService> _log;

    // Папки, о проблемах которых уже сообщено в журнал — чтобы наблюдатель
    // не спамил одинаковыми предупреждениями каждые несколько секунд
    private static readonly ConcurrentDictionary<string, byte> WarnedFolders = new();

    public TranscriptionImportService(
        MeetingTranscriptionContext db,
        IRepository<Meeting> meetings,
        IRepository<Recording> recordings,
        IRepository<Word> words,
        IRepository<VoiceInterval> voiceIntervals,
        IRepository<Speaker> speakers,
        IUtteranceRepository utterances,
        ILogger<TranscriptionImportService> log)
    {
        _db = db;
        _meetings = meetings;
        _recordings = recordings;
        _words = words;
        _voiceIntervals = voiceIntervals;
        _speakers = speakers;
        _utterances = utterances;
        _log = log;
    }

    /// <summary>Импорт слов записи из words.json. Null — запись не найдена.</summary>
    public async Task<int?> ImportWordsAsync(Guid recordingId, List<WordDto> dtos)
    {
        var recording = await _recordings.GetByIdAsync(recordingId);
        if (recording is null) return null;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // Повторный импорт заменяет прежние слова записи
        await _words.DeleteWhereAsync(w => w.RecordingId == recordingId);
        await _words.AddRangeAsync(dtos.Select(d => new Word
        {
            RecordingId = recordingId,
            Text = d.text,
            StartTime = d.start,
            EndTime = d.end,
        }));

        await transaction.CommitAsync();
        await AdvanceStatusAsync(recording.MeetingId, "транскрибирована");
        _log.LogInformation("Импортировано {Count} слов записи {RecordingId}", dtos.Count, recordingId);
        return dtos.Count;
    }

    /// <summary>Импорт интервалов голосов и спикеров из speakers.json. Null — запись не найдена.</summary>
    public async Task<(int Intervals, int NewSpeakers)?> ImportSpeakersAsync(Guid recordingId, SpeakersDto dto)
    {
        var recording = await _recordings.GetByIdAsync(recordingId);
        if (recording is null) return null;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // Повторный импорт заменяет прежние интервалы записи
        await _voiceIntervals.DeleteWhereAsync(v => v.RecordingId == recordingId);
        var intervals = dto.turns.Select(t => new VoiceInterval
        {
            RecordingId = recordingId,
            StartTime = t.start,
            EndTime = t.end,
            SpeakerLabel = t.speaker,
        }).ToList();
        await _voiceIntervals.AddRangeAsync(intervals);

        // Метки «Спикер N» → сущности Speaker (способ определения — «голос»)
        var existing = await _speakers.GetWhereAsync(s => s.RecordingId == recordingId);
        var newSpeakers = new List<Speaker>();
        foreach (var label in dto.turns.Select(t => t.speaker).Distinct())
        {
            if (existing.Any(s => s.Label == label)) continue;
            newSpeakers.Add(new Speaker { RecordingId = recordingId, Label = label, Kind = "голос" });
        }
        if (newSpeakers.Count > 0) await _speakers.AddRangeAsync(newSpeakers);

        // Длительность записи берём из speakers.json
        recording.DurationSeconds = dto.duration_seconds;
        await _recordings.UpdateAsync(recording);

        await transaction.CommitAsync();
        await AdvanceStatusAsync(recording.MeetingId, "транскрибирована");
        _log.LogInformation(
            "Импортировано {Intervals} интервалов, {NewSpeakers} новых спикеров записи {RecordingId}",
            intervals.Count, newSpeakers.Count, recordingId);
        return (intervals.Count, newSpeakers.Count);
    }

    /// <summary>Импорт собранных реплик из transcript.md (markdown-таблица). Заменяет прежние реплики записи.</summary>
    public async Task<int?> ImportTranscriptAsync(Guid recordingId, string markdown)
    {
        var recording = await _recordings.GetByIdAsync(recordingId);
        if (recording is null) return null;

        var byLabel = await SpeakersByLabelAsync(recordingId);
        var utterances = ParseTranscript(markdown, recordingId, byLabel);
        if (utterances.Count == 0)
        {
            // Пустой разбор не затирает существующие реплики — только предупреждаем
            _log.LogWarning(
                "transcript.md не разобран: 0 реплик (запись {RecordingId}) — проверьте формат таблицы",
                recordingId);
            return 0;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await _utterances.DeleteWhereAsync(u => u.RecordingId == recordingId);
        await _utterances.AddRangeAsync(utterances);
        await transaction.CommitAsync();

        // Жизненный цикл: реплики импортированы → встреча «транскрибирована»
        await AdvanceStatusAsync(recording.MeetingId, "транскрибирована");
        _log.LogInformation("Импортировано {Count} реплик записи {RecordingId}", utterances.Count, recordingId);
        return utterances.Count;
    }

    /// <summary>Состояние импорта записи: что импортировано и есть ли transcript.md (для подсказок в UI).</summary>
    public async Task<ImportStatus?> GetImportStatusAsync(Guid recordingId)
    {
        var recording = await _recordings.GetByIdAsync(recordingId);
        if (recording is null) return null;

        var transcriptPath = FindTranscriptPath(recording.FilePath);
        var parsed = 0;
        if (transcriptPath is not null)
        {
            var byLabel = await SpeakersByLabelAsync(recordingId);
            parsed = ParseTranscript(File.ReadAllText(transcriptPath), recordingId, byLabel).Count;
        }

        return new ImportStatus(
            Words: (await _words.GetWhereAsync(w => w.RecordingId == recordingId)).Count,
            Intervals: (await _voiceIntervals.GetWhereAsync(v => v.RecordingId == recordingId)).Count,
            Utterances: await _utterances.CountByRecordingAsync(recordingId),
            TranscriptFound: transcriptPath is not null,
            TranscriptParsed: parsed);
    }

    /// <summary>
    /// Импорт папки конвейера. Null — папка не импортируется (нет слов/спикеров,
    /// уже импортирована с репликами, либо дубликат прогона конвейера).
    /// Иначе — результат: название встречи, создан ли объект и сколько реплик импортировано.
    /// </summary>
    public async Task<FolderImportResult?> ImportFolderAsync(string dir)
    {
        var wordsPath = Path.Combine(dir, "words.json");
        var speakersPath = Path.Combine(dir, "speakers.json");
        if (!File.Exists(wordsPath) || !File.Exists(speakersPath)) return null;

        var existing = await _recordings.GetAllAsync();

        // Папка уже импортирована: повторный заход только если реплик ещё нет
        // (собранные реплики могли появиться после слов и интервалов)
        var imported = existing.FirstOrDefault(r => NormalizePath(r.FilePath) == NormalizePath(dir));
        if (imported is not null)
            return await RevisitTranscriptAsync(imported, dir);

        // Дедупликация: идентичное содержимое words.json + speakers.json —
        // тот же прогон конвейера под другим именем папки, новую встречу не создаём
        var hash = ComputeContentHash(wordsPath, speakersPath);
        foreach (var other in existing.Where(r => r.Source == "бот"))
        {
            if (NormalizePath(other.FilePath) == NormalizePath(dir)) continue;
            if (!Directory.Exists(other.FilePath)) continue;
            var otherWords = Path.Combine(other.FilePath, "words.json");
            var otherSpeakers = Path.Combine(other.FilePath, "speakers.json");
            if (!File.Exists(otherWords) || !File.Exists(otherSpeakers)) continue;
            if (ComputeContentHash(otherWords, otherSpeakers) != hash) continue;

            if (WarnedFolders.TryAdd(dir, 0))
                _log.LogWarning(
                    "Папка {Dir} пропущена: содержимое words.json/speakers.json идентично записи «{Other}» — дубликат прогона конвейера",
                    dir, other.FilePath);
            return null;
        }

        var wordDtos = JsonSerializer.Deserialize<List<WordDto>>(
            await File.ReadAllTextAsync(wordsPath), WebOptions);
        var speakersDto = JsonSerializer.Deserialize<SpeakersDto>(
            await File.ReadAllTextAsync(speakersPath), WebOptions);
        if (wordDtos is null || speakersDto is null) return null;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var folderName = Path.GetFileName(NormalizePath(dir));
        // «дейли» определяется по имени папки встречи ИЛИ родительской:
        // серия дейли лежит в «Дейли/6 декабря», а лист «6 декабря» сам по себе не имя
        var parentName = Path.GetDirectoryName(NormalizePath(dir)) ?? string.Empty;
        var meeting = new Meeting
        {
            Title = folderName,
            MeetingDate = TryParseMeetingDateFromName(folderName) ?? Directory.GetLastWriteTime(dir),
            MeetingType = IsDailyName(folderName) || IsDailyName(Path.GetFileName(parentName))
                ? "дейли"
                : "встреча с заказчиком",
        };
        // Жизненный цикл: встреча создана с записью — «записана»
        meeting.AdvanceStatus("записана");
        await _meetings.AddAsync(meeting);

        var audio = Path.Combine(dir, "Аудио.wav");
        var recording = new Recording
        {
            MeetingId = meeting.Id,
            FilePath = dir,
            AudioFilePath = File.Exists(audio) ? audio : null,
            DurationSeconds = speakersDto.duration_seconds,
            Source = "бот",
        };
        await _recordings.AddAsync(recording);

        await _words.AddRangeAsync(wordDtos.Select(w => new Word
        {
            RecordingId = recording.Id,
            Text = w.text,
            StartTime = w.start,
            EndTime = w.end,
        }));

        await _voiceIntervals.AddRangeAsync(speakersDto.turns.Select(t => new VoiceInterval
        {
            RecordingId = recording.Id,
            StartTime = t.start,
            EndTime = t.end,
            SpeakerLabel = t.speaker,
        }));

        var speakerEntities = new List<Speaker>();
        foreach (var label in speakersDto.turns.Select(t => t.speaker).Distinct())
        {
            speakerEntities.Add(new Speaker
            {
                RecordingId = recording.Id,
                Label = label,
                Kind = "голос",
            });
        }
        await _speakers.AddRangeAsync(speakerEntities);

        // Реплики из собранной таблицы transcript.md, если она есть
        var utteranceCount = 0;
        var transcriptPath = FindTranscriptPath(dir);
        if (transcriptPath is not null)
        {
            var byLabel = speakerEntities.ToDictionary(s => s.Label, s => s.Id);
            var utterances = ParseTranscript(File.ReadAllText(transcriptPath), recording.Id, byLabel);
            utteranceCount = utterances.Count;
            if (utterances.Count > 0) await _utterances.AddRangeAsync(utterances);
            else if (WarnedFolders.TryAdd(dir + ":parse", 0))
                _log.LogWarning(
                    "transcript.md в {Dir} не разобран: 0 реплик — проверьте формат таблицы",
                    transcriptPath);
        }

        // Жизненный цикл: результаты транскрибации импортированы — «транскрибирована».
        // Явное сохранение: AdvanceStatus выполняется после последнего AddRangeAsync,
        // а CommitAsync сам изменения не сбрасывает
        meeting.AdvanceStatus("транскрибирована");
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        _log.LogInformation(
            "Импортирована папка {Dir}: {Words} слов, {Intervals} интервалов, {Speakers} спикеров, {Utterances} реплик",
            dir, wordDtos.Count, speakersDto.turns.Count, speakerEntities.Count, utteranceCount);
        return new FolderImportResult(meeting.Title, true, utteranceCount);
    }

    /// <summary>Повторный заход наблюдателя: долить реплики, если они ещё не импортированы.</summary>
    private async Task<FolderImportResult?> RevisitTranscriptAsync(Recording recording, string dir)
    {
        if (await _utterances.CountByRecordingAsync(recording.Id) > 0) return null;

        var transcriptPath = FindTranscriptPath(dir);
        if (transcriptPath is null) return null;

        var byLabel = await SpeakersByLabelAsync(recording.Id);
        var utterances = ParseTranscript(File.ReadAllText(transcriptPath), recording.Id, byLabel);
        if (utterances.Count == 0)
        {
            if (WarnedFolders.TryAdd(dir + ":parse", 0))
                _log.LogWarning(
                    "transcript.md в {Dir} не разобран: 0 реплик — проверьте формат таблицы",
                    transcriptPath);
            return null;
        }

        await _utterances.AddRangeAsync(utterances);
        _log.LogInformation(
            "Догружены {Count} реплик из {Path} в существующую запись",
            utterances.Count, transcriptPath);
        return new FolderImportResult(
            (await _meetings.GetByIdAsync(recording.MeetingId))?.Title ?? Path.GetFileName(dir),
            false, utterances.Count);
    }

    /// <summary>Продвинуть статус встречи по жизненному циклу (не откатывая назад).</summary>
    private async Task AdvanceStatusAsync(Guid meetingId, string status)
    {
        var meeting = await _meetings.GetByIdAsync(meetingId);
        if (meeting is null) return;
        meeting.AdvanceStatus(status);
        await _meetings.UpdateAsync(meeting);
    }

    private async Task<Dictionary<string, Guid>> SpeakersByLabelAsync(Guid recordingId) =>
        (await _speakers.GetWhereAsync(s => s.RecordingId == recordingId))
            .ToDictionary(s => s.Label, s => s.Id);

    /// <summary>Нормализация пути для сравнения: полный путь, без хвостовых разделителей, NFC.</summary>
    private static string NormalizePath(string path) =>
        Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Normalize(NormalizationForm.FormC);

    private static string? FindTranscriptPath(string dir) =>
        new[]
        {
            Path.Combine(dir, "transcript.md"),
            Path.Combine(dir, "сборка-реплик", "transcript.md"),
        }.FirstOrDefault(File.Exists);

    /// <summary>Разбор markdown-таблицы «Время встречи · Спикер · Реплика».</summary>
    private static List<Utterance> ParseTranscript(string markdown, Guid recordingId, Dictionary<string, Guid> byLabel)
    {
        var result = new List<Utterance>();
        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            if (!line.StartsWith('|')) continue;
            if (line.Contains("Время встречи")) continue;
            if (Regex.IsMatch(line, @"^\|[\s\-|]+\|$")) continue;

            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToList();
            if (cells.Count < 3) continue;

            var range = cells[0];
            var dashIndex = range.IndexOf('–');
            if (dashIndex < 0) continue;

            if (!TryParseTime(range[..dashIndex], out var start) ||
                !TryParseTime(range[(dashIndex + 1)..], out var end))
                continue;

            var utterance = new Utterance
            {
                RecordingId = recordingId,
                StartTime = start,
                EndTime = end,
                Text = cells[2],
            };
            foreach (var label in cells[1].Split('/').Select(l => l.Trim()))
            {
                if (byLabel.TryGetValue(label, out var speakerId))
                    utterance.Speakers.Add(new UtteranceSpeaker { SpeakerId = speakerId });
            }
            result.Add(utterance);
        }
        return result;
    }

    /// <summary>«00:00.242» → секунды.</summary>
    private static bool TryParseTime(string text, out double seconds)
    {
        seconds = 0;
        var parts = text.Split(':');
        if (parts.Length != 2) return false;
        if (!double.TryParse(parts[0], out var minutes)) return false;
        var secParts = parts[1].Split('.');
        if (!double.TryParse(secParts[0], out var secs)) return false;
        var millis = secParts.Length > 1 ? double.Parse(secParts[1]) / Math.Pow(10, secParts[1].Length) : 0;
        seconds = minutes * 60 + secs + millis;
        return true;
    }

    private static readonly string[] MonthNames =
    {
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря",
    };

    /// <summary>«6 декабря» → дата встречи из имени папки; год — текущий, а если месяц уже был — прошедший. Null — имя не про даты.</summary>
    public static DateTime? TryParseMeetingDateFromName(string folderName)
    {
        var match = Regex.Match(folderName, @"(\d{1,2})\s+(" + string.Join('|', MonthNames) + ")",
            RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        if (!int.TryParse(match.Groups[1].Value, out var day)) return null;
        var month = Array.FindIndex(MonthNames, m => m.Equals(match.Groups[2].Value, StringComparison.OrdinalIgnoreCase)) + 1;
        if (month == 0 || day < 1 || day > 31) return null;

        var now = DateTime.Now;
        var date = new DateTime(now.Year, month, day);
        // Будущую дату считаем прошедшим годом: папка «6 декабря» в январе — это декабрь прошлого года
        if (date > now) date = date.AddYears(-1);
        return date;
    }

    /// <summary>«Дейли»/«Деили»/«дейли» → дейли: NFC, без комбинирующих знаков, и/й как один вариант.</summary>
    public static bool IsDailyName(string folderName)
    {
        var normalized = folderName.Normalize(NormalizationForm.FormC);
        var stripped = Regex.Replace(normalized, @"\p{Mn}+", "");
        return Regex.IsMatch(stripped, @"(?i)де[ий]ли");
    }

    /// <summary>Хэш содержимого words.json + speakers.json: дедупликация одинаковых прогонов конвейера.</summary>
    private static string ComputeContentHash(string wordsPath, string speakersPath)
    {
        using var sha = SHA256.Create();
        using var stream = new MemoryStream();
        foreach (var path in new[] { wordsPath, speakersPath })
            stream.Write(SHA256.HashData(File.ReadAllBytes(path)));
        return Convert.ToHexString(sha.ComputeHash(stream.ToArray()));
    }

    private static readonly JsonSerializerOptions WebOptions =
        new(JsonSerializerDefaults.Web);

    public record WordDto(string text, double start, double end);

    public record SpeakersDto(string recording, double duration_seconds, List<SpeakerTurnDto> turns);

    public record SpeakerTurnDto(double start, double end, string speaker);

    /// <summary>Состояние импорта записи для UI.</summary>
    public record ImportStatus(int Words, int Intervals, int Utterances, bool TranscriptFound, int TranscriptParsed);

    /// <summary>Результат импорта папки: название встречи, создан ли объект и сколько реплик импортировано.</summary>
    public sealed record FolderImportResult(string Title, bool Created, int Utterances);
}