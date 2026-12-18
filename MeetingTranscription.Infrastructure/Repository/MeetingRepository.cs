using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Реализация репозитория встреч через EF Core.</summary>
public class MeetingRepository : Repository<Meeting>, IMeetingRepository
{
    public MeetingRepository(MeetingTranscriptionContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Meeting>> GetAllWithDetailsAsync() =>
        await Set
            .Include(m => m.Recordings)
            .Include(m => m.Participants)
            .OrderByDescending(m => m.MeetingDate)
            .AsSplitQuery() // два коллекционных Include — иначе декартово произведение строк
            .AsNoTracking()
            .ToListAsync();
}