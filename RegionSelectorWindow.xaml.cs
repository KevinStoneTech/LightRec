using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LightRec;

public partial class RegionSelectorWindow : Window
{
    private Point _startPoint;
    private bool _isDragging;

    public CaptureRegion? SelectedRegion { get; private set; }

    public RegionSelectorWindow(string promptHint)
    {
        InitializeComponent();

        HintText.Text = $"{promptHint}  •  Pressione ESC para cancelar";

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        Loaded += (_, _) => UpdateOverlayCutout(Rect.Empty);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            SelectedRegion = null;
            DialogResult = false;
            Close();
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(RootGrid);
        _isDragging = true;

        SelectionBorder.Visibility = Visibility.Visible;
        DimensionBadge.Visibility = Visibility.Visible;

        CaptureMouse();
        UpdateSelection(_startPoint);
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        UpdateSelection(e.GetPosition(RootGrid));
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ReleaseMouseCapture();

        Rect rect = BuildRect(_startPoint, e.GetPosition(RootGrid));
        if (rect.Width < 16 || rect.Height < 16)
        {
            SelectedRegion = null;
            DialogResult = false;
            Close();
            return;
        }

        Point tl = PointToScreen(rect.TopLeft);
        Point br = PointToScreen(rect.BottomRight);

        int physX = (int)Math.Round(tl.X);
        int physY = (int)Math.Round(tl.Y);
        int physW = (int)Math.Round(br.X - tl.X);
        int physH = (int)Math.Round(br.Y - tl.Y);

        SelectedRegion = new CaptureRegion(physX, physY, physW, physH).EnsureEvenDimensions();
        DialogResult = true;
        Close();
    }

    private void UpdateSelection(Point current)
    {
        Rect rect = BuildRect(_startPoint, current);

        Canvas.SetLeft(SelectionBorder, rect.X);
        Canvas.SetTop(SelectionBorder, rect.Y);
        SelectionBorder.Width = rect.Width;
        SelectionBorder.Height = rect.Height;

        Point tl = PointToScreen(rect.TopLeft);
        Point br = PointToScreen(rect.BottomRight);
        int physW = Math.Max(0, (int)Math.Round(br.X - tl.X));
        int physH = Math.Max(0, (int)Math.Round(br.Y - tl.Y));

        DimensionText.Text = $"{physW} × {physH}";

        double badgeY = rect.Y >= 34 ? rect.Y - 32 : rect.Bottom + 8;
        Canvas.SetLeft(DimensionBadge, rect.X);
        Canvas.SetTop(DimensionBadge, badgeY);

        UpdateOverlayCutout(rect);
    }

    private void UpdateOverlayCutout(Rect cutout)
    {
        var full = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        if (cutout.IsEmpty || cutout.Width <= 0 || cutout.Height <= 0)
        {
            DimOverlay.Data = full;
            return;
        }

        var hole = new RectangleGeometry(cutout);
        DimOverlay.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, hole);
    }

    private static Rect BuildRect(Point p1, Point p2)
    {
        return new Rect(
            Math.Min(p1.X, p2.X),
            Math.Min(p1.Y, p2.Y),
            Math.Abs(p2.X - p1.X),
            Math.Abs(p2.Y - p1.Y));
    }
}