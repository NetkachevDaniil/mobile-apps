using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;
using SpaceTree.Core.Visualization;

namespace SpaceTree.Desktop.Controls;

/// <summary>Единая карта без прокрутки. Мелкие участки объединены в подписанную виртуальную группу.</summary>
public sealed class TreemapView : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items),
        typeof(IReadOnlyList<SpaceSlice>), typeof(TreemapView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) =>
        {
            var c = (TreemapView)d; c._projection = null; c._layout = null; c._drawing = null; c.ClearHover();
        }));
    public IReadOnlyList<SpaceSlice>? Items { get => (IReadOnlyList<SpaceSlice>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public event EventHandler<FileSystemNode>? NodeInvoked;
    public event EventHandler<TreemapRemainder>? RemainderInvoked;
    private ReadableTreemap? _projection;
    private static readonly Brush RemainderBrush = CreateRemainderBrush();
    private TreemapLayout? _layout;
    private DrawingGroup? _drawing;
    private int _hovered = -1;
    private static readonly Pen HoverPen = CreateHoverPen();

    public TreemapView() { ClipToBounds = true; Focusable = true; }

    private static Brush CreateRemainderBrush()
    {
        var brush = new SolidColorBrush(Color.FromRgb(92, 111, 143));
        brush.Freeze(); return brush;
    }

    private static Pen CreateHoverPen() { var pen = new Pen(new SolidColorBrush(Color.FromRgb(22, 24, 31)), 2); pen.Freeze(); return pen; }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        if (_layout is null || Math.Abs(_layout.Width - ActualWidth) > .01 ||
            Math.Abs(_layout.Height - ActualHeight) > .01)
        {
            _projection = ReadableTreemap.Build(Items ?? Array.Empty<SpaceSlice>(), ActualWidth, ActualHeight);
            _layout = _projection.Layout;
            _drawing = null; ClearHover();
        }
        if (_layout.Tiles.Count == 0)
        {
            dc.DrawText(Format("Нет объектов в открытой области", 13,
                TryFindResource("SubtleTextBrush") as Brush ?? Brushes.Gray), new Point(20, 20));
            return;
        }
        if (_drawing is null) _drawing = CreateDrawing(_layout);
        dc.DrawDrawing(_drawing);
        if (_hovered >= 0 && _hovered < _layout.Tiles.Count)
        {
            var t = _layout.Tiles[_hovered];
            var r = Inset(t);
            if (r.Width >= 2 && r.Height >= 2) dc.DrawRectangle(null, HoverPen, r);
        }
    }

    private DrawingGroup CreateDrawing(TreemapLayout layout)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            for (var i = 0; i < layout.Tiles.Count; i++)
            {
                var t = layout.Tiles[i];
                var r = Inset(t);
                if (r.Width <= 0 || r.Height <= 0) continue;
                var isOther = ReferenceEquals(t.Slice, _projection?.Remainder?.Slice);
                var fill = isOther ? RemainderBrush : SpaceChart.ColorFor(i);
                dc.DrawRectangle(fill, null, r);
                var color = ((SolidColorBrush)fill).Color;
                DrawLabel(dc, t.Slice, r, Contrast(color), isOther ? _projection!.Remainder!.Members.Count : null);
            }
        }
        group.Freeze();
        return group;
    }

    private static Rect Inset(SpaceRectangle t)
    {
        var gap = Math.Min(1, Math.Min(t.Width, t.Height) * .045);
        return new Rect(t.X + gap, t.Y + gap, Math.Max(0, t.Width - 2 * gap), Math.Max(0, t.Height - 2 * gap));
    }

    private void DrawLabel(DrawingContext dc, SpaceSlice slice, Rect rect, Brush ink, int? memberCount)
    {
        if (rect.Width < 30 || rect.Height < 20) return;
        var width = Math.Max(10, rect.Width - 16);
        FormattedText Line(string text, double fontSize)
        {
            var line = Format(text, fontSize, ink);
            line.MaxTextWidth = width; line.MaxLineCount = 1;
            line.Trimming = TextTrimming.CharacterEllipsis; line.TextAlignment = TextAlignment.Center;
            return line;
        }
        var name = Line(slice.Name, 13);
        var size = Line(SizeFormatter.Format(slice.Bytes), 11);
        var count = memberCount is int n ? Line($"{n:N0} объектов", 11) : null;
        var total = name.Height + 3 + size.Height + (count is null ? 0 : count.Height + 2);
        // В обычном режиме геометрия гарантирует высоту обеих строк.
        // Крайнее физическое уменьшение окна не должно обрезать название.
        if (total + 4 > rect.Height && count is not null)
        { total -= count.Height + 2; count = null; }
        var showSize = total + 4 <= rect.Height;
        if (!showSize) total = name.Height;
        if (total + 2 > rect.Height) return;
        var left = rect.X + (rect.Width - width) / 2;
        var top = rect.Y + (rect.Height - total) / 2;
        dc.PushClip(new RectangleGeometry(rect));
        dc.DrawText(name, new Point(left, top));
        if (showSize)
        {
            dc.DrawText(size, new Point(left, top + name.Height + 3));
            if (count is not null) dc.DrawText(count, new Point(left, top + name.Height + 3 + size.Height + 2));
        }
        dc.Pop();
    }

    private static Brush Contrast(Color c)
    {
        static double Linear(byte v) { var a = v / 255d; return a <= .04045 ? a / 12.92 : Math.Pow((a + .055) / 1.055, 2.4); }
        var luminance = .2126 * Linear(c.R) + .7152 * Linear(c.G) + .0722 * Linear(c.B);
        return luminance >= .179 ? Brushes.Black : Brushes.White;
    }

    private FormattedText Format(string text, double size, Brush brush) =>
        new(text, CultureInfo.GetCultureInfo("ru-RU"), FlowDirection.LeftToRight,
            new Typeface(TryFindResource("UiFont") as FontFamily ?? new FontFamily("Segoe UI"),
                FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private int Hit(Point p) => _layout?.HitTest(p.X, p.Y) ?? -1;
    private void ClearHover() { _hovered = -1; Cursor = Cursors.Arrow; ToolTip = null; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = Hit(e.GetPosition(this));
        if (hit == _hovered) return;
        if (hit < 0 || _layout is null) ClearHover();
        else
        {
            _hovered = hit;
            var slice = _layout.Tiles[hit].Slice;
            var other = _projection?.Remainder;
            var isOther = ReferenceEquals(slice, other?.Slice);
            Cursor = isOther || slice.Node is not null ? Cursors.Hand : Cursors.Arrow;
            var pct = _layout.TotalBytes > 0 ? " · " + SizeFormatter.FormatPercent(slice.Bytes * 100d / _layout.TotalBytes) : "";
            ToolTip = $"{slice.Name}\n{SizeFormatter.Format(slice.Bytes)}{pct}" + (isOther ? $"\n{other!.Members.Count:N0} объектов · открыть" : "");
        }
        InvalidateVisual();
    }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); ClearHover(); InvalidateVisual(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e); Focus();
        var hit = Hit(e.GetPosition(this));
        if (hit < 0 || _layout is null) return;
        var slice = _layout.Tiles[hit].Slice;
        if (_projection?.Remainder is { } other && ReferenceEquals(slice, other.Slice))
        {
            e.Handled = true;
            RemainderInvoked?.Invoke(this, other);
        }
        else if (slice.Node is { } node)
        {
            e.Handled = true;
            NodeInvoked?.Invoke(this, node);
        }
    }
}
