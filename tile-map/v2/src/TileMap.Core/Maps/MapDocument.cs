using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>
/// Состояние рабочей карты: какая подложка включена, куда смотрит камера
/// и какие объекты нарисованы. Именно это сохраняется в файл и загружается обратно.
/// </summary>
public sealed class MapDocument
{
    /// <summary>Версия формата файла.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Версия, записанная в файл.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Идентификатор поставщика тайлов.</summary>
    public string SourceId { get; set; } = "osm";

    /// <summary>Центр просмотра.</summary>
    public GeoPoint Center { get; set; } = new(55.7539, 37.6208);

    /// <summary>Уровень увеличения, может быть дробным.</summary>
    public double Zoom { get; set; } = 12;

    /// <summary>Метки, линии и фотографии.</summary>
    public List<MapFeature> Features { get; set; } = [];

    /// <summary>Документ изменился: интерфейс должен обновить карту и списки.</summary>
    public event EventHandler? Changed;

    /// <summary>Добавляет объект.</summary>
    public void Add(MapFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        Features.Add(feature);
        RaiseChanged();
    }

    /// <summary>Удаляет объект по идентификатору.</summary>
    public bool Remove(string id)
    {
        int index = Features.FindIndex(item => item.Id == id);
        if (index < 0)
        {
            return false;
        }

        Features.RemoveAt(index);
        RaiseChanged();
        return true;
    }

    /// <summary>Возвращает объект или <c>null</c>.</summary>
    public MapFeature? Find(string id) => Features.Find(item => item.Id == id);

    /// <summary>
    /// Переименовывает объект. Объекты неизменяемые, поэтому в список
    /// кладётся копия с новым названием.
    /// </summary>
    public bool Rename(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        int index = Features.FindIndex(item => item.Id == id);
        if (index < 0)
        {
            return false;
        }

        Features[index] = Features[index] with { Name = name.Trim() };
        RaiseChanged();
        return true;
    }

    /// <summary>Заменяет объект с тем же идентификатором (перенос метки на новое место).</summary>
    public bool Replace(MapFeature updated)
    {
        ArgumentNullException.ThrowIfNull(updated);

        int index = Features.FindIndex(item => item.Id == updated.Id);
        if (index < 0)
        {
            return false;
        }

        Features[index] = updated;
        RaiseChanged();
        return true;
    }

    /// <summary>Удаляет все объекты.</summary>
    public void ClearFeatures()
    {
        if (Features.Count == 0)
        {
            return;
        }

        Features.Clear();
        RaiseChanged();
    }

    /// <summary>Сообщает подписчикам, что документ изменился.</summary>
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
