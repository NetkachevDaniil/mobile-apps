namespace SpaceTree.Desktop.ViewModels;

/// <summary>Элемент выпадающего списка: значение + подпись.</summary>
public sealed record NamedValue<T>(T Value, string Name)
{
    public override string ToString() => Name;
}
