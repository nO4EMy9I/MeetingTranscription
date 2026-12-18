using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RecordingsController : ControllerBase
{
    private readonly IRepository<Recording> _recordings;
    private readonly IMeetingRepository _meetings;
    private readonly IUtteranceRepository _utterances;

    public RecordingsController(
        IRepository<Recording> recordings,
        IMeetingRepository meetings,
        IUtteranceRepository utterances)
    {
        _recordings = recordings;
        _meetings = meetings;
        _utterances = utterances;
    }

    /// <summary>Все записи с числом реплик и названием встречи.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Recording>>> Get() =>
        Ok(await WithComputedDetailsAsync(await _recordings.GetAllAsync()));

    /// <summary>Записи конкретной встречи.</summary>
    [HttpGet("meeting/{meetingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Recording>>> GetByMeeting(Guid meetingId) =>
        Ok(await WithComputedDetailsAsync(await _recordings.GetWhereAsync(r => r.MeetingId == meetingId)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Recording>> GetById(Guid id)
    {
        var recording = await _recordings.GetByIdAsync(id);
        if (recording is null) return NotFound();
        await FillComputedDetailsAsync(recording);
        return Ok(recording);
    }

    [HttpPost]
    public async Task<ActionResult<Recording>> Create(Recording recording)
    {
        if (string.IsNullOrWhiteSpace(recording.FilePath))
            return BadRequest("Укажите путь к файлу записи.");
        var meeting = await _meetings.GetByIdAsync(recording.MeetingId);
        if (meeting is null) return BadRequest("Встреча не найдена.");

        recording.Id = Guid.NewGuid();
        await _recordings.AddAsync(recording);

        // Жизненный цикл встречи: появилась запись — статус «записана»
        meeting.AdvanceStatus("записана");
        await _meetings.UpdateAsync(meeting);

        await FillComputedDetailsAsync(recording);
        return CreatedAtAction(nameof(GetById), new { id = recording.Id }, recording);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Recording recording)
    {
        if (id != recording.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(recording.FilePath))
            return BadRequest("Укажите путь к файлу записи.");
        var existing = await _recordings.GetByIdAsync(id);
        if (existing is null) return NotFound("Запись не найдена.");
        var meeting = await _meetings.GetByIdAsync(recording.MeetingId);
        if (meeting is null) return BadRequest("Встреча не найдена.");
        await _recordings.UpdateAsync(recording);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var existing = await _recordings.GetByIdAsync(id);
        if (existing is null) return NotFound("Запись не найдена.");
        await _recordings.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>Вычисляемые поля: число реплик записи и название встречи (в БД не хранятся).</summary>
    private async Task FillComputedDetailsAsync(Recording recording)
    {
        recording.UtteranceCount = await _utterances.CountByRecordingAsync(recording.Id);
        recording.MeetingTitle = (await _meetings.GetByIdAsync(recording.MeetingId))?.Title;
    }

    private async Task<List<Recording>> WithComputedDetailsAsync(IReadOnlyList<Recording> recordings)
    {
        var result = new List<Recording>(recordings.Count);
        foreach (var recording in recordings)
        {
            await FillComputedDetailsAsync(recording);
            result.Add(recording);
        }
        return result;
    }
}