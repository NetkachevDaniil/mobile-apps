using System.Windows;
using System.Windows.Threading;

namespace TileMap.Desktop;

/// <summary>
/// Точка входа приложения. Здесь же ловятся необработанные ошибки,
/// чтобы вместо закрытия окна пользователь увидел сообщение.
/// </summary>
public partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherException;
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"Что-то пошло не так:\n{e.Exception.Message}",
            "TileMap",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

        // Окно остаётся открытым: одну ошибку не превращаем в потерю работы.
        e.Handled = true;
    }
}
