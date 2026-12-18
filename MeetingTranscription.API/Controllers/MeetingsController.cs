using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MeetingsController : ControllerBase
{
    private readonly IMeetingRepository _meetings;
    private readonly IUtteranceRepository _utterances;

    public MeetingsController(IMeetingRepository meetings, IUtteranceRepository utterances)
    {
        _meetings = meetings;
        _utterances = utterances;
    }

    /// <summary>Список встреч с записями и участниками; в записях — число реплик.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Meeting>>> Get()
    {
        var meetings = await _meetings.GetAllWithDetailsAsync();
        foreach (var meeting in meetings)
        {
            if (meeting.Recordings is null) continue;
            foreach (var recording in meeting.Recordings)
                recording.UtteranceCount = await _utterances.CountByRecordingAsync(recording.Id);
        }
        return Ok(meetings);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Meeting>> GetById(Guid id)
    {
        var meeting = await _meetings.GetByIdAsync(id);
        return meeting is null ? NotFound() : Ok(meeting);
    }

    [HttpPost]
    public async Task<ActionResult<Meeting>> Create(Meeting meeting)
    {
        // Обязательно только название; ссылка на встречу — по желанию
        if (string.IsNullOrWhiteSpace(meeting.Title))
            return BadRequest("Укажите название встречи.");
        meeting.Id = Guid.NewGuid();
        await _meetings.AddAsync(meeting);
        return CreatedAtAction(nameof(GetById), new { id = meeting.Id }, meeting);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Meeting meeting)
    {
        if (id != meeting.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(meeting.Title))
            return BadRequest("Укажите название встречи.");
        // 404, если встреча не найдена, — UpdateAsync иначе вернул бы NoContent впустую
        var existing = await _meetings.GetByIdAsync(id);
        if (existing is null) return NotFound("Встреча не найдена.");
        await _meetings.UpdateAsync(meeting);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var existing = await _meetings.GetByIdAsync(id);
        if (existing is null) return NotFound("Встреча не найдена.");
        await _meetings.DeleteAsync(id);
        return NoContent();
    }
}