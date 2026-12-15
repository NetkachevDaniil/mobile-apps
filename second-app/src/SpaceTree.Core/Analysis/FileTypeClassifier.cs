namespace SpaceTree.Core.Analysis;

/// <summary>Классификация файлов по расширению для группировки и иконок.</summary>
public static class FileTypeClassifier
{
    public const string Folders = "Папки";
    public const string Images = "Изображения";
    public const string Video = "Видео";
    public const string Audio = "Аудио";
    public const string Documents = "Документы";
    public const string Archives = "Архивы";
    public const string Code = "Код";
    public const string Programs = "Программы";
    public const string Other = "Другое";

    private static readonly HashSet<string> ImageExtensions =
    [
        "jpg", "jpeg", "png", "gif", "bmp", "webp", "tif", "tiff", "svg", "ico", "heic", "raw", "psd"
    ];

    private static readonly HashSet<string> VideoExtensions =
    [
        "mp4", "mkv", "avi", "mov", "wmv", "flv", "webm", "m4v", "mpg", "mpeg", "ts", "3gp"
    ];

    private static readonly HashSet<string> AudioExtensions =
    [
        "mp3", "wav", "flac", "aac", "ogg", "wma", "m4a", "opus", "aiff", "ape"
    ];

    private static readonly HashSet<string> DocumentExtensions =
    [
        "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "rtf", "odt", "ods", "odp",
        "epub", "fb2", "djvu", "md", "csv"
    ];

    private static readonly HashSet<string> ArchiveExtensions =
    [
        "zip", "rar", "7z", "tar", "gz", "bz2", "xz", "iso", "cab", "zst", "lz", "lzma"
    ];

    private static readonly HashSet<string> CodeExtensions =
    [
        "cs", "fs", "vb", "js", "ts", "tsx", "jsx", "py", "java", "kt", "kts", "c", "h", "cpp",
        "hpp", "cc", "go", "rs", "rb", "php", "swift", "html", "css", "scss", "less", "json",
        "xml", "yaml", "yml", "sql", "sh", "ps1", "bat", "cmd", "toml", "ini", "config", "csproj",
        "sln", "slnx", "props", "targets", "xaml", "razor", "vue", "svelte"
    ];

    private static readonly HashSet<string> ProgramExtensions =
    [
        "exe", "msi", "dll", "sys", "com", "appx", "msix", "app", "apk", "deb", "rpm", "dmg", "pkg"
    ];

    public static string GetCategory(string? extension)
    {
        var ext = Normalize(extension);
        if (ext.Length == 0)
        {
            return Other;
        }

        if (ImageExtensions.Contains(ext))
        {
            return Images;
        }

        if (VideoExtensions.Contains(ext))
        {
            return Video;
        }

        if (AudioExtensions.Contains(ext))
        {
            return Audio;
        }

        if (DocumentExtensions.Contains(ext))
        {
            return Documents;
        }

        if (ArchiveExtensions.Contains(ext))
        {
            return Archives;
        }

        if (CodeExtensions.Contains(ext))
        {
            return Code;
        }

        if (ProgramExtensions.Contains(ext))
        {
            return Programs;
        }

        return Other;
    }

    public static string GetCategoryForFile(string fileName) =>
        GetCategory(Path.GetExtension(fileName));

    public static string GetDisplayName(string? extension)
    {
        var ext = Normalize(extension);
        return ext.Length == 0 ? "Файл без расширения" : $"{ext.ToUpperInvariant()}-файл";
    }

    private static string Normalize(string? extension) =>
        (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
}
