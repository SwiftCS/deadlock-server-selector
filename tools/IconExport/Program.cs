using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;
using Path = System.IO.Path;

namespace IconExport;

/// <summary>
/// Writes src/UniversalServerSelector/app.ico, assets/logo.png and assets/banner.png from Logo.xaml.
/// Usage: dotnet run --project tools/IconExport -- &lt;repo root&gt;
/// </summary>
public static class Program
{
    private static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    [STAThread]
    public static int Main(string[] args)
    {
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        _ = new Application();
        var logo = (ResourceDictionary)Application.LoadComponent(new Uri("/IconExport;component/Logo.xaml", UriKind.Relative));
        var image = (ImageSource)logo["LogoImage"];

        var assets = Path.Combine(root, "assets");
        Directory.CreateDirectory(assets);

        // App icon: one PNG frame per size.
        var frames = IconSizes.Select(size => (size, png: Png(RenderLogo(image, size)))).ToList();
        WriteIco(Path.Combine(root, "src", "UniversalServerSelector", "app.ico"), frames);

        File.WriteAllBytes(Path.Combine(assets, "logo.png"), Png(RenderLogo(image, 512)));
        File.WriteAllBytes(Path.Combine(assets, "banner.png"), Png(Render(Banner(image), 1280, 400)));

        Console.WriteLine($"Wrote app.ico ({IconSizes.Length} sizes), assets/logo.png and assets/banner.png under {root}");
        return 0;
    }

    private static BitmapSource RenderLogo(ImageSource image, int size)
    {
        var img = new Image { Source = image, Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetEdgeMode(img, EdgeMode.Unspecified);
        return Render(img, size, size);
    }

    private static FrameworkElement Banner(ImageSource image)
    {
        var grid = new Grid { Width = 1280, Height = 400, Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0C, 0x0E)) };

        var glow = new Ellipse
        {
            Width = 520, Height = 520,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(-10, -60, 0, -60),
            Fill = new RadialGradientBrush(Color.FromArgb(0x55, 0xE3, 0xB0, 0x4B), Color.FromArgb(0x00, 0xE3, 0xB0, 0x4B)),
        };
        grid.Children.Add(glow);

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(130, 0, 0, 0) };
        row.Children.Add(new Image { Source = image, Width = 220, Height = 220 });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 0, 0, 0) };
        text.Children.Add(new TextBlock
        {
            Text = "U N I V E R S A L",
            FontFamily = new FontFamily("Bahnschrift SemiBold SemiCondensed, Segoe UI"),
            FontSize = 30,
            Margin = new Thickness(6, 0, 0, -6),
            Foreground = new SolidColorBrush(Color.FromRgb(0xE3, 0xB0, 0x4B)),
        });
        text.Children.Add(new TextBlock
        {
            Text = "SERVER SELECTOR",
            FontFamily = new FontFamily("Bahnschrift SemiBold SemiCondensed, Segoe UI"),
            FontSize = 92,
            Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xDC, 0xA6)),
        });
        text.Children.Add(new Border
        {
            Height = 3, Width = 520, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 10, 0, 16),
            Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(0xFF, 0xE3, 0xB0, 0x4B), 0),
                    new(Color.FromArgb(0x00, 0xE3, 0xB0, 0x4B), 1),
                }, 0),
        });
        text.Children.Add(new TextBlock
        {
            Text = "F O R   G A M E S   W I T H O U T   A   R E G I O N   S E L E C T",
            FontFamily = new FontFamily("Segoe UI Semibold"),
            FontSize = 20,
            Margin = new Thickness(4, 0, 0, 0),
            Foreground = new SolidColorBrush(Color.FromRgb(0x9B, 0xA1, 0xAA)),
        });
        row.Children.Add(text);
        grid.Children.Add(row);
        return grid;
    }

    private static BitmapSource Render(FrameworkElement element, int width, int height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(element);
        bmp.Freeze();
        return bmp;
    }

    private static byte[] Png(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Packs PNG frames into a .ico (PNG-compressed entries, supported since Windows Vista).</summary>
    private static void WriteIco(string path, List<(int size, byte[] png)> frames)
    {
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((short)0);            // reserved
        w.Write((short)1);            // type: icon
        w.Write((short)frames.Count);

        var offset = 6 + 16 * frames.Count;
        foreach (var (size, png) in frames)
        {
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0);         // palette
            w.Write((byte)0);         // reserved
            w.Write((short)1);        // colour planes
            w.Write((short)32);       // bits per pixel
            w.Write(png.Length);
            w.Write(offset);
            offset += png.Length;
        }
        foreach (var (_, png) in frames)
            w.Write(png);
    }
}
