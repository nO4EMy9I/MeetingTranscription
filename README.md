# MeetingTranscription

Приложение для хранения встреч, записей, участников и расшифровок.

## Структура

- `MeetingTranscription.API` — ASP.NET Core API и SQLite-хранилище.
- `MeetingTranscription.Front` — веб-интерфейс на Blazor.
- `MeetingTranscription.Domain` — доменные модели.
- `MeetingTranscription.Infrastructure` — доступ к данным.

## Запуск

Требуется .NET SDK, указанный в файлах проектов.

В первом терминале запустите API:

```bash
dotnet run --project MeetingTranscription.API --launch-profile http
```

Во втором терминале запустите фронтенд:

```bash
dotnet run --project MeetingTranscription.Front --launch-profile http
```

После запуска интерфейс доступен по адресу `http://localhost:5087`, API — по адресу `http://localhost:5204`.

Локальная база SQLite создаётся в каталоге API и исключена из Git.
