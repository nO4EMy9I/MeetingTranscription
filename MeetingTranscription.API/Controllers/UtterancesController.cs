using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>
/// Реплики: просмотр, правка проверяющим, удаление.
/// Реплики не создаются вручную — они появляются при импорте транскрибации
/// (api/import) или при автоимпорте из папки конвейера.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class UtterancesController : ControllerBase
{
    private readonly IUtteranceRepository _utterances;
    private readonly IRepository<Recording> _recordings;
    private readonly IMeetingRepository _meetings;

    public UtterancesController(
        IUtteranceRepository utterances,
        IRepository<Recording> recordings,
        IMeetingRepository meetings)
    {
        _utterances = utterances;
        _recordings = recordings;
        _meetings = meetings;
    }

    /// <summary>Все реплики.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Utterance>>> Get() =>
        Ok(await _utterances.GetAllAsync());

    /// <summary>Реплики записи с говорящими, по времени.</summary>
    [HttpGet("recording/{recordingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Utterance>>> GetByRecording(Guid recordingId) =>
        Ok(await _utterances.GetByRecordingAsync(recordingId));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Utterance>> GetById(Guid id)
    {
        var utterance = await _utterances.GetByIdAsync(id);
        return utterance is null ? NotFound() : Ok(utterance);
    }

    /// <summary>Правка проверяющим: текст, говорящие, признак «проверено».</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Utterance utterance)
    {
        if (id != utterance.Id) return BadRequest();
        var existing = await _utterances.GetByIdAsync(id);
        if (existing is null) return NotFound("Реплика не найдена.");
        await _utterances.UpdateAsync(utterance);

        // Точная реконсиляция говорящих: пустой список = «очистить всех».
        // Generic UpdateAsync пустой список воспринимает как «дети не тронуты»,
        // поэтому здесь явная замена состава.
        await _utterances.SetSpeakersAsync(
            utterance.Id,
            utterance.Speakers?.Select(s => s.SpeakerId).ToList() ?? new List<Guid>());

        // Жизненный цикл: все реплики записи проверены → встреча «проверена»
        if (utterance.Verified)
            await TryMarkMeetingVerified(utterance.RecordingId);

        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var existing = await _utterances.GetByIdAsync(id);
        if (existing is null) return NotFound("Реплика не найдена.");
        await _utterances.DeleteAsync(id);
        return NoContent();
    }

    private async Task TryMarkMeetingVerified(Guid recordingId)
    {
        var siblings = await _utterances.GetByRecordingAsync(recordingId);
        if (siblings.Count == 0 || siblings.Any(u => !u.Verified)) return;

        var recording = await _recordings.GetByIdAsync(recordingId);
        if (recording is null) return;
        var meeting = await _meetings.GetByIdAsync(recording.MeetingId);
        if (meeting is null) return;

        meeting.AdvanceStatus("проверена");
        await _meetings.UpdateAsync(meeting);
    }
}