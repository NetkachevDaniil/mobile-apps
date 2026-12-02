using System.Globalization;

namespace TileMap.Cli.Infrastructure;

/// <summary>
/// Разбор аргументов командной строки: позиционные значения и ключи вида
/// <c>--source osm</c>. Ошибки разбора превращаются в понятные сообщения.
/// </summary>
public sealed class Arguments
{
    private readonly List<string> _values = [];
    private readonly Dictionary<string, string> _options = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Готовый разбор списка аргументов.</summary>
    public static Arguments Parse(IEnumerable<string> tokens)
    {
        Arguments arguments = new();
        string[] list = [.. tokens];

        for (int index = 0; index < list.Length; index++)
        {
            string token = list[index];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                arguments._values.Add(token);
                continue;
            }

            string name = token[2..];
            string? value = index + 1 < list.Length && !list[index + 1].StartsWith("--", StringComparison.Ordinal)
                ? list[++index]
                : "true";

            arguments._options[name] = value;
        }

        return arguments;
    }

    /// <summary>Сколько позиционных значений передано.</summary>
    public int Count => _values.Count;

    /// <summary>Позиционное значение по номеру.</summary>
    /// <exception cref="CommandLineException">Значения нет.</exception>
    public string Value(int index)
    {
        if (index >= _values.Count)
        {
            throw new CommandLineException($"Не хватает аргумента номер {index + 1}.");
        }

        return _values[index];
    }

    /// <summary>Позиционное значение как дробное число.</summary>
    public double Number(int index)
    {
        string text = Value(index);
        if (!double.TryParse(text, CultureInfo.InvariantCulture, out double number) &&
            !double.TryParse(text.Replace(',', '.'), CultureInfo.InvariantCulture, out number))
        {
            throw new CommandLineException($"«{text}» — это не число.");
        }

        return number;
    }

    /// <summary>Позиционное значение как целое число.</summary>
    public int Integer(int index)
    {
        double number = Number(index);
        return (int)Math.Round(number);
    }

    /// <summary>Значение ключа или значение по умолчанию.</summary>
    public string? Option(string name, string? fallback = null) =>
        _options.TryGetValue(name, out string? value) ? value : fallback;

    /// <summary>Передан ли ключ.</summary>
    public bool Has(string name) => _options.ContainsKey(name);

    /// <summary>Проверяет, что позиционных значений не меньше заданного числа.</summary>
    public void Require(int count, string usage)
    {
        if (_values.Count < count)
        {
            throw new CommandLineException($"Нужно параметров: {count}. Пример: {usage}");
        }
    }
}

/// <summary>Ошибка в аргументах: печатается без стека вызовов.</summary>
public sealed class CommandLineException : Exception
{
    /// <summary>Создаёт ошибку с текстом для пользователя.</summary>
    public CommandLineException(string message)
        : base(message)
    {
    }
}
