using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Интервал голоса из диаризации (формат speakers.json).</summary>
public class VoiceInterval
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordingId { get; set; }
    public double StartTime { get; set; }
    public double EndTime { get; set; }
    /// <summary>Метка голоса: «Спикер 1», «Спикер 2», …</summary>
    public string SpeakerLabel { get; set; } = string.Empty;

    [JsonIgnore]
    public Recording? Recording { get; set; }
}