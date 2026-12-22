# TileMap и SpaceTree

Репозиторий с двумя проектами по дисциплине «Разработка мобильных приложений».

Неткачев Даниил, 241-3211.

## Папки

| Папка | Что внутри |
|---|---|
| `tile-map/` | Картографическое приложение с локальным кешем |
| `second-app/` | Анализатор занятого места на дисках |

## Приложение 1 — TileMap

Карта из тайлов OpenStreetMap, OpenTopoMap, 2ГИС, Яндекс, Google и Esri
с локальным кешем, метками, линиями и фотографиями с GPS.

Внутри два проекта:

- `v2/src/TileMap.Core` — библиотека с логикой карты, без интерфейса;
- `v2/src/TileMap.Desktop` — окно на WPF под Windows.

Запуск:

```powershell
dotnet run --project tile-map/v2/src/TileMap.Desktop/TileMap.Desktop.csproj
```

Тестирование:

```powershell
dotnet test tile-map/v2/tests/TileMap.Tests/TileMap.Tests.csproj
```

## Приложение 2 — SpaceTree

Приложение для анализа дискового пространства и управления файлами.
Разработано на C# с использованием .NET 11 и WPF.

Основные возможности:

- сканирование дисков и каталогов;
- навигация по единому индексу без повторного сканирования;
- дерево размеров, кольцевая диаграмма и карта Treemap;
- поиск, сортировка и группировка в виртуальные папки;
- отбор крупных и недавно изменённых файлов;
- кеширование и сохранение снимков;
- частичное обновление индекса;
- создание, копирование, перемещение и удаление файлов и папок.

Структура проекта:

- `src/SpaceTree.Core` — вычислительная логика приложения;
- `src/SpaceTree.Desktop` — графический интерфейс WPF;
- `tests/SpaceTree.Core.Tests` — автоматизированные тесты ядра.

Запуск:

```powershell
dotnet run --project second-app/src/SpaceTree.Desktop/SpaceTree.Desktop.csproj
```

Тестирование:

```powershell
dotnet test second-app/tests/SpaceTree.Core.Tests/SpaceTree.Core.Tests.csproj
```
