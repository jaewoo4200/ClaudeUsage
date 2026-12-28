using System.Windows.Media;
using System.Windows.Media.Imaging;
using Image = System.Windows.Controls.Image;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The app icon as artwork, independent of theme and icon caches. Like the macOS icon it has a
/// clear margin, so the visible part is about four fifths of the element.
/// </summary>
public sealed class AppLogo : Image
{
    private static readonly Lazy<ImageSource> Artwork = new(LoadArtwork);

    public AppLogo()
    {
        Source = Artwork.Value;
        Stretch = Stretch.Uniform;
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    private static BitmapImage LoadArtwork()
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri("pack://application:,,,/ClaudeUsage.Windows;component/Assets/AppLogo.png");
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
