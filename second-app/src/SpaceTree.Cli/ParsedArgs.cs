namespace SpaceTree.Cli;

/// <summary>Небольшой разбор аргументов командной строки без внешних зависимостей.</summary>
internal sealed class ParsedArgs
{
    private static readonly HashSet<string> BooleanFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "help",
        "version",
        "hidden",
        "system",
        "all",
        "recent",
        "json",
        "yes",
        "permanent",
        "deep",
        "no-progress"
    };

    private readonly Dictionary<string, string?> _options = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Positional { get; } = [];

    public static ParsedArgs Parse(string[] args)
    {
        var result = new ParsedArgs();

        for (var index = 0; index < args.Length; index++)
        {
            var token = args[index];

            if (token.StartsWith("--", StringComparison.Ordinal) && token.Length > 2)
            {
                var body = token[2..];
                var equalsIndex = body.IndexOf('=');

                if (equalsIndex > 0)
                {
                    result._options[body[..equalsIndex]] = body[(equalsIndex + 1)..];
                    continue;
                }

                if (BooleanFlags.Contains(body))
                {
                    result._options[body] = null;
                    continue;
                }

                if (index + 1 < args.Length && !args[index + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    result._options[body] = args[++index];
                }
                else
                {
                    result._options[body] = null;
                }

                continue;
            }

            result.Positional.Add(token);
        }

        return result;
    }

    public bool HasFlag(string name) => _options.ContainsKey(name);

    public string? Get(string name) =>
        _options.TryGetValue(name, out var value) ? value : null;

    public bool TryGet(string name, out string? value)
    {
        if (_options.TryGetValue(name, out value))
        {
            return true;
        }

        value = null;
        return false;
    }
}
