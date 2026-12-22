using SpaceTree.Core.Models;

namespace SpaceTree.Core.State;

/// <summary>Преобразование живого дерева в сериализуемый снимок и обратно.</summary>
public static class TreeSnapshot
{
    public static NodeState Capture(FileSystemNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var state = new NodeState
        {
            Name = node.Name,
            FullPath = node.FullPath,
            Kind = node.Kind,
            Size = node.Size,
            LastWriteTime = node.LastWriteTime,
            LastActivity = node.LastActivity,
            CreationTime = node.CreationTime,
            IsLoaded = node is DirectoryNode directory && directory.IsLoaded
        };

        if (node is DriveNode drive)
        {
            state.TotalSize = drive.TotalSize;
            state.FreeSpace = drive.FreeSpace;
            state.Label = drive.Label;
            state.DriveType = drive.DriveType;
        }

        if (node is DirectoryNode)
        {
            foreach (var child in node.Children)
            {
                state.Children.Add(Capture(child));
            }
        }

        return state;
    }

    public static FileSystemNode Restore(NodeState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        FileSystemNode node = state.Kind switch
        {
            NodeKind.File => new FileNode(state.Name, state.FullPath, state.Size, state.LastWriteTime),
            NodeKind.Drive => new DriveNode(
                state.Name,
                state.FullPath,
                state.TotalSize,
                state.FreeSpace,
                state.Label,
                state.DriveType),
            _ => new DirectoryNode(
                state.Name,
                state.FullPath,
                state.Size,
                state.LastWriteTime,
                isLoaded: state.IsLoaded)
        };

        node.Size = state.Size;
        node.CreationTime = state.CreationTime;
        node.LastActivity = state.LastActivity == DateTime.MinValue ? state.LastWriteTime : state.LastActivity;

        if (node is DirectoryNode directory)
        {
            if (state.Children.Count > 0)
            {
                var children = state.Children.Select(Restore).ToArray();
                directory.LoadChildren(children, state.Size, state.LastWriteTime);
            }

            directory.IsLoaded = state.IsLoaded;
        }

        return node;
    }

    public static IReadOnlyList<FileSystemNode> RestoreAll(IEnumerable<NodeState> states) =>
        states.Select(Restore).ToArray();
}
