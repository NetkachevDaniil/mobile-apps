namespace TileMap.Desktop.Services;

/// <summary>Что делает приложение при щелчке по карте.</summary>
public enum EditMode
{
    /// <summary>Обычный просмотр: щелчок выбирает объект.</summary>
    Browse = 0,

    /// <summary>Поставить метку.</summary>
    Marker = 1,

    /// <summary>Рисовать линию и мерить расстояние.</summary>
    Measure = 2,
}
