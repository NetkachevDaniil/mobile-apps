using System.Windows;
using SpaceTree.Core.Settings;
using SpaceTree.Desktop.Services;

namespace SpaceTree.Desktop;
public partial class SettingsWindow : Window
{
    public AppSettings Settings { get; }
    public SettingsWindow(AppSettings original)
    {
        Settings = original.Clone();
        InitializeComponent();
        HiddenBox.IsChecked = Settings.IncludeHidden;
        SystemBox.IsChecked = Settings.IncludeSystem;
        CacheBox.IsChecked = Settings.CacheEnabled;
        CachePathBox.Text = new SpaceTree.Core.Caching.IndexCache().DirectoryPath;
        UsedBox.IsChecked = Settings.ShowVolumeUsedShare;
        ParentBox.IsChecked = Settings.ShowParentShare;
        DateBox.IsChecked = Settings.ShowDate;
        CountBox.IsChecked = Settings.ShowCount;
        RecycleBox.IsChecked = Settings.UseRecycleBin;
        ConfirmBox.IsChecked = Settings.ConfirmDeletion;
    }
    private void OnClearCache(object sender, RoutedEventArgs e)
    {
        if (!DarkDialog.Show("Очистка кэша", "Удалить только сохранённые индексы SpaceTree? Пользовательские файлы не затрагиваются.", "Очистить", this)) return;
        try { new SpaceTree.Core.Caching.IndexCache().Clear(); DarkDialog.Show("Кэш очищен", "Сохранённые индексы удалены.", owner: this); }
        catch (Exception ex) { DarkDialog.Show("Не удалось очистить кэш", ex.Message, owner: this); }
    }
    private void OnSave(object sender, RoutedEventArgs e)
    {
        Settings.IncludeHidden = HiddenBox.IsChecked == true;
        Settings.IncludeSystem = SystemBox.IsChecked == true;
        Settings.CacheEnabled = CacheBox.IsChecked == true;
        Settings.ShowVolumeUsedShare = UsedBox.IsChecked == true;
        Settings.ShowParentShare = ParentBox.IsChecked == true;
        Settings.ShowDate = DateBox.IsChecked == true;
        Settings.ShowCount = CountBox.IsChecked == true;
        Settings.UseRecycleBin = RecycleBox.IsChecked == true;
        Settings.ConfirmDeletion = ConfirmBox.IsChecked == true;
        Settings.Normalize();
        DialogResult = true;
    }
}
