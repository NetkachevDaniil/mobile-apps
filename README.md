# Мобильные приложения — учебные работы

Репозиторий по дисциплине «Мобильные приложения». Каждое приложение лежит
в своей папке, поэтому проекты не мешают друг другу.

## Папки

| Папка | Что внутри | Состояние |
|---|---|---|
| `tile-map/` | Готовое приложение: карта из тайлов с локальным кешем | Готово |
| `second-app/` | Второе приложение по заданию | Пока пусто |

## Приложение 1 — TileMap (папка `tile-map`)

Карта из тайлов OpenStreetMap, OpenTopoMap, 2ГИС, Яндекс, Google и Esri
с локальным кешем, метками, линиями и фотографиями с GPS.

Внутри три проекта:

- `v2/src/TileMap.Core` — библиотека с логикой карты, без интерфейса;
- `v2/src/TileMap.Desktop` — окно на WPF под Windows;
- `v2/src/TileMap.Cli` — консоль с шестью командами.

Плюс автотесты: `v2/tests/TileMap.Tests` — 104 проверки.

Как запускать, где лежат данные и какие нужны ключи — в `tile-map/README.md`
и в папке `tile-map/docs`.

Кратко:

```powershell
# окно
dotnet run --project tile-map/v2/src/TileMap.Desktop/TileMap.Desktop.csproj

# тесты
dotnet test tile-map/v2/tests/TileMap.Tests/TileMap.Tests.csproj

# консоль
dotnet run --project tile-map/v2/src/TileMap.Cli/TileMap.Cli.csproj -- --help
```

## Приложение 2 — папка `second-app`

Папка создана заранее и ждёт второе приложение. Когда оно появится,
его файлы кладутся сюда, а этот файл дополняется описанием запуска.
