using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Осмысленная реплика: склейка слов по смене говорящего и паузам.</summary>
public class Utterance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordingId { get; set; }
    public double StartTime { get; set; }
    public double EndTime { get; set; }
    public string Text { get; set; } = string.Empty;
    /// <summary>Реплика проверена проверяющим.</summary>
    public bool Verified { get; set; }

    [JsonIgnore]
    public Recording? Recording { get; set; }
    /// <summary>Говорящие реплики; при перекрытии речи — несколько.</summary>
    public ICollection<UtteranceSpeaker> Speakers { get; set; } = new List<UtteranceSpeaker>();
}