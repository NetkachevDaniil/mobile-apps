using SpaceTree.Core.Navigation;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Scanning;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class AnalysisSelectionTests
{
    [Fact]
    public void Startup_HasNoTargetAndCannotAnalyzeOrUseResults()
    {
        var flow = new AnalysisSelection();
        Assert.Equal("", flow.Address);
        Assert.False(flow.CanAnalyze);
        Assert.False(flow.IsAnalyzing);
        Assert.False(flow.ResultsVisible);
        Assert.False(flow.CanReturnToResults);
        Assert.False(flow.TryBeginAnalysis(out _));
    }

    [Fact]
    public void ChoosingAndChangingTarget_NeverStartsAnalysis()
    {
        var flow = new AnalysisSelection();
        flow.SelectTarget("C:\\");
        Assert.True(flow.CanAnalyze);
        Assert.False(flow.IsAnalyzing);
        flow.SelectTarget("D:\\Samples");
        Assert.Equal("D:\\Samples", flow.Address);
        Assert.False(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
        Assert.True(flow.TryBeginAnalysis(out var chosen));
        Assert.Equal("D:\\Samples", chosen);
        Assert.True(flow.IsAnalyzing);
        Assert.False(flow.CanAnalyze);
        Assert.False(flow.ResultsVisible);
        flow.SelectTarget("E:\\");
        Assert.Equal(chosen, flow.Address);
        Assert.False(flow.TryBeginAnalysis(out _));
    }

    [Fact]
    public void ResultsBecomeAvailableOnlyAfterCompletion()
    {
        var flow = new AnalysisSelection();
        flow.SelectTarget("C:\\");
        Assert.True(flow.TryBeginAnalysis(out _));
        Assert.False(flow.ResultsVisible);
        flow.CompleteAnalysis("C:\\");
        Assert.True(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
        Assert.False(flow.IsSelecting);
        Assert.True(flow.CanAnalyze);
        Assert.Equal("C:\\", flow.ResultAddress);
    }

    [Fact]
    public void ExistingIndexNavigation_RequiresNoAnalysis()
    {
        var flow = new AnalysisSelection();
        flow.SelectTarget("C:\\");
        Assert.True(flow.TryBeginAnalysis(out _));
        flow.CompleteAnalysis("C:\\");
        flow.NavigateResults("C:\\Data");
        Assert.Equal("C:\\Data", flow.Address);
        Assert.Equal(flow.Address, flow.ResultAddress);
        Assert.True(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
    }

    [Fact]
    public void NewSelection_HidesOldResultsAndCanReturnWithoutAnalysis()
    {
        var flow = new AnalysisSelection();
        flow.PublishSnapshot("C:\\Data");
        flow.SelectTarget("D:\\");
        Assert.False(flow.ResultsVisible);
        Assert.True(flow.CanReturnToResults);
        Assert.Equal("C:\\Data", flow.ResultAddress);
        flow.NavigateResults("C:\\Other"); // navigation blocked during selection
        Assert.Equal("D:\\", flow.Address);
        Assert.True(flow.ReturnToResults());
        Assert.Equal("C:\\Data", flow.Address);
        Assert.True(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
    }

    [Fact]
    public void Cancellation_RetainsPendingTargetAndPriorResultWithoutPublishingNew()
    {
        var flow = new AnalysisSelection();
        flow.PublishSnapshot("C:\\");
        flow.SelectTarget("D:\\");
        Assert.True(flow.TryBeginAnalysis(out _));
        Assert.False(flow.CanReturnToResults);
        Assert.False(flow.ReturnToResults());
        flow.CancelAnalysis();
        Assert.False(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
        Assert.True(flow.CanAnalyze);
        Assert.Equal("D:\\", flow.Address);
        Assert.True(flow.ReturnToResults());
        Assert.Equal("C:\\", flow.Address);
        Assert.True(flow.ResultsVisible);
    }

    [Fact]
    public void FirstAnalysisCancellation_DoesNotProduceResults()
    {
        var flow = new AnalysisSelection();
        flow.SelectTarget("C:\\");
        Assert.True(flow.TryBeginAnalysis(out _));
        flow.CancelAnalysis();
        Assert.False(flow.ResultsVisible);
        Assert.False(flow.CanReturnToResults);
        Assert.True(flow.CanAnalyze);
        Assert.True(flow.TryBeginAnalysis(out _));
    }

    [Fact]
    public void ExplicitSnapshotLoad_IsSeparateFromScan()
    {
        var flow = new AnalysisSelection();
        flow.PublishSnapshot("C:\\");
        Assert.True(flow.ResultsVisible);
        Assert.False(flow.IsAnalyzing);
        Assert.Throws<InvalidOperationException>(() => flow.CompleteAnalysis("D:\\"));
        flow.SelectTarget("D:\\");
        Assert.True(flow.TryBeginAnalysis(out _));
        Assert.Throws<InvalidOperationException>(() => flow.PublishSnapshot("E:\\"));
        flow.CancelAnalysis();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void BlankTarget_CannotStart(string? value)
    {
        var flow = new AnalysisSelection();
        flow.SelectTarget(value);
        Assert.False(flow.CanAnalyze);
        Assert.False(flow.TryBeginAnalysis(out _));
    }

    [Fact]
    public async Task SelectionThenExplicitScanThenIndexedNavigation()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile(Path.Combine("folder", "data.txt"), 42);
        var flow = new AnalysisSelection();
        flow.SelectTarget(temp.RootPath);
        Assert.False(flow.ResultsVisible);
        Assert.True(flow.TryBeginAnalysis(out var chosen));
        var index = await FileIndex.ScanAsync(chosen, ScanOptions.Deep);
        flow.CompleteAnalysis(index.Root.FullPath);
        Assert.True(flow.ResultsVisible);
        await File.WriteAllBytesAsync(file, new byte[100]);
        var folder = temp.PathOf("folder");
        flow.NavigateResults(folder);
        Assert.False(flow.IsAnalyzing);
        Assert.Equal(42, index.Find(folder)!.Size); // view uses the same index, not another disk scan
    }
}
