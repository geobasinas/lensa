using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Lensa;

public static class ScreenCaptureService
{
    public static string SaveDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Lensa");

    /// <summary>
    /// Captures the specified physical screen bounds, copies to clipboard, and saves as a PNG.
    /// Returns the saved file path.
    /// </summary>
    public static string CaptureAndSave(Rectangle physicalBounds)
    {
        Directory.CreateDirectory(SaveDirectory);

        using var bitmap = new Bitmap(physicalBounds.Width, physicalBounds.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(
                physicalBounds.Left,
                physicalBounds.Top,
                0,
                0,
                physicalBounds.Size,
                CopyPixelOperation.SourceCopy);
        }

        // Copy to clipboard using WPF BitmapSource for reliable transparency/format handling
        var hBitmap = bitmap.GetHbitmap();
        try
        {
            var bitmapSource = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            bitmapSource.Freeze();
            ClipboardHelper.TrySetImage(bitmapSource);
        }
        finally
        {
            NativeMethods.DeleteObject(hBitmap);
        }

        var fileName = $"Lensa_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        var filePath = Path.Combine(SaveDirectory, fileName);
        bitmap.Save(filePath, ImageFormat.Png);

        return filePath;
    }
}
