using System.Text.Json.Serialization;

namespace MeetingTranscription.Domain.Model;

/// <summary>Участник встречи.</summary>
public class Participant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MeetingId { get; set; }
    /// <summary>Имя, как участник представился на встрече.</summary>
    public string DisplayName { get; set; } = string.Empty;
    /// <summary>Источник имени: «платформа» или «вручную».</summary>
    public string NameSource { get; set; } = "платформа";

    [JsonIgnore]
    public Meeting? Meeting { get; set; }
    [JsonIgnore]
    public ICollection<Speaker> SpeakerLinks { get; set; } = new List<Speaker>();
}