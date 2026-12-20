# Object Storage API

Учебное объектное хранилище на ASP.NET Core (.NET 10): бакеты и объекты в них. Метаданные
хранятся в PostgreSQL, содержимое файлов — на диске.

## Требования

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker](https://www.docker.com/) с Docker Compose (для PostgreSQL)

## Структура

```
src/ObjectStorage.Api            HTTP: контроллеры, обработка ошибок (ProblemDetails), Swagger
src/ObjectStorage.Services       бизнес-логика, DTO запросов и ответов
src/ObjectStorage.Repositories   EF Core: сущности, DbContext, репозитории, миграции
tests/ObjectStorage.Tests        модульные тесты сервисов (без базы)
```

Запрос идёт `Api → Services → Repositories → PostgreSQL`. Сервисы и репозитории закрыты
интерфейсами и подключаются через DI. Наружу отдаются только DTO, не сущности EF Core.

## Запуск

### 1. База данных

```bash
docker compose up -d
```

Поднимается PostgreSQL 17 на `localhost:5432`: база, пользователь и пароль — `objectstorage`.
Это пароль только для локальной разработки. Порт и пароль меняются переменными
`POSTGRES_PORT` и `POSTGRES_PASSWORD`.

### 2. Строка подключения

Приложение берёт её из `ConnectionStrings:Default`. Для окружения Development она лежит в
`src/ObjectStorage.Api/appsettings.Development.json` и смотрит на базу из docker-compose. В
`appsettings.json` она пустая: в другом окружении её задают переменной окружения

```bash
export ConnectionStrings__Default="Host=...;Port=5432;Database=...;Username=...;Password=..."
```

Без строки подключения приложение не стартует и пишет, чего не хватает.

Содержимое объектов пишется в папку `Storage:RootPath` (по умолчанию `data`, относительно
папки проекта API; в git она не попадает). Переменная окружения — `Storage__RootPath`.

### 3. Миграции

В Development миграции применяются автоматически при старте (`Database:MigrateOnStartup`).
Вручную:

```bash
dotnet tool restore
dotnet ef database update --project src/ObjectStorage.Repositories --startup-project src/ObjectStorage.Api
```

### 4. API и Swagger

```bash
dotnet run --project src/ObjectStorage.Api
```

API слушает `http://localhost:5080`, Swagger UI открывается на
<http://localhost:5080/swagger>.

### Тесты

```bash
dotnet test
```

Модульные тесты не требуют ни базы, ни диска. Тот же `build` и `test` гоняет CI
(`.github/workflows/ci.yml`) на каждый push и pull request.

## Ошибки

Любая ошибка возвращается в формате [ProblemDetails (RFC 7807)](https://www.rfc-editor.org/rfc/rfc7807)
с `Content-Type: application/problem+json`. Ошибки валидации перечисляют поля в `errors`.
Внутренние ошибки (500) отвечают общим текстом, без стектрейса и типа исключения.

| Код | Когда |
|-----|-------|
| 400 | невалидный ввод: занятое имя бакета, плохой ключ объекта, пустой файл |
| 404 | бакет или объект не найден |
| 409 | удаление непустого бакета без `?force=true`; одновременная загрузка одного ключа |
| 500 | непредвиденная ошибка |

## Бакеты

Имя бакета: от 3 до 63 символов, строчные латинские буквы, цифры и дефис, начинается и
заканчивается буквой или цифрой. Имя уникально.

| Метод | Путь | Ответ |
|-------|------|-------|
| `POST` | `/api/buckets` | `201` + `Location`, `400` |
| `GET` | `/api/buckets` | `200` |
| `GET` | `/api/buckets/{id}` | `200`, `404` |
| `PUT` | `/api/buckets/{id}` | `200`, `400`, `404` |
| `DELETE` | `/api/buckets/{id}[?force=true]` | `204`, `404`, `409` |

Непустой бакет удаляется только с `?force=true`: вместе с ним удаляются все его объекты и их
файлы на диске. Без флага ответ — `409`, бакет не трогается.

Примеры для bash (в PowerShell вызывайте `curl.exe`):

```bash
# создать
curl -i -X POST http://localhost:5080/api/buckets \
  -H "Content-Type: application/json" -d '{"name":"photos"}'
# HTTP/1.1 201 Created
# Location: http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f
# {"id":"8f9ef581-...","name":"photos","createdAt":"...","updatedAt":"..."}

# список и один бакет
curl http://localhost:5080/api/buckets
curl http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f

# переименовать
curl -X PUT http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f \
  -H "Content-Type: application/json" -d '{"name":"photos-2025"}'

# удалить
curl -i -X DELETE http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f
# HTTP/1.1 204 No Content
```

Невалидное имя:

```bash
curl -X POST http://localhost:5080/api/buckets \
  -H "Content-Type: application/json" -d '{"name":"Bad_Name"}'
```

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Validation failed",
  "status": 400,
  "detail": "One or more fields are invalid.",
  "errors": {
    "name": ["Bucket name may contain only lowercase Latin letters, digits and hyphens, and must start and end with a letter or digit."]
  },
  "traceId": "0HNQUMC7L4CSB:00000001"
}
```

Удаление непустого бакета без `force`:

```bash
curl -X DELETE http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f
# {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflict","status":409,
#  "detail":"Bucket 'photos' is not empty. Delete its objects first or repeat with ?force=true.", ...}

curl -i -X DELETE "http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f?force=true"
# HTTP/1.1 204 No Content
```

## Объекты

Объект — файл в бакете под ключом. Ключ уникален в бакете, до 1024 символов, может содержать
`/` как разделитель папок (`docs/2026/report.pdf`), но не может начинаться или заканчиваться
на `/`, содержать пустые сегменты (`a//b`) и управляющие символы. Пустой файл не принимается.
Повторная загрузка под тем же ключом заменяет содержимое.

| Метод | Путь | Ответ |
|-------|------|-------|
| `PUT` | `/api/buckets/{bucketId}/objects/{key}` | `201` + `Location` (новый), `200` (замена), `400`, `404`, `409` |
| `GET` | `/api/buckets/{bucketId}/objects` | `200`, `404` |
| `GET` | `/api/buckets/{bucketId}/objects/{key}` | `200` + файл, `400`, `404` |
| `DELETE` | `/api/buckets/{bucketId}/objects/{key}` | `204`, `400`, `404` |

Файл передаётся как `multipart/form-data` в поле `file`; в Swagger UI для этого есть кнопка
выбора файла. Swagger UI кодирует `/` в ключе как `%2F` — это тоже принимается.

Файлы лежат на диске под случайными именами в папке бакета (`data/{bucketId}/...`), ключ в
путь не попадает. Сначала пишется файл, потом метаданные; если запись метаданных не удалась,
файл удаляется, так что на диске не остаётся мусора.

```bash
B=http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f

# загрузить
curl -i -X PUT "$B/objects/docs/2026/report.txt" -F "file=@report.txt"
# HTTP/1.1 201 Created
# Location: http://localhost:5080/api/buckets/8f9ef581-.../objects/docs/2026/report.txt
# {"id":"bf57d4e7-...","key":"docs/2026/report.txt","size":11,"contentType":"text/plain","createdAt":"...","updatedAt":"..."}

# список объектов бакета
curl "$B/objects"

# скачать
curl -o report.txt "$B/objects/docs/2026/report.txt"

# удалить
curl -i -X DELETE "$B/objects/docs/2026/report.txt"
# HTTP/1.1 204 No Content
```
