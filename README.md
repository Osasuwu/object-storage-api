# Object Storage API

Учебное объектное хранилище на ASP.NET Core (.NET 10): бакеты и объекты в них. Метаданные
хранятся в PostgreSQL, содержимое файлов — на диске.

## Цель и задача

Сервис для приложений и разработчиков, которым нужно хранить файлы по HTTP, не заводя для
этого облачное хранилище: загрузить файл под понятным ключом, получить его обратно, не
потерять прошлые версии при перезаписи и не дать одному разделу занять весь диск. Это
упрощённая модель S3-подобного хранилища: бакет — контейнер с квотой, объект — файл под
ключом, у объекта есть история версий.

Возможности:

- [бакеты](#бакеты) — создание, список, переименование, удаление (непустой — только с `?force=true`);
- [объекты](#объекты) — загрузка файла под ключом, список, скачивание, удаление;
- [версии](#версии) — повторная загрузка под тем же ключом добавляет версию, любую можно
  скачать или удалить;
- [квоты](#квоты) — лимит места на бакет, загрузка сверх него отклоняется до записи файла;
- ошибки в формате [ProblemDetails](#ошибки), документация в Swagger UI.

Сценарии: завести бакет с квотой → загрузить файлы → перезаписать файл и откатиться к прошлой
версии → посмотреть, сколько места занято → удалить ненужное (или весь бакет с `?force=true`).

## Почему ASP.NET Core

- Потоковая работа с файлами из коробки: multipart-загрузка и отдача файла (`File(stream)`)
  без чтения целиком в память.
- Встроенный DI, конфигурация (appsettings, переменные окружения, user secrets) и
  ProblemDetails — слои и обработка ошибок собираются стандартными средствами, без сторонних
  библиотек.
- EF Core с провайдером Npgsql: схема PostgreSQL ведётся миграциями, запросы асинхронные.
- Swagger (Swashbuckle) строится по контроллерам и XML-комментариям, документация не
  расходится с кодом.
- Кроссплатформенность: один и тот же код собирается и тестируется в CI на Linux и
  запускается на Windows.

## Участники

Проект выполнен одним участником — [Osasuwu](https://github.com/Osasuwu): анализ требований,
проектирование API и схемы БД, разработка, тесты, документация.

## Требования

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) — `dotnet --version` от `10.0`
- [Docker](https://www.docker.com/) с Docker Compose (для PostgreSQL)
- git и curl для примеров (в Windows 10+ `curl.exe` уже есть)
- свободные порты `5432` (PostgreSQL) и `5080` (API)

Инструмент миграций `dotnet-ef` ставить глобально не нужно: он закреплён в
`dotnet-tools.json` и ставится командой `dotnet tool restore`.

## Быстрый старт

```bash
git clone https://github.com/Osasuwu/object-storage-api.git
cd object-storage-api

# 1. пароль базы: скопируйте пример и впишите любой пароль в POSTGRES_PASSWORD
cp .env.example .env            # PowerShell: Copy-Item .env.example .env

# 2. PostgreSQL в Docker
docker compose up -d --wait

# 3. строка подключения с тем же паролем — в user secrets, не в репозиторий
dotnet user-secrets set ConnectionStrings:Default "Host=localhost;Port=5432;Database=objectstorage;Username=objectstorage;Password=<пароль из .env>" --project src/ObjectStorage.Api

# 4. API
dotnet run --project src/ObjectStorage.Api
```

Откройте <http://localhost:5080/swagger>. В Development миграции применяются при старте сами,
отдельный шаг не нужен. Подробности каждого шага — ниже.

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
cp .env.example .env            # впишите пароль в POSTGRES_PASSWORD
docker compose up -d --wait
```

Пароль в репозитории не хранится: `docker compose` берёт `POSTGRES_PASSWORD` из файла `.env`
рядом с `docker-compose.yml`, а `.env` в git не попадает. Без пароля compose не стартует и
говорит, что его нужно задать. Пароль лучше выбрать из букв и цифр: `;` ломает строку
подключения. Порт меняется переменной `POSTGRES_PORT` там же.

`--wait` дожидается, пока база пройдёт healthcheck. Поднимается PostgreSQL 17 на
`127.0.0.1:5432` (с других машин недоступен), база и пользователь — `objectstorage`.

Пароль задаётся при первом создании тома. Чтобы сменить его потом, том нужно пересоздать:
`docker compose down -v` (удаляет данные базы).

### 2. Строка подключения

Приложение берёт её из `ConnectionStrings:Default`; в `appsettings*.json` её нет. В Development
она хранится в [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) —
вне папки проекта, в профиле пользователя:

```bash
dotnet user-secrets set ConnectionStrings:Default "Host=localhost;Port=5432;Database=objectstorage;Username=objectstorage;Password=<пароль из .env>" --project src/ObjectStorage.Api
dotnet user-secrets list --project src/ObjectStorage.Api   # проверить
```

В другом окружении её задают переменной окружения:

```bash
export ConnectionStrings__Default="Host=...;Port=5432;Database=...;Username=...;Password=..."
```

В PowerShell: `$env:ConnectionStrings__Default = "Host=...;..."`.

Без строки подключения приложение не стартует и пишет, как её задать.

Содержимое объектов пишется в папку `Storage:RootPath` (по умолчанию `data`, относительно
папки проекта API; в git она не попадает). Переменная окружения — `Storage__RootPath`.

### 3. Миграции

В Development миграции применяются автоматически при старте (`Database:MigrateOnStartup`).
Вручную:

```bash
dotnet tool restore
dotnet build    # на свежем клоне: ef нужны восстановленные пакеты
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
| 400 | невалидный ввод: плохое или занятое имя бакета, отрицательная квота, плохой ключ объекта, пустой файл |
| 404 | бакет, объект или версия не найдены |
| 409 | удаление непустого бакета без `?force=true`; загрузка сверх квоты; квота ниже занятого места; одновременная загрузка одного ключа |
| 500 | непредвиденная ошибка |

## Демо: CRUD и ошибки

Готовая последовательность для bash (на Windows — Git Bash) при запущенном API. Команды идут
по порядку: следующие берут `id` бакета из заголовка `Location` первой.

```bash
API=http://localhost:5080/api

# 1. создать бакет → 201 Created + Location
curl -si -X POST $API/buckets -H "Content-Type: application/json" \
  -d '{"name":"demo"}' | tee create.txt
ID=$(sed -nE 's#^Location: .*/buckets/([^[:space:]]+).*#\1#ip' create.txt)

# 2. прочитать → 200 OK
curl -i $API/buckets/$ID

# 3. изменить: новое имя и квота 1 МБ → 200 OK
curl -i -X PUT $API/buckets/$ID -H "Content-Type: application/json" \
  -d '{"name":"demo-renamed","quotaBytes":1048576}'

# 4. загрузить объект в бакет → 201 Created; список объектов → 200 OK
printf 'hello' > hello.txt
curl -i -X PUT $API/buckets/$ID/objects/hello.txt -F "file=@hello.txt"
curl -i $API/buckets/$ID/objects

# 5. 400 Bad Request: невалидное имя, ProblemDetails с полем errors.name
curl -i -X POST $API/buckets -H "Content-Type: application/json" -d '{"name":"Bad_Name"}'

# 6. 404 Not Found: такого бакета нет
curl -i $API/buckets/00000000-0000-0000-0000-000000000000

# 7. удалить: без force → 409 (бакет не пуст), с force → 204 No Content
curl -i -X DELETE $API/buckets/$ID
curl -i -X DELETE "$API/buckets/$ID?force=true"

# 8. бакет удалён → 404
curl -i $API/buckets/$ID
rm -f create.txt hello.txt
```

То же можно показать в Swagger UI: `http://localhost:5080/swagger`.

## Бакеты

Имя бакета: от 3 до 63 символов, строчные латинские буквы, цифры и дефис, начинается и
заканчивается буквой или цифрой. Имя уникально.

| Метод | Путь | Ответ |
|-------|------|-------|
| `POST` | `/api/buckets` | `201` + `Location`, `400` |
| `GET` | `/api/buckets` | `200` |
| `GET` | `/api/buckets/{id}` | `200`, `404` |
| `PUT` | `/api/buckets/{id}` | `200`, `400`, `404`, `409` |
| `DELETE` | `/api/buckets/{id}[?force=true]` | `204`, `404`, `409` |

У бакета может быть квота (`quotaBytes`), ответ всегда показывает занятое место
(`usedBytes`) — см. [Квоты](#квоты).

Непустой бакет удаляется только с `?force=true`: вместе с ним удаляются все его объекты и их
файлы на диске. Без флага ответ — `409`, бакет не трогается.

Примеры для bash (в PowerShell вызывайте `curl.exe`):

```bash
# создать
curl -i -X POST http://localhost:5080/api/buckets \
  -H "Content-Type: application/json" -d '{"name":"photos"}'
# HTTP/1.1 201 Created
# Location: http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f
# {"id":"8f9ef581-...","name":"photos","quotaBytes":null,"usedBytes":0,"createdAt":"...","updatedAt":"..."}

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
Повторная загрузка под тем же ключом добавляет новую версию (см. [Версии](#версии)).

| Метод | Путь | Ответ |
|-------|------|-------|
| `PUT` | `/api/buckets/{bucketId}/objects/{key}` | `201` + `Location` (новый объект), `200` (новая версия), `400`, `404`, `409` |
| `GET` | `/api/buckets/{bucketId}/objects` | `200` (у каждого объекта — его последняя версия), `404` |
| `GET` | `/api/buckets/{bucketId}/objects/{key}[?versionId=]` | `200` + файл + `X-Version-Id`, `400`, `404` |
| `DELETE` | `/api/buckets/{bucketId}/objects/{key}[?versionId=]` | `204`, `400`, `404` |
| `GET` | `/api/buckets/{bucketId}/versions/{key}` | `200` (версии от новой к старой), `400`, `404` |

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
# {"id":"bf57d4e7-...","key":"docs/2026/report.txt","versionId":"3c1d...","size":11,"contentType":"text/plain","createdAt":"...","updatedAt":"..."}

# список объектов бакета
curl "$B/objects"

# скачать последнюю версию
curl -o report.txt "$B/objects/docs/2026/report.txt"

# удалить объект целиком, со всеми версиями
curl -i -X DELETE "$B/objects/docs/2026/report.txt"
# HTTP/1.1 204 No Content
```

### Версии

Каждая загрузка под существующим ключом — новая версия, старые файлы остаются на диске.
Версии нумеруются с 1, новая получает номер на единицу больше наибольшего из оставшихся.
Без `versionId` скачивание отдаёт последнюю версию, удаление убирает объект со всеми версиями.
С `versionId` — конкретную версию; заголовок `X-Version-Id` в ответе на скачивание показывает,
какая версия отдана.

Удаление последней версии делает текущей предыдущую. Удаление единственной версии удаляет
объект. Объекты, загруженные до появления версий, после миграции стали версией 1.

```bash
curl -X PUT "$B/objects/notes.txt" -F "file=@v1.txt"   # 201, versionId v1
curl -X PUT "$B/objects/notes.txt" -F "file=@v2.txt"   # 200, versionId v2

# список версий, от новой к старой
curl "$B/versions/notes.txt"
# [{"id":"<v2>","number":2,"size":...,"isLatest":true},
#  {"id":"<v1>","number":1,"size":...,"isLatest":false}]

# скачать конкретную версию
curl -i "$B/objects/notes.txt?versionId=<v1>"
# X-Version-Id: <v1>

# удалить последнюю версию — текущей становится v1
curl -i -X DELETE "$B/objects/notes.txt?versionId=<v2>"
# HTTP/1.1 204 No Content

# неизвестная версия
curl "$B/objects/notes.txt?versionId=00000000-0000-0000-0000-000000000001"
# {"status":404,"detail":"Version '00000000-...' of object 'notes.txt' was not found.", ...}
```

### Квоты

Квота — необязательный лимит бакета в байтах (`quotaBytes`); `null` — без лимита,
отрицательное значение — `400`. Занятое место (`usedBytes`) — сумма размеров всех версий всех
объектов бакета: старые версии тоже лежат на диске, поэтому тоже считаются. Удаление версии или
объекта освобождает место.

Квота проверяется до записи файла: загрузка, после которой занятое место превысит квоту,
получает `409`, и на диск ничего не пишется. Загрузка, которая заполняет квоту ровно, проходит.
Квоту нельзя уменьшить ниже уже занятого места — тоже `409`, бакет не меняется.
`PUT` заменяет имя и квоту целиком: без `quotaBytes` в теле квота снимается.

Две одновременные загрузки могут обе пройти проверку и вместе превысить квоту: квота — лимит
на момент проверки, а не резервирование места.

```bash
# бакет с квотой 10 МБ
curl -X POST http://localhost:5080/api/buckets \
  -H "Content-Type: application/json" -d '{"name":"photos","quotaBytes":10485760}'
# {"id":"8f9ef581-...","name":"photos","quotaBytes":10485760,"usedBytes":0,...}

# изменить квоту (имя передаётся всегда)
curl -X PUT http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f \
  -H "Content-Type: application/json" -d '{"name":"photos","quotaBytes":20971520}'

# снять квоту
curl -X PUT http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f \
  -H "Content-Type: application/json" -d '{"name":"photos"}'
```

Загрузка сверх квоты (квота 10 байт, занято 10):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "Uploading 1 bytes would exceed the quota of bucket 'photos': 10 of 10 bytes used, 0 left.",
  "quotaBytes": 10,
  "usedBytes": 10,
  "remainingBytes": 0,
  "attemptedBytes": 1
}
```

Квота ниже занятого места:

```bash
curl -X PUT http://localhost:5080/api/buckets/8f9ef581-a0f8-4aa7-a825-b54a1ac39b0f \
  -H "Content-Type: application/json" -d '{"name":"photos","quotaBytes":9}'
# {"status":409,"detail":"Quota of 9 bytes is below the 10 bytes bucket 'photos' already uses.",
#  "quotaBytes":9,"usedBytes":10, ...}
```
