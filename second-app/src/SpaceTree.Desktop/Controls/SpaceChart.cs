using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;
using SpaceTree.Core.Visualization;

namespace SpaceTree.Desktop.Controls;

/// <summary>Один WPF visual на диаграмму, без отдельных контролов на каждый блок.</summary>
public sealed class SpaceChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items),
        typeof(IReadOnlyList<SpaceSlice>), typeof(SpaceChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => { var c = (SpaceChart)d; c._boxes.Clear(); c._sectors = []; c._radius = 0; }));
    public IReadOnlyList<SpaceSlice>? Items { get => (IReadOnlyList<SpaceSlice>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public event EventHandler<FileSystemNode>? NodeInvoked;
    public event EventHandler<IReadOnlyList<SpaceSlice>>? RemainderInvoked;
    private readonly List<(Rect Bounds, SpaceSlice Slice)> _boxes = [];
    private IReadOnlyList<PieSector> _sectors = [];
    private Point _center;
    private double _radius;
    private static readonly Brush[] Colors = Enumerable.Range(0, 256).Select(CreateColor).ToArray();

    private static Brush CreateColor(int index)
    {
        var (r, g, b) = ChartPalette.At(index);
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b)); brush.Freeze(); return brush;
    }

    public SpaceChart()
    {
        ClipToBounds = true;
        Focusable = true;
        ToolTip = "";
        Cursor = Cursors.Arrow;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        _boxes.Clear(); _sectors = []; _radius = 0;
        var items = Items;
        if (items is null || items.Count == 0)
        {
            Write(dc, "Нет данных для диаграммы", new Point(24, 24), 14, Brushes.Gray);
            return;
        }
        if (ActualWidth < 50 || ActualHeight < 50) return;
        DrawDonut(dc, items);
    }

    internal static Brush ColorFor(int index) => index < Colors.Length ? Colors[index] : CreateColor(index);

    private void DrawDonut(DrawingContext dc, IReadOnlyList<SpaceSlice> items)
    {
        _radius = Math.Min(ActualHeight - 36, ActualWidth * .50 - 20) / 2;
        if (_radius < 10) return;
        _center = new Point(ActualWidth * .25, ActualHeight / 2);
        _sectors = SpaceLayout.Pie(items);
        for (var i = 0; i < _sectors.Count; i++)
        {
            var sector = _sectors[i];
            var start = sector.StartAngle;
            var end = start + sector.SweepAngle;
            var inner = _radius * .62;
            Geometry geo;
            if (sector.SweepAngle >= 359.999)
                geo = Geometry.Combine(new EllipseGeometry(_center, _radius, _radius),
                    new EllipseGeometry(_center, inner, inner), GeometryCombineMode.Exclude, null);
            else
            {
                var outline = new StreamGeometry();
                using (var ctx = outline.Open())
                {
                    ctx.BeginFigure(At(start, _radius), true, true);
                    ctx.ArcTo(At(end, _radius), new Size(_radius, _radius), 0, sector.SweepAngle > 180, SweepDirection.Clockwise, true, false);
                    ctx.LineTo(At(end, inner), true, false);
                    ctx.ArcTo(At(start, inner), new Size(inner, inner), 0, sector.SweepAngle > 180, SweepDirection.Counterclockwise, true, false);
                }
                outline.Freeze(); geo = outline;
            }
            dc.DrawGeometry(ColorFor(i), null, geo);
        }
        var total = items.Sum(i => i.Bytes);
        var label = Format(SizeFormatter.Format(total), 18, Brush("TextBrush", Brushes.Black));
        dc.DrawText(label, new Point(_center.X - label.Width / 2, _center.Y - label.Height / 2));
        var rowHeight = Math.Min(28, Math.Max(16, (ActualHeight - 12) / items.Count));
        var top = Math.Max(6, (ActualHeight - items.Count * rowHeight) / 2);
        var left = ActualWidth * .52;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var y = top + i * rowHeight;
            if (y + rowHeight > ActualHeight) break;
            var bounds = new Rect(left, y, Math.Max(0, ActualWidth - left - 12), rowHeight);
            _boxes.Add((bounds, item));
            dc.DrawRectangle(ColorFor(i), null, new Rect(left, y + 6, 12, 12));
            var pct = total > 0 ? item.Bytes * 100d / total : 0;
            var size = $"{SizeFormatter.Format(item.Bytes)} · {SizeFormatter.FormatPercent(pct)}";
            var sizeFt = Format(size, 11, Brush("SubtleTextBrush", Brushes.Gray));
            dc.DrawText(sizeFt, new Point(Math.Max(left + 18, ActualWidth - 14 - sizeFt.Width), y + 4));
            Write(dc, item.Name, new Point(left + 19, y + 4), 12, Brush("TextBrush", Brushes.Black),
                Math.Max(10, ActualWidth - left - 44 - sizeFt.Width));
        }
    }

    private Point At(double degrees, double radius)
    {
        var angle = (degrees - 90) * Math.PI / 180;
        return new(_center.X + Math.Cos(angle) * radius, _center.Y + Math.Sin(angle) * radius);
    }
    private FormattedText Format(string text, double size, Brush brush) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TryFindResource("UiFont") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    private void Write(DrawingContext dc, string text, Point p, double size, Brush brush, double? width = null)
    {
        var ft = Format(text, size, brush);
        if (width is > 0) { ft.MaxTextWidth = width.Value; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis; }
        dc.DrawText(ft, p);
    }
    private Brush Brush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private SpaceSlice? Hit(Point point)
    {
        foreach (var box in _boxes) if (box.Bounds.Contains(point)) return box.Slice;
        if (_radius <= 0) return null;
        var dx = point.X - _center.X; var dy = point.Y - _center.Y;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > _radius || dist < _radius * .62) return null;
        var angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 450) % 360;
        return _sectors.FirstOrDefault(s => angle >= s.StartAngle && angle < s.StartAngle + s.SweepAngle)?.Slice;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var item = Hit(e.GetPosition(this));
        Cursor = item?.Node is not null || item?.Members is not null ? Cursors.Hand : Cursors.Arrow;
        ToolTip = item is null ? null : $"{item.Name} · {SizeFormatter.Format(item.Bytes)}" + (item.Members is not null ? " · открыть" : "");
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        var item = Hit(e.GetPosition(this));
        if (item?.Members is { } members) { e.Handled = true; RemainderInvoked?.Invoke(this, members); }
        else if (item?.Node is { } node) { e.Handled = true; NodeInvoked?.Invoke(this, node); }
    }
}
