using System.Globalization;
using System.Windows;
using SpaceTree.Core.Settings;
using SpaceTree.Desktop.ViewModels;

namespace SpaceTree.Desktop;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();

        _settings = settings.Clone();
        _settings.Normalize();

        var depths = new List<NamedValue<int>>
        {
            new(1, "Быстро (1 уровень)"),
            new(2, "Обычно (2 уровня)"),
            new(4, "Глубже (4 уровня)"),
            new(8, "Подробно (8 уровней)"),
            new(32, "Полное дерево (32 уровня)")
        };

        if (depths.All(option => option.Value != _settings.ScanDepth))
        {
            depths.Add(new NamedValue<int>(_settings.ScanDepth, $"Пользовательская ({_settings.ScanDepth})"));
        }

        DepthCombo.ItemsSource = depths;
        DepthCombo.SelectedValue = _settings.ScanDepth;

        IncludeHiddenCheck.IsChecked = _settings.IncludeHidden;
        IncludeSystemCheck.IsChecked = _settings.IncludeSystem;
        RecycleBinCheck.IsChecked = _settings.UseRecycleBin;
        ConfirmDeletionCheck.IsChecked = _settings.ConfirmDeletion;
        RecentDaysBox.Text = _settings.RecentDays.ToString(CultureInfo.CurrentCulture);
    }

    public AppSettings Settings => _settings;

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(RecentDaysBox.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var days) ||
            days < 1)
        {
            MessageBox.Show(
                "Укажите период в днях целым числом больше нуля.",
                "SpaceTree",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RecentDaysBox.Focus();
            return;
        }

        _settings.Theme = "Light";
        _settings.AccentColor = "Green";
        _settings.BackgroundStyle = "Cool";
        _settings.ScanDepth = DepthCombo.SelectedValue is int depth ? depth : 2;
        _settings.IncludeHidden = IncludeHiddenCheck.IsChecked == true;
        _settings.IncludeSystem = IncludeSystemCheck.IsChecked == true;
        _settings.UseRecycleBin = RecycleBinCheck.IsChecked == true;
        _settings.ConfirmDeletion = ConfirmDeletionCheck.IsChecked == true;
        _settings.RecentDays = days;
        _settings.Normalize();

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
