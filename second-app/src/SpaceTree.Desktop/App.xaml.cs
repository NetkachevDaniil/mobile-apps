using System.Windows;
using SpaceTree.Desktop.Services;
using SpaceTree.Desktop.ViewModels;

namespace SpaceTree.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => { if (sender is Window w) DarkDialog.ApplyCaption(w); }));
        var vm = new MainViewModel();
        var window = new MainWindow(vm) { Icon = AppIconFactory.Create() };
        MainWindow = window;
        window.Show();
    }
}
