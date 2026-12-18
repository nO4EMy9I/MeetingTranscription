using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Реализация репозитория реплик через EF Core (Include говорящих).</summary>
public class UtteranceRepository : Repository<Utterance>, IUtteranceRepository
{
    public UtteranceRepository(MeetingTranscriptionContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Utterance>> GetByRecordingAsync(Guid recordingId) =>
        await Set
            .Include(u => u.Speakers)
            .ThenInclude(us => us.Speaker)
            .Where(u => u.RecordingId == recordingId)
            .OrderBy(u => u.StartTime)
            .AsNoTracking()
            .ToListAsync();

    public async Task<int> CountByRecordingAsync(Guid recordingId) =>
        await Set.CountAsync(u => u.RecordingId == recordingId);

    public async Task SetSpeakersAsync(Guid utteranceId, IReadOnlyList<Guid> speakerIds)
    {
        var utterance = await Set
            .Include(u => u.Speakers)
            .FirstOrDefaultAsync(u => u.Id == utteranceId);
        if (utterance is null) return;

        var target = speakerIds.ToHashSet();
        foreach (var link in utterance.Speakers.Where(l => !target.Contains(l.SpeakerId)).ToList())
            utterance.Speakers.Remove(link);
        foreach (var speakerId in target.Except(utterance.Speakers.Select(l => l.SpeakerId)))
            utterance.Speakers.Add(new UtteranceSpeaker { SpeakerId = speakerId });

        await Context.SaveChangesAsync();
    }
}