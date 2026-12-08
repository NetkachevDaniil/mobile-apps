# TileMap и ...

Репозиторий с двумя проектами по дисциплине «Разработка мобильных приложений».

## Папки

| Папка | Что внутри |
|---|---|
| `tile-map/` | Готовое приложение: карта из тайлов с локальным кешем |
| `second-app/` | ??? |

## Приложение 1 — TileMap

Карта из тайлов OpenStreetMap, OpenTopoMap, 2ГИС, Яндекс, Google и Esri
с локальным кешем, метками, линиями и фотографиями с GPS.

Внутри три проекта:

- `v2/src/TileMap.Core` — библиотека с логикой карты, без интерфейса;
- `v2/src/TileMap.Desktop` — окно на WPF под Windows;
- `v2/src/TileMap.Cli` — консоль с шестью командами.

Запуск:

```powershell
# окно
dotnet run --project tile-map/v2/src/TileMap.Desktop/TileMap.Desktop.csproj

# тесты
dotnet test tile-map/v2/tests/TileMap.Tests/TileMap.Tests.csproj

# консоль
dotnet run --project tile-map/v2/src/TileMap.Cli/TileMap.Cli.csproj -- --help
```

## Приложение 2 — папка `second-app`

Тут что-то появится
