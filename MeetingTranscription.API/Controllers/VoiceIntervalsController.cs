using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>
/// Интервалы голосов записи (диаризация): просмотр в web-интерфейсе.
/// Интервалы не редактируются вручную — они импортируются из speakers.json (api/import).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class VoiceIntervalsController : ControllerBase
{
    private readonly IRepository<VoiceInterval> _voiceIntervals;

    public VoiceIntervalsController(IRepository<VoiceInterval> voiceIntervals) =>
        _voiceIntervals = voiceIntervals;

    /// <summary>Интервалы голосов записи по порядку.</summary>
    [HttpGet("recording/{recordingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<VoiceInterval>>> GetByRecording(Guid recordingId)
    {
        var intervals = await _voiceIntervals.GetWhereAsync(v => v.RecordingId == recordingId);
        return Ok(intervals.OrderBy(v => v.StartTime).ToList());
    }
}