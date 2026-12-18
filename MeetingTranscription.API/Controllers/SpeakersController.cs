using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>Говорящие записей: метки голоса, сопоставленные с участниками.</summary>
[ApiController]
[Route("api/[controller]")]
public class SpeakersController : ControllerBase
{
    private readonly ISpeakerRepository _speakers;
    private readonly IRepository<Recording> _recordings;
    private readonly IRepository<Participant> _participants;

    public SpeakersController(
        ISpeakerRepository speakers,
        IRepository<Recording> recordings,
        IRepository<Participant> participants)
    {
        _speakers = speakers;
        _recordings = recordings;
        _participants = participants;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Speaker>>> Get() =>
        Ok(await _speakers.GetAllAsync());

    /// <summary>Говорящие конкретной записи (с сопоставленными участниками).</summary>
    [HttpGet("recording/{recordingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Speaker>>> GetByRecording(Guid recordingId) =>
        Ok(await _speakers.GetByRecordingAsync(recordingId));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Speaker>> GetById(Guid id)
    {
        var speaker = await _speakers.GetByIdAsync(id);
        return speaker is null ? NotFound() : Ok(speaker);
    }

    [HttpPost]
    public async Task<ActionResult<Speaker>> Create(Speaker speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker.Label))
            return BadRequest("Укажите метку говорящего.");
        var recording = await _recordings.GetByIdAsync(speaker.RecordingId);
        if (recording is null) return BadRequest("Запись не найдена.");
        if (speaker.ParticipantId is not null)
        {
            var participant = await _participants.GetByIdAsync(speaker.ParticipantId.Value);
            if (participant is null) return BadRequest("Участник не найден.");
        }

        speaker.Id = Guid.NewGuid();
        await _speakers.AddAsync(speaker);
        return CreatedAtAction(nameof(GetById), new { id = speaker.Id }, speaker);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Speaker speaker)
    {
        if (id != speaker.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(speaker.Label))
            return BadRequest("Укажите метку говорящего.");
        var existing = await _speakers.GetByIdAsync(id);
        if (existing is null) return NotFound("Говорящий не найден.");
        var recording = await _recordings.GetByIdAsync(speaker.RecordingId);
        if (recording is null) return BadRequest("Запись не найдена.");
        if (speaker.ParticipantId is not null)
        {
            var participant = await _participants.GetByIdAsync(speaker.ParticipantId.Value);
            if (participant is null) return BadRequest("Участник не найден.");
        }
        await _speakers.UpdateAsync(speaker);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var existing = await _speakers.GetByIdAsync(id);
        if (existing is null) return NotFound("Говорящий не найден.");
        await _speakers.DeleteAsync(id);
        return NoContent();
    }
}