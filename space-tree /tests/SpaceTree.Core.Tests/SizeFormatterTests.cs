using SpaceTree.Core.Formatting;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class SizeFormatterTests
{
    [Theory]
    [InlineData(0, "0 Б")]
    [InlineData(512, "512 Б")]
    [InlineData(1024, "1 КБ")]
    [InlineData(1024L * 1024, "1 МБ")]
    [InlineData(1024L * 1024 * 1024, "1 ГБ")]
    [InlineData(1024L * 1024 * 1024 * 1024, "1 ТБ")]
    public void Format_UsesExpectedUnits(long bytes, string expected)
    {
        Assert.Equal(expected, SizeFormatter.Format(bytes));
    }

    [Fact]
    public void Format_NegativeValue_ReturnsZero()
    {
        Assert.Equal("0 Б", SizeFormatter.Format(-5));
    }

    [Fact]
    public void Format_WithTotal_ContainsPercent()
    {
        var text = SizeFormatter.Format(50, 100);
        Assert.Contains("50 Б", text);
        Assert.Contains("50%", text);
    }

    [Fact]
    public void FromMegabytes_RoundTrips()
    {
        Assert.Equal(10L * 1024 * 1024, SizeFormatter.FromMegabytes(10));
    }
}
