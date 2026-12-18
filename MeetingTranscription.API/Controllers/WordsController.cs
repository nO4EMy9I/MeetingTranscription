using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>
/// Распознанные слова записи: просмотр в web-интерфейсе.
/// Слова не редактируются вручную — они импортируются из words.json (api/import).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class WordsController : ControllerBase
{
    private readonly IRepository<Word> _words;

    public WordsController(IRepository<Word> words) => _words = words;

    /// <summary>Слова записи по порядку.</summary>
    [HttpGet("recording/{recordingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Word>>> GetByRecording(Guid recordingId)
    {
        var words = await _words.GetWhereAsync(w => w.RecordingId == recordingId);
        return Ok(words.OrderBy(w => w.StartTime).ToList());
    }
}