using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TileMap.Core.Settings;

namespace TileMap.Desktop.Services;

/// <summary>
/// Красит стандартную полосу заголовка окна Windows под цвет интерфейса.
/// Системную рамку не убираем: кнопки свернуть/развернуть/закрыть остаются
/// привычными, а окно продолжает нормально разворачиваться и тянуться.
/// </summary>
public static class WindowTheme
{
    private const int CaptionColorAttribute = 35;
    private const int TextColorAttribute = 36;

    /// <summary>Ставит цвет заголовка и подписей окна.</summary>
    public static void Apply(Window window, AppTheme theme)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        Color caption = theme == AppTheme.Dark
            ? Color.FromRgb(0x10, 0x12, 0x16)
            : Color.FromRgb(0xF3, 0xF2, 0xEF);

        Color text = theme == AppTheme.Dark
            ? Color.FromRgb(0xE9, 0xEA, 0xEC)
            : Color.FromRgb(0x1B, 0x1D, 0x21);

        int captionValue = ToColorRef(caption);
        int textValue = ToColorRef(text);

        // На старых версиях Windows атрибута нет — вызов просто ничего не сделает.
        DwmSetWindowAttribute(handle, CaptionColorAttribute, ref captionValue, sizeof(int));
        DwmSetWindowAttribute(handle, TextColorAttribute, ref textValue, sizeof(int));
    }

    /// <summary>Windows ждёт цвет в порядке BGR, а не RGB.</summary>
    private static int ToColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);

    [DllImport("dwmapi.dll", SetLastError = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
