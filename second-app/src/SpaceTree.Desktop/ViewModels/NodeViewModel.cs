using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;

namespace SpaceTree.Desktop.ViewModels;

/// <summary>Отображаемый узел дерева. Оборачивает модель и хранит состояние UI (раскрыт/выбран).</summary>
public sealed class NodeViewModel : ObservableObject
{
    private readonly NodeViewModel? _parent;
    private bool _isExpanded;
    private bool _isSelected;

    public NodeViewModel(FileSystemNode model, NodeViewModel? parent = null)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _parent = parent;
    }

    public FileSystemNode Model { get; }

    /// <summary>Каталог, из которого построена виртуальная группа (если это группа).</summary>
    public FileSystemNode? GroupOwner { get; init; }

    public NodeViewModel? Parent => _parent;

    public ObservableCollection<NodeViewModel> Children { get; } = [];

    public bool IsPlaceholder { get; init; }

    public string Name => IsPlaceholder ? "Загрузка…" : Model.Name;

    public string FullPath => Model.FullPath;

    public long Size => Model.Size;

    public string SizeText => SizeFormatter.Format(Size);

    public string ExactSizeText => SizeFormatter.FormatExact(Size);

    public double PercentOfParent =>
        _parent is { Model.Size: > 0 } parent
            ? Math.Clamp(Size * 100d / parent.Model.Size, 0d, 100d)
            : 100d;

    public string PercentText => $"{PercentOfParent:0.#}%";

    public bool IsVirtual => Model.IsVirtual;

    public bool IsDirectory => Model.IsDirectory;

    public bool IsDeletable => !IsVirtual && !IsPlaceholder && Model.Kind != NodeKind.Drive;

    public bool IsUnloadedDirectory => Model is DirectoryNode { IsLoaded: false } && !IsPlaceholder;

    public bool IsLoaded => Model is not DirectoryNode directory || directory.IsLoaded;

    public string KindText => Model.Kind switch
    {
        NodeKind.Drive => "Диск",
        NodeKind.Directory => "Папка",
        NodeKind.VirtualGroup => "Виртуальная папка",
        _ => FileTypeClassifier.GetDisplayName(Path.GetExtension(Model.Name))
    };

    public string TypeText => Model is FileNode file
        ? $"{FileTypeClassifier.GetDisplayName(file.Extension)} · {FileTypeClassifier.GetCategory(file.Extension)}"
        : KindText;

    public string DateText => Model.LastWriteTime == DateTime.MinValue
        ? "—"
        : Model.LastWriteTime.ToString("dd.MM.yyyy HH:mm");

    public string LocationText => IsVirtual ? "Виртуальная папка (на диске не существует)" : Model.FullPath;

    public int ChildrenCount => IsPlaceholder ? 0 : Model.ChildCount;

    public string DetailsText => $"{ChildrenCount} объектов";

    public string ToolTip => IsPlaceholder
        ? "Нажмите, чтобы загрузить содержимое"
        : $"{LocationText}{Environment.NewLine}{SizeText} · изменён {DateText}";

    /// <summary>Иконка узла: все папки (включая виртуальные группы) выглядят одинаково.</summary>
    public Geometry Icon => Model.Kind switch
    {
        NodeKind.Drive => NodeIcons.Drive,
        NodeKind.Directory => NodeIcons.Folder,
        NodeKind.VirtualGroup => NodeIcons.Folder,
        _ => NodeIcons.File
    };

    /// <summary>Цвет иконки: папки тёплые, файлы нейтральные.</summary>
    public string IconColorKey => Model.Kind switch
    {
        NodeKind.Drive => "AccentBrush",
        NodeKind.Directory => "FolderBrush",
        NodeKind.VirtualGroup => "FolderBrush",
        _ => "FileBrush"
    };

    public Brush IconBrush =>
        (Application.Current?.TryFindResource(IconColorKey) as Brush) ?? Brushes.Gray;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public void SetChildren(IEnumerable<NodeViewModel> children)
    {
        Children.Clear();

        foreach (var child in children)
        {
            Children.Add(child);
        }
    }

    public void AddPlaceholder()
    {
        if (Children.Count == 0 && IsUnloadedDirectory)
        {
            Children.Add(CreatePlaceholder());
        }
    }

    public static NodeViewModel CreatePlaceholder()
    {
        var fake = new DirectoryNode("Загрузка…", "spacetree://loading", 0, DateTime.MinValue, isLoaded: false);
        return new NodeViewModel(fake) { IsPlaceholder = true };
    }
}
