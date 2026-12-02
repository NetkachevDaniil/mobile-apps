using TileMap.Cli.Infrastructure;

namespace TileMap.Cli.Commands;

/// <summary>
/// Команда консоли. Каждая команда — отдельный класс, поэтому добавить новую
/// можно, не трогая остальные: достаточно зарегистрировать её в Program.
/// </summary>
public interface IConsoleCommand
{
    /// <summary>Имя команды в командной строке.</summary>
    string Name { get; }

    /// <summary>Строка описания для --help.</summary>
    string Description { get; }

    /// <summary>Пример запуска для --help.</summary>
    string Usage { get; }

    /// <summary>Выполняет команду. Возвращает код возврата: 0 — успех.</summary>
    Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken);
}
