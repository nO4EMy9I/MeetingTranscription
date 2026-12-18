using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Говорящий: метка голоса или сопоставленный участник.</summary>
public class Speaker
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordingId { get; set; }
    /// <summary>Метка: «Спикер 1» или имя участника.</summary>
    public string Label { get; set; } = string.Empty;
    /// <summary>Способ определения: «платформа» (флаги), «голос» (диаризация), «вручную».</summary>
    public string Kind { get; set; } = "голос";
    /// <summary>Связь с участником, если метка сопоставлена с человеком.</summary>
    public Guid? ParticipantId { get; set; }

    [JsonIgnore]
    public Recording? Recording { get; set; }
    public Participant? Participant { get; set; }
    [JsonIgnore]
    public ICollection<UtteranceSpeaker> UtteranceLinks { get; set; } = new List<UtteranceSpeaker>();
}