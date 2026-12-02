namespace TileMap.Desktop.Localization;

/// <summary>
/// Тексты интерфейса на двух языках. Русский и английский лежат рядом
/// в одной таблице, поэтому перевести что-то забыть невозможно:
/// у каждого ключа есть оба варианта.
/// </summary>
public static class Loc
{
    /// <summary>Таблица: ключ → [русский, английский].</summary>
    private static readonly Dictionary<string, string[]> Table = new()
    {
        ["title"] = ["TileMap", "TileMap"],

        // Панель подложек.
        ["providers.title"] = ["Подложка", "Base map"],
        ["providers.needKey"] = ["нужен ключ", "key required"],
        ["providers.providers"] = ["Провайдеры", "Providers"],
        ["providers.styles"] = ["Виды карты", "Map styles"],
        ["providers.hint"] = ["Выберите вид карты, который нужен сейчас.", "Pick the map style you need now."],
        ["providers.family"] = ["Провайдер не выбран", "No provider selected"],
        ["providers.coverage"] = ["покрытие", "coverage"],
        ["coverage.boundary"] = ["Зона покрытия: {0}", "Coverage area: {0}"],
        ["coverage.outside"] = ["{0} не покрывает этот регион — выберите другую карту", "{0} does not cover this region — pick another map"],
        ["coverage.overviewOnly"] = ["{0}: здесь только обзорный масштаб (до z{1}) — подробной карты нет", "{0}: overview scale only (up to z{1}) — no detailed map here"],
        ["status.zoomLocked"] = ["Приближение остановлено: у {0} здесь нет подробной карты", "Zoom stopped: {0} has no detailed map here"],
        ["style.Схема"] = ["Схема", "Scheme"],
        ["style.Спутник"] = ["Спутник", "Satellite"],
        ["style.Гибрид"] = ["Гибрид", "Hybrid"],
        ["style.Рельеф"] = ["Рельеф", "Terrain"],

        // Кнопки на карте.
        ["tool.marker"] = ["Метка", "Marker"],
        ["tool.measure"] = ["Линейка", "Ruler"],
        ["tool.layers"] = ["Слои и провайдеры", "Layers and providers"],
        ["tool.source"] = ["Выбрать вид карты", "Choose map style"],
        ["tool.settings"] = ["Настройки", "Settings"],
        ["tool.zoomIn"] = ["Приблизить", "Zoom in"],
        ["tool.zoomOut"] = ["Отдалить", "Zoom out"],
        ["tool.features"] = ["Скрыть объекты", "Hide objects"],
        ["tool.locate"] = ["Где я", "Where am I"],
        ["tool.photos"] = ["Фото с GPS", "GPS photos"],

        // Подсказки инструментов.
        ["hint.marker"] = ["Нажмите на карту, чтобы поставить метку", "Click the map to place a marker"],
        ["hint.measure"] = ["Нажмите на карту, чтобы начать линию", "Click the map to start a line"],
        ["hint.measure.next"] = ["Добавьте следующую точку или нажмите «Готово»", "Add another point or press Finish"],
        ["hint.undoPoint"] = ["Убрать точку", "Remove point"],
        ["hint.finish"] = ["Готово", "Finish"],
        ["hint.cancel"] = ["Отмена", "Cancel"],
        ["hint.points"] = ["Точек", "Points"],
        ["hint.length"] = ["Длина", "Length"],

        // Карточка объекта.
        ["feature.marker"] = ["Метка", "Marker"],
        ["feature.route"] = ["Линия", "Line"],
        ["feature.photo"] = ["Фото", "Photo"],
        ["feature.rename"] = ["Переименовать", "Rename"],
        ["feature.delete"] = ["Удалить", "Delete"],
        ["feature.close"] = ["Закрыть", "Close"],
        ["feature.open"] = ["Открыть фото", "Open photo"],
        ["feature.name"] = ["Название", "Name"],

        // Настройки.
        ["settings.title"] = ["Настройки", "Settings"],
        ["settings.map"] = ["Карта", "Map"],
        ["settings.cache"] = ["Кеш тайлов", "Tile cache"],
        ["settings.prefetch"] = ["Предзагрузка области", "Area download"],
        ["settings.objects"] = ["Объекты на карте", "Map objects"],
        ["settings.app"] = ["Приложение", "Application"],
        ["settings.file"] = ["Файл карты", "Map file"],
        ["settings.keys"] = ["Ключи доступа", "Access keys"],

        ["settings.offline"] = ["Работать без сети", "Work offline"],
        ["settings.grid"] = ["Сетка тайлов", "Tile grid"],
        ["settings.coordinates"] = ["Координаты курсора", "Cursor coordinates"],
        ["settings.cacheDays"] = ["Срок хранения, дней", "Cache age, days"],
        ["settings.cacheLimit"] = ["Предел кеша, МБ", "Cache limit, MB"],
        ["settings.parallel"] = ["Одновременных загрузок", "Parallel downloads"],
        ["settings.levels"] = ["Уровни предзагрузки", "Download levels"],
        ["settings.theme"] = ["Тема", "Theme"],
        ["settings.theme.light"] = ["Светлая", "Light"],
        ["settings.theme.dark"] = ["Тёмная", "Dark"],
        ["settings.language"] = ["Язык", "Language"],
        ["settings.cacheSize"] = ["Занято в кеше", "Cache size"],
        ["settings.megabytes"] = ["МБ", "MB"],
        ["settings.clearCache"] = ["Очистить кеш", "Clear cache"],
        ["settings.trimCache"] = ["Сжать до предела", "Trim to limit"],
        ["settings.loadArea"] = ["Скачать видимую область", "Download visible area"],
        ["settings.stopArea"] = ["Остановить загрузку", "Stop download"],
        ["settings.saveMap"] = ["Сохранить карту", "Save map"],
        ["settings.openMap"] = ["Открыть карту", "Open map"],
        ["settings.newMap"] = ["Новая карта", "New map"],
        ["settings.importPhotos"] = ["Добавить фото с GPS", "Add GPS photos"],
        ["settings.help"] = ["Справка и горячие клавиши", "Help and shortcuts"],
        ["settings.folder"] = ["Папка данных", "Data folder"],
        ["settings.about"] = ["© OpenStreetMap, OpenTopoMap, Яндекс, Google, 2ГИС, Esri", "© OpenStreetMap, OpenTopoMap, Yandex, Google, 2GIS, Esri"],
        ["settings.emptyObjects"] = ["Пока ничего не нарисовано", "Nothing drawn yet"],

        // Сообщения.
        ["status.markerAdded"] = ["Метка «{0}» добавлена", "Marker \"{0}\" added"],
        ["status.routeAdded"] = ["Линия «{0}» добавлена", "Line \"{0}\" added"],
        ["status.saved"] = ["Карта сохранена", "Map saved"],
        ["status.loaded"] = ["Карта загружена", "Map loaded"],
        ["status.cacheCleared"] = ["Кеш очищен", "Cache cleared"],
        ["status.photosAdded"] = ["Добавлено фото: {0}", "Photos added: {0}"],
        ["status.noGps"] = ["В выбранных файлах нет координат", "No coordinates in selected files"],
        ["status.needKey"] = ["Для этой карты нужен ключ — откройте настройки", "This map needs a key — open settings"],
        ["status.offline"] = ["Офлайн: показываем кеш", "Offline: showing cache"],
        ["status.areaDone"] = ["Загружено тайлов: {0}", "Tiles downloaded: {0}"],
        ["status.areaStopped"] = ["Загрузка остановлена", "Download stopped"],
        ["status.noCoords"] = ["Введите координаты в виде 55.75, 37.62", "Enter coordinates like 55.75, 37.62"],
        ["status.locating"] = ["Определяю местоположение…", "Locating…"],
        ["status.located"] = ["Вы примерно здесь: {0}", "You are about here: {0}"],
        ["status.locationFailed"] = ["Не удалось определить местоположение", "Could not determine your location"],
        ["status.here"] = ["Вы здесь", "You are here"],

        // Диалоги и справка.
        ["dialog.saveTitle"] = ["Сохранить карту", "Save map"],
        ["dialog.openTitle"] = ["Открыть карту", "Open map"],
        ["dialog.photoTitle"] = ["Фотографии с координатами", "Photos with coordinates"],
        ["dialog.photoFilter"] = ["Фотографии (*.jpg;*.jpeg)|*.jpg;*.jpeg|Все файлы (*.*)|*.*", "Photos (*.jpg;*.jpeg)|*.jpg;*.jpeg|All files (*.*)|*.*"],
        ["dialog.filter"] = ["Карта TileMap (*.tilemap.json)|*.tilemap.json|Все файлы (*.*)|*.*", "TileMap map (*.tilemap.json)|*.tilemap.json|All files (*.*)|*.*"],
        ["help.title"] = ["Справка", "Help"],
        ["help.shortcuts"] = ["Горячие клавиши", "Keyboard shortcuts"],
        ["help.console"] = ["Командная строка", "Command line"],
        ["help.close"] = ["Закрыть (Esc)", "Close (Esc)"],
    };

    private static string _language = "ru";

    /// <summary>Язык интерфейса: "ru" или "en".</summary>
    public static string Language
    {
        get => _language;
        set
        {
            string normalized = value == "en" ? "en" : "ru";
            if (normalized == _language)
            {
                return;
            }

            _language = normalized;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>Язык сменился — надо пересобрать подписи.</summary>
    public static event EventHandler? Changed;

    /// <summary>Русский интерфейс включён.</summary>
    public static bool IsRussian => _language == "ru";

    /// <summary>Текст по ключу.</summary>
    public static string T(string key)
    {
        if (Table.TryGetValue(key, out string[]? pair))
        {
            return IsRussian ? pair[0] : pair[1];
        }

        // Ключа нет — показываем сам ключ, чтобы опечатка сразу была видна.
        return key;
    }

    /// <summary>Текст по ключу с подстановкой значения.</summary>
    public static string T(string key, object value) =>
        string.Format(T(key), value);

    /// <summary>Текст по ключу с двумя подстановками: название карты и уровень.</summary>
    public static string T(string key, object first, object second) =>
        string.Format(T(key), first, second);
}
