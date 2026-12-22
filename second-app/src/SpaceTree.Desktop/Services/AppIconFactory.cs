using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpaceTree.Desktop.Services;
public static class AppIconFactory
{
    public static ImageSource Create() =>
        BitmapFrame.Create(new Uri("pack://application:,,,/SpaceTree;component/Assets/app.ico"));
}
