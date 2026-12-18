using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Распознанное слово с таймкодами (формат words.json).</summary>
public class Word
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordingId { get; set; }
    public string Text { get; set; } = string.Empty;
    /// <summary>Начало слова, секунды от начала записи.</summary>
    public double StartTime { get; set; }
    /// <summary>Конец слова, секунды.</summary>
    public double EndTime { get; set; }

    [JsonIgnore]
    public Recording? Recording { get; set; }
}