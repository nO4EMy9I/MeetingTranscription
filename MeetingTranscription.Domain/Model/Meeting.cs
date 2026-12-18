using System.ComponentModel.DataAnnotations;

namespace MeetingTranscription.Domain.Model;

/// <summary>Рабочая встреча (дейли, встреча с заказчиком).</summary>
public class Meeting
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Укажите название встречи")]
    public string Title { get; set; } = string.Empty;

    public DateTime MeetingDate { get; set; }
    /// <summary>Вид встречи: «дейли», «встреча с заказчиком».</summary>
    public string MeetingType { get; set; } = string.Empty;
    /// <summary>Ссылка на встречу в Телемосте.</summary>
    public string? SourceLink { get; set; }
    /// <summary>Состояние: запланирована, записана, транскрибирована, проверена.</summary>
    public string Status { get; set; } = "запланирована";

    public ICollection<Recording> Recordings { get; set; } = new List<Recording>();
    public ICollection<Participant> Participants { get; set; } = new List<Participant>();

    /// <summary>Порядок состояний жизненного цикла встречи.</summary>
    private static readonly string[] StatusOrder =
        { "запланирована", "записана", "транскрибирована", "проверена" };

    /// <summary>
    /// Продвинуть статус встречи по жизненному циклу
    /// «запланирована → записана → транскрибирована → проверена».
    /// Статус не откатывается назад.
    /// </summary>
    public void AdvanceStatus(string status)
    {
        var current = Array.IndexOf(StatusOrder, Status);
        var next = Array.IndexOf(StatusOrder, status);
        if (next > current) Status = status;
    }
}