using MeetingTranscription.Domain.Model;
using MeetingTranscription.Infrastructure.Data;
using MeetingTranscription.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// База данных: SQLite, файл рядом с каталогом запуска.
// Смена провайдера (например, на PostgreSQL для серверного контура) —
// только строка подключения и пакет EF Core.
var dbPath = Path.Combine(AppContext.BaseDirectory, "meetingtranscription.db");
builder.Services.AddDbContext<MeetingTranscriptionContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

// Паттерн «Репозиторий»: обобщённый и специализированные репозитории.
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IMeetingRepository, MeetingRepository>();
builder.Services.AddScoped<IUtteranceRepository, UtteranceRepository>();
builder.Services.AddScoped<ISpeakerRepository, SpeakerRepository>();

// Автоимпорт результатов транскрибации из папки конвейера.
builder.Services.AddScoped<MeetingTranscription.API.Services.TranscriptionImportService>();
builder.Services.AddHostedService<MeetingTranscription.API.Services.TranscriptionWatcher>();

var app = builder.Build();

// Создание базы данных, если её ещё нет.
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<MeetingTranscriptionContext>();
    context.Database.EnsureCreated();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    // OpenAPI-документ и Swagger UI (Scalar): /openapi/v1.json и /scalar/v1
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
