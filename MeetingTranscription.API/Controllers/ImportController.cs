using MeetingTranscription.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace MeetingTranscription.API.Controllers;

/// <summary>
/// Импорт результатов транскрибации из файлов конвейера (words.json, speakers.json).
/// Логика импорта — в TranscriptionImportService (транзакции, продвижение статуса встречи).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ImportController : ControllerBase
{
    private readonly TranscriptionImportService _import;

    public ImportController(TranscriptionImportService import) => _import = import;

    /// <summary>Импорт слов: массив {text, start, end} (формат words.json). Повторный импорт заменяет прежние слова.</summary>
    [HttpPost("words/{recordingId:guid}")]
    public async Task<ActionResult<int>> ImportWords(Guid recordingId, [FromBody] List<TranscriptionImportService.WordDto> dtos)
    {
        var count = await _import.ImportWordsAsync(recordingId, dtos);
        return count is null ? NotFound("Запись не найдена.") : Ok(count);
    }

    /// <summary>Импорт интервалов голосов: {recording, duration_seconds, turns:[{start, end, speaker}]}.</summary>
    [HttpPost("speakers/{recordingId:guid}")]
    public async Task<ActionResult<object>> ImportSpeakers(Guid recordingId, [FromBody] TranscriptionImportService.SpeakersDto dto)
    {
        var result = await _import.ImportSpeakersAsync(recordingId, dto);
        return result is null
            ? NotFound("Запись не найдена.")
            : Ok(new { intervals = result.Value.Intervals, newSpeakers = result.Value.NewSpeakers });
    }

    /// <summary>Импорт собранных реплик из transcript.md (текст markdown-таблицы). Повторный импорт заменяет прежние реплики.</summary>
    [HttpPost("transcript/{recordingId:guid}")]
    public async Task<ActionResult<int>> ImportTranscript(Guid recordingId, [FromBody] string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return BadRequest("Пустой transcript.md.");
        var count = await _import.ImportTranscriptAsync(recordingId, markdown);
        return count is null ? NotFound("Запись не найдена.") : Ok(count);
    }

    /// <summary>Состояние импорта записи: что импортировано и есть ли transcript.md (для подсказок в UI).</summary>
    [HttpGet("status/{recordingId:guid}")]
    public async Task<ActionResult<TranscriptionImportService.ImportStatus>> ImportStatus(Guid recordingId)
    {
        var status = await _import.GetImportStatusAsync(recordingId);
        return status is null ? NotFound("Запись не найдена.") : Ok(status);
    }
}