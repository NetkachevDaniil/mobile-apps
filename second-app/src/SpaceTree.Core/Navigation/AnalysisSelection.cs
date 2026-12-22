namespace SpaceTree.Core.Navigation;

/// <summary>Выбор области и публикация результатов разделены. Этот объект не выполняет I/O:
/// чтение диска разрешается только после отдельного вызова TryBeginAnalysis.</summary>
public sealed class AnalysisSelection
{
    public string Address { get; private set; } = "";
    public string? ResultAddress { get; private set; }
    public bool IsSelecting { get; private set; } = true;
    public bool IsAnalyzing { get; private set; }
    public bool HasTarget => !string.IsNullOrWhiteSpace(Address);
    public bool CanAnalyze => !IsAnalyzing && HasTarget;
    public bool ResultsVisible => !IsAnalyzing && !IsSelecting && ResultAddress is not null;
    public bool CanReturnToResults => !IsAnalyzing && IsSelecting && ResultAddress is not null;

    public void SelectTarget(string? address)
    {
        if (IsAnalyzing) return;
        Address = address ?? "";
        IsSelecting = true;
    }

    public bool TryBeginAnalysis(out string address)
    {
        address = Address;
        if (!CanAnalyze) return false;
        IsSelecting = true;
        IsAnalyzing = true;
        return true;
    }

    public void CompleteAnalysis(string address)
    {
        if (!IsAnalyzing) throw new InvalidOperationException("Анализ не запущен.");
        Publish(address);
    }

    public void CancelAnalysis()
    {
        if (!IsAnalyzing) return;
        IsAnalyzing = false;
        // Выбранный путь остаётся доступен для повторной попытки.
        // Предыдущий успешно опубликованный индекс можно вернуть отдельно.
        IsSelecting = true;
    }

    public void PublishSnapshot(string address)
    {
        if (IsAnalyzing) throw new InvalidOperationException("Сначала завершите анализ.");
        Publish(address);
    }

    public void NavigateResults(string address)
    {
        if (!ResultsVisible) return;
        Publish(address);
    }

    public bool ReturnToResults()
    {
        if (!CanReturnToResults) return false;
        Publish(ResultAddress!);
        return true;
    }

    private void Publish(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("Путь результата не задан.", nameof(address));
        Address = address;
        ResultAddress = address;
        IsSelecting = false;
        IsAnalyzing = false;
    }
}
