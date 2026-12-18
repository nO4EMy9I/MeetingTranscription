using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Связь «реплика — говорящий» (many-to-many).</summary>
public class UtteranceSpeaker
{
    public Guid UtteranceId { get; set; }
    public Guid SpeakerId { get; set; }

    [JsonIgnore]
    public Utterance? Utterance { get; set; }
    public Speaker? Speaker { get; set; }
}