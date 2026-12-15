using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpaceTree.Desktop.Services;

/// <summary>
/// Рисует иконку приложения: скруглённый квадрат с деревом.
/// Совпадает с векторным исходником Assets/app.svg.
/// </summary>
public static class AppIconFactory
{
    public static ImageSource Create()
    {
        var visual = new DrawingVisual();

        using (var context = visual.RenderOpen())
        {
            var accent = new SolidColorBrush(RussiaPalette.Malachite);
            accent.Freeze();

            context.DrawRoundedRectangle(
                accent,
                null,
                new Rect(2, 2, 60, 60),
                16,
                16);

            var crown = new StreamGeometry();
            using (var geometry = crown.Open())
            {
                geometry.BeginFigure(new Point(32, 10), isFilled: true, isClosed: true);
                geometry.BezierTo(new Point(22, 10), new Point(14, 18), new Point(14, 28), isStroked: true, isSmoothJoin: true);
                geometry.BezierTo(new Point(14, 37), new Point(22, 43), new Point(27, 43), isStroked: true, isSmoothJoin: true);
                geometry.LineTo(new Point(27, 53), isStroked: true, isSmoothJoin: true);
                geometry.LineTo(new Point(37, 53), isStroked: true, isSmoothJoin: true);
                geometry.LineTo(new Point(37, 43), isStroked: true, isSmoothJoin: true);
                geometry.BezierTo(new Point(42, 43), new Point(50, 37), new Point(50, 28), isStroked: true, isSmoothJoin: true);
                geometry.BezierTo(new Point(50, 18), new Point(42, 10), new Point(32, 10), isStroked: true, isSmoothJoin: true);
            }

            crown.Freeze();
            context.DrawGeometry(Brushes.White, null, crown);
        }

        var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
