using System.Windows.Media.Imaging;

namespace MonoTranslator.App.Infrastructure;

public static class BrandAssets
{
    public static BitmapImage? LoadIcon()
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri("pack://application:,,,/Assets/icon.png", UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
