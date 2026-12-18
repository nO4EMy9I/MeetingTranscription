using MeetingTranscription.Domain.Model;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Специализированный репозиторий встреч: список с записями.</summary>
public interface IMeetingRepository : IRepository<Meeting>
{
    /// <summary>Встречи вместе с записями и участниками.</summary>
    Task<IReadOnlyList<Meeting>> GetAllWithDetailsAsync();
}