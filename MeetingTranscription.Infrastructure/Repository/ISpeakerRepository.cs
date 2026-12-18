using MeetingTranscription.Domain.Model;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Специализированный репозиторий говорящих: выборка записи с участником.</summary>
public interface ISpeakerRepository : IRepository<Speaker>
{
    /// <summary>Говорящие записи вместе с сопоставленными участниками.</summary>
    Task<IReadOnlyList<Speaker>> GetByRecordingAsync(Guid recordingId);
}