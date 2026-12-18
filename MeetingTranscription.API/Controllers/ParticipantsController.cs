using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>Участники встреч.</summary>
[ApiController]
[Route("api/[controller]")]
public class ParticipantsController : ControllerBase
{
    private readonly IRepository<Participant> _participants;
    private readonly IMeetingRepository _meetings;

    public ParticipantsController(IRepository<Participant> participants, IMeetingRepository meetings)
    {
        _participants = participants;
        _meetings = meetings;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Participant>>> Get() =>
        Ok(await _participants.GetAllAsync());

    /// <summary>Участники конкретной встречи.</summary>
    [HttpGet("meeting/{meetingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Participant>>> GetByMeeting(Guid meetingId) =>
        Ok(await _participants.GetWhereAsync(p => p.MeetingId == meetingId));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Participant>> GetById(Guid id)
    {
        var participant = await _participants.GetByIdAsync(id);
        return participant is null ? NotFound() : Ok(participant);
    }

    [HttpPost]
    public async Task<ActionResult<Participant>> Create(Participant participant)
    {
        if (string.IsNullOrWhiteSpace(participant.DisplayName))
            return BadRequest("Укажите имя участника.");
        var meeting = await _meetings.GetByIdAsync(participant.MeetingId);
        if (meeting is null) return BadRequest("Встреча не найдена.");

        participant.Id = Guid.NewGuid();
        await _participants.AddAsync(participant);
        return CreatedAtAction(nameof(GetById), new { id = participant.Id }, participant);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Participant participant)
    {
        if (id != participant.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(participant.DisplayName))
            return BadRequest("Укажите имя участника.");
        var existing = await _participants.GetByIdAsync(id);
        if (existing is null) return NotFound("Участник не найден.");
        var meeting = await _meetings.GetByIdAsync(participant.MeetingId);
        if (meeting is null) return BadRequest("Встреча не найдена.");
        await _participants.UpdateAsync(participant);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var existing = await _participants.GetByIdAsync(id);
        if (existing is null) return NotFound("Участник не найден.");
        await _participants.DeleteAsync(id);
        return NoContent();
    }
}