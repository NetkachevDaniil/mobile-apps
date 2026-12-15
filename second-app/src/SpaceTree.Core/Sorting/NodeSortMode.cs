namespace SpaceTree.Core.Sorting;

/// <summary>Режим сортировки дочерних узлов.</summary>
public enum NodeSortMode
{
    SizeDescending,
    SizeAscending,
    NameAscending,
    NameDescending,
    DateNewest,
    DateOldest,
    Type
}

public static class NodeSortModeNames
{
    public static string ToRussian(this NodeSortMode mode) => mode switch
    {
        NodeSortMode.SizeDescending => "Размер ↓",
        NodeSortMode.SizeAscending => "Размер ↑",
        NodeSortMode.NameAscending => "Имя А–Я",
        NodeSortMode.NameDescending => "Имя Я–А",
        NodeSortMode.DateNewest => "Дата: новые",
        NodeSortMode.DateOldest => "Дата: старые",
        NodeSortMode.Type => "Тип",
        _ => mode.ToString()
    };
}
