using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Реализация репозитория говорящих через EF Core (Include участника).</summary>
public class SpeakerRepository : Repository<Speaker>, ISpeakerRepository
{
    public SpeakerRepository(MeetingTranscriptionContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Speaker>> GetByRecordingAsync(Guid recordingId) =>
        await Set
            .Include(s => s.Participant)
            .Where(s => s.RecordingId == recordingId)
            .OrderBy(s => s.Label)
            .AsNoTracking()
            .ToListAsync();
}