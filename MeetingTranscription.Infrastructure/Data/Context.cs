using MeetingTranscription.Domain.Model;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.Infrastructure.Data;

/// <summary>Контекст базы данных EF Core. Провайдер SQLite задаётся строкой подключения.</summary>
public class MeetingTranscriptionContext : DbContext
{
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<Recording> Recordings => Set<Recording>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<Speaker> Speakers => Set<Speaker>();
    public DbSet<Word> Words => Set<Word>();
    public DbSet<VoiceInterval> VoiceIntervals => Set<VoiceInterval>();
    public DbSet<Utterance> Utterances => Set<Utterance>();

    public MeetingTranscriptionContext(DbContextOptions<MeetingTranscriptionContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Каскадное удаление: встреча → записи/участники, запись → слова/интервалы/реплики/спикеры
        modelBuilder.Entity<Recording>()
            .HasOne(r => r.Meeting)
            .WithMany(m => m.Recordings)
            .HasForeignKey(r => r.MeetingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Participant>()
            .HasOne(p => p.Meeting)
            .WithMany(m => m.Participants)
            .HasForeignKey(p => p.MeetingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Word>()
            .HasOne(w => w.Recording)
            .WithMany(r => r.Words)
            .HasForeignKey(w => w.RecordingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VoiceInterval>()
            .HasOne(v => v.Recording)
            .WithMany(r => r.VoiceIntervals)
            .HasForeignKey(v => v.RecordingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Utterance>()
            .HasOne(u => u.Recording)
            .WithMany(r => r.Utterances)
            .HasForeignKey(u => u.RecordingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Speaker>()
            .HasOne(s => s.Recording)
            .WithMany(r => r.Speakers)
            .HasForeignKey(s => s.RecordingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Speaker>()
            .HasOne(s => s.Participant)
            .WithMany(p => p.SpeakerLinks)
            .HasForeignKey(s => s.ParticipantId)
            .OnDelete(DeleteBehavior.SetNull);

        // Связь «реплика — говорящий» многие-ко-многим через составной ключ
        modelBuilder.Entity<UtteranceSpeaker>()
            .HasKey(us => new { us.UtteranceId, us.SpeakerId });

        modelBuilder.Entity<UtteranceSpeaker>()
            .HasOne(us => us.Utterance)
            .WithMany(u => u.Speakers)
            .HasForeignKey(us => us.UtteranceId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UtteranceSpeaker>()
            .HasOne(us => us.Speaker)
            .WithMany(s => s.UtteranceLinks)
            .HasForeignKey(us => us.SpeakerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}