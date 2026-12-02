using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Controls;

/// <summary>
/// Переключатель «вкл/выкл». Нарисован вручную: так он выглядит одинаково
/// и в светлой, и в тёмной теме и не тянет за собой шаблоны Windows.
/// </summary>
public sealed class ToggleSwitch : FrameworkElement
{
    private bool _isChecked;

    /// <summary>Включён ли переключатель.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value)
            {
                return;
            }

            _isChecked = value;
            InvalidateVisual();
            Checked?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Значение изменилось.</summary>
    public event EventHandler? Checked;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(44, 24);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        Palette palette = Palette.Current;
        Rect track = new(0, 0, 44, 24);
        Color trackColor = _isChecked ? palette.Accent : palette.SurfaceActive;

        drawingContext.DrawRoundedRectangle(Palette.Brush(trackColor), null, track, 12, 12);

        double knobX = _isChecked ? 32 : 12;
        drawingContext.DrawEllipse(Palette.Brush(palette.Surface), null, new Point(knobX, 12), 9, 9);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        IsChecked = !IsChecked;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Cursor = Cursors.Hand;
    }
}
