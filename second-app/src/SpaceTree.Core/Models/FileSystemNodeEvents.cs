namespace SpaceTree.Core.Models;

public sealed class FileSystemNodeEventArgs(FileSystemNode node) : EventArgs
{
    public FileSystemNode Node { get; } = node;
}

public sealed class FileSystemNodeChangedEventArgs(
    FileSystemNode node,
    string propertyName,
    long oldValue,
    long newValue) : EventArgs
{
    public FileSystemNode Node { get; } = node;
    public string PropertyName { get; } = propertyName;
    public long OldValue { get; } = oldValue;
    public long NewValue { get; } = newValue;
}
