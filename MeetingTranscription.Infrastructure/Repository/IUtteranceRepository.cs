using MeetingTranscription.Domain.Model;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Специализированный репозиторий реплик: выборка с говорящими.</summary>
public interface IUtteranceRepository : IRepository<Utterance>
{
    /// <summary>Все реплики записи с привязанными говорящими, по времени.</summary>
    Task<IReadOnlyList<Utterance>> GetByRecordingAsync(Guid recordingId);

    /// <summary>Число реплик записи.</summary>
    Task<int> CountByRecordingAsync(Guid recordingId);

    /// <summary>
    /// Привести состав говорящих реплики к указанному: лишние связи удалить,
    /// недостающие добавить. Пустой список очищает всех говорящих
    /// (в отличие от слияния в generic UpdateAsync, где пустой список — «не трогать»).
    /// </summary>
    Task SetSpeakersAsync(Guid utteranceId, IReadOnlyList<Guid> speakerIds);
}