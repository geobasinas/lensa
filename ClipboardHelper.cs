using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace Lensa;

internal static class ClipboardHelper
{
    private const int MaxRetries = 4;
    private const int RetryDelayMs = 25;

    public static bool TrySetText(string text)
    {
        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }
        return false;
    }

    public static bool TrySetImage(BitmapSource image)
    {
        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetImage(image);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }
        return false;
    }
}
