using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace LightRec;

public partial class RegionFrameWindow : Window
{
    private CaptureRegion _region;

    public RegionFrameWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.MakeWindowClickThrough(hwnd);
            NativeMethods.SetWindowDisplayAffinity(hwnd, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
            ApplyRegionBounds();
        };
    }

    public void UpdateRegion(CaptureRegion region)
    {
        _region = region;
        SizeBadgeText.Text = $"{region.Width} × {region.Height}";
        if (IsLoaded)
            ApplyRegionBounds();
    }

    private void ApplyRegionBounds()
    {
        if (!_region.IsValid) return;

        var source = PresentationSource.FromVisual(this);
        Matrix m = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

        Point tl = m.Transform(new Point(_region.X, _region.Y));
        Point br = m.Transform(new Point(_region.X + _region.Width, _region.Y + _region.Height));

        Left = tl.X;
        Top = tl.Y;
        Width = Math.Max(40, br.X - tl.X);
        Height = Math.Max(40, br.Y - tl.Y);
    }
}