using System.IO.Enumeration;
using SpaceTree.Core.Models;

namespace SpaceTree.Core.Navigation;

/// <summary>Одинаковые правила поиска для дерева, диаграммы, карты и отбора.</summary>
public readonly struct NodeSearchPattern
{
    private readonly string _term;
    private readonly bool _byPath;
    private readonly bool _wildcard;

    public NodeSearchPattern(string? query)
    {
        var term = (query ?? "").Trim();
        IsActive = term.Length > 0;
        _byPath = term.StartsWith("path:", StringComparison.OrdinalIgnoreCase);
        _term = _byPath ? term[5..].Trim() : term;
        _wildcard = !_byPath && (_term.Contains('*') || _term.Contains('?'));
    }

    public bool IsActive { get; }

    public bool Matches(FileSystemNode node)
    {
        if (!IsActive) return true;
        if (_term.Length == 0) return false;
        var value = _byPath ? node.FullPath : node.Name;
        return _wildcard
            ? FileSystemName.MatchesSimpleExpression(_term, value, ignoreCase: true)
            : value.Contains(_term, StringComparison.OrdinalIgnoreCase);
    }
}
