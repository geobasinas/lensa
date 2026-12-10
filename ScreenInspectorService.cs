using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Lensa;

public static class ScreenInspectorService
{
    public static System.Windows.Media.Color SamplePixelColor(int physicalX, int physicalY)
    {
        using var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(physicalX, physicalY, 0, 0, new System.Drawing.Size(1, 1), CopyPixelOperation.SourceCopy);
        }

        var c = bmp.GetPixel(0, 0);
        return System.Windows.Media.Color.FromRgb(c.R, c.G, c.B);
    }

    /// <summary>
    /// Captures a small square region around (physicalX, physicalY) for the magnifier loupe,
    /// returning both the frozen BitmapSource and the center pixel color.
    /// </summary>
    public static (BitmapSource Image, System.Windows.Media.Color CenterColor) CaptureLoupe(int physicalX, int physicalY, int sampleSize = 33)
    {
        var half = sampleSize / 2;
        using var bmp = new Bitmap(sampleSize, sampleSize, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(physicalX - half, physicalY - half, 0, 0, new System.Drawing.Size(sampleSize, sampleSize), CopyPixelOperation.SourceCopy);
        }

        var center = bmp.GetPixel(half, half);
        var centerColor = System.Windows.Media.Color.FromRgb(center.R, center.G, center.B);

        var hBitmap = bmp.GetHbitmap();
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return (source, centerColor);
        }
        finally
        {
            NativeMethods.DeleteObject(hBitmap);
        }
    }
}
