namespace SpaceTree.Core.Grouping;

/// <summary>Способ виртуальной группировки содержимого каталога.</summary>
public enum GroupingMode
{
    None,
    ByDate,
    ByType,
    BySize
}

public static class GroupingModeNames
{
    public static string ToRussian(this GroupingMode mode) => mode switch
    {
        GroupingMode.None => "Без группировки",
        GroupingMode.ByDate => "По дате",
        GroupingMode.ByType => "По типу",
        GroupingMode.BySize => "По размеру",
        _ => mode.ToString()
    };
}
