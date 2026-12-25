using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace LightRec;

public static class ScreenshotService
{
    public static BitmapSource CaptureToBitmapSource(CaptureRegion region)
    {
        int w = Math.Max(1, region.Width);
        int h = Math.Max(1, region.Height);

        using var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.CopyFromScreen(region.X, region.Y, 0, 0, new System.Drawing.Size(w, h), CopyPixelOperation.SourceCopy);
        }

        IntPtr hBitmap = bitmap.GetHbitmap();
        try
        {
            BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            source.Freeze();
            return source;
        }
        finally
        {
            DeleteObject(hBitmap);
        }
    }

    public static string SaveBitmapSource(BitmapSource source, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string filePath = Path.Combine(outputDirectory, $"Print_{stamp}.png");

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));

        using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
        {
            encoder.Save(fs);
        }

        return filePath;
    }

    public static void CopyBitmapSourceToClipboard(BitmapSource source)
    {
        Clipboard.SetImage(source);
    }

    public static string CaptureAndSave(CaptureRegion region, string outputDirectory)
    {
        BitmapSource source = CaptureToBitmapSource(region);
        string filePath = SaveBitmapSource(source, outputDirectory);
        CopyBitmapSourceToClipboard(source);
        return filePath;
    }

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);
}