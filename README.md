# TileMap и SpaceTree

Репозиторий с двумя проектами по дисциплине «Разработка мобильных приложений». Неткачев Даниил 241-3211

## Папки

| Папка | Что внутри |
|---|---|
| `tile-map/` | Готовое приложение: карта из тайлов с локальным кешем |
| `second-app/` | Анализатор занятого места на дисках |

## Приложение 1 — TileMap

Карта из тайлов OpenStreetMap, OpenTopoMap, 2ГИС, Яндекс, Google и Esri
с локальным кешем, метками, линиями и фотографиями с GPS.

Внутри два проекта:

- `v2/src/TileMap.Core` — библиотека с логикой карты, без интерфейса;
- `v2/src/TileMap.Desktop` — окно на WPF под Windows.

Запуск:

```powershell
# окно
dotnet run --project tile-map/v2/src/TileMap.Desktop/TileMap.Desktop.csproj

# тесты
dotnet test tile-map/v2/tests/TileMap.Tests/TileMap.Tests.csproj
```

## Приложение 2 — SpaceTree

Сканирование диска или папки, дерево размеров, сортировка и группировка,
недавние крупные файлы, безопасное удаление и сохранение состояния.

Внутри: `src/SpaceTree.Core` (логика без интерфейса), `src/SpaceTree.Desktop`
(WPF), `src/SpaceTree.Cli` (консоль) и `tests/SpaceTree.Core.Tests`.
