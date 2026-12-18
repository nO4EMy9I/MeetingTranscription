using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Запись встречи: исходный файл и нормализованное аудио.</summary>
public class Recording
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MeetingId { get; set; }
    /// <summary>Путь к исходной записи (.webm или папка прогона бота).</summary>
    public string FilePath { get; set; } = string.Empty;
    /// <summary>Нормализованное аудио WAV 16 кГц моно (ffmpeg).</summary>
    public string? AudioFilePath { get; set; }
    public double DurationSeconds { get; set; }
    /// <summary>Источник: «бот» или «ручная загрузка».</summary>
    public string Source { get; set; } = "ручная загрузка";

    /// <summary>Число реплик записи (вычисляемое, в БД не хранится).</summary>
    [NotMapped]
    public int UtteranceCount { get; set; }
    /// <summary>Название встречи записи (вычисляемое, в БД не хранится).</summary>
    [NotMapped]
    public string? MeetingTitle { get; set; }

    [JsonIgnore]
    public Meeting? Meeting { get; set; }
    [JsonIgnore]
    public ICollection<Word> Words { get; set; } = new List<Word>();
    [JsonIgnore]
    public ICollection<VoiceInterval> VoiceIntervals { get; set; } = new List<VoiceInterval>();
    // Реплики и говорящие не сериализуются в состав записи:
    // запрашиваются отдельными эндпоинтами api/utterances, api/speakers
    [JsonIgnore]
    public ICollection<Utterance> Utterances { get; set; } = new List<Utterance>();
    [JsonIgnore]
    public ICollection<Speaker> Speakers { get; set; } = new List<Speaker>();
}