using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace LightRec;

public static class ScreenshotService
{
    public static string CaptureAndSave(CaptureRegion region, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        int width = Math.Max(1, region.Width);
        int height = Math.Max(1, region.Height);

        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(region.X, region.Y, 0, 0, new System.Drawing.Size(width, height), CopyPixelOperation.SourceCopy);
        }

        string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string filePath = Path.Combine(outputDirectory, $"Print_{timestamp}.png");
        bitmap.Save(filePath, ImageFormat.Png);

        // Copia imediatamente para a Área de Transferência (Ctrl+V no Teams, WhatsApp, Email, etc.)
        CopyToClipboard(bitmap);

        return filePath;
    }

    private static void CopyToClipboard(Bitmap bitmap)
    {
        IntPtr hBitmap = bitmap.GetHbitmap();
        try
        {
            BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            source.Freeze();
            System.Windows.Clipboard.SetImage(source);
        }
        finally
        {
            DeleteObject(hBitmap);
        }
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);
}