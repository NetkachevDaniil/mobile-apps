using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace SpaceTree.Desktop.Services;

internal static class DarkDialog
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void ApplyCaption(Window window)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            int value = 1;
            if (DwmSetWindowAttribute(handle, 20, ref value, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref value, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    public static bool Show(string title, string message, string? action = null, Window? owner = null)
    {
        owner ??= Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
            ?? Application.Current.MainWindow;
        var window = new Window
        {
            Title = title, Owner = owner, ShowInTaskbar = false, Width = 560,
            MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height - 60),
            SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanResize,
            WindowStartupLocation = owner is not null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
        var grid = new Grid { Margin = new Thickness(18) };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var field = new TextBox
        {
            Text = message, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = Math.Max(220, SystemParameters.WorkArea.Height - 220)
        };
        grid.Children.Add(field);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 15, 0, 0) };
        Grid.SetRow(buttons, 1);
        var close = new Button { Content = action is null ? "Закрыть" : "Отмена", MinWidth = 94, IsCancel = true, IsDefault = true };
        buttons.Children.Add(close);
        if (action is not null)
        {
            var ok = new Button { Content = action, MinWidth = 115, Style = (Style)Application.Current.FindResource("AccentButton") };
            ok.Click += (_, _) => window.DialogResult = true;
            buttons.Children.Add(ok);
        }
        grid.Children.Add(buttons); window.Content = grid;
        window.Loaded += (_, _) => close.Focus();
        return window.ShowDialog() == true;
    }
}
