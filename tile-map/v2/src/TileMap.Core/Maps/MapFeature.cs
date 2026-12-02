using System.Text.Json.Serialization;
using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>
/// Объект, который пользователь нарисовал поверх карты: метка, линия или фотография.
/// Базовый класс хранит общее (номер и название), а наследники — своё.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(MapMarker), "marker")]
[JsonDerivedType(typeof(MapPolyline), "polyline")]
[JsonDerivedType(typeof(MapPhoto), "photo")]
public abstract record MapFeature
{
    /// <summary>Идентификатор для выбора и удаления объекта.</summary>
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];

    /// <summary>Подпись объекта на карте и в списке.</summary>
    public required string Name { get; init; }

    /// <summary>Точка, к которой привязана подпись.</summary>
    [JsonIgnore]
    public abstract GeoPoint Anchor { get; }

    /// <summary>Тип объекта для интерфейса: «метка», «линия», «фото».</summary>
    [JsonIgnore]
    public abstract string KindName { get; }
}
