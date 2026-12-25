using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LightRec;

public partial class RegionSelectorWindow : Window
{
    private System.Windows.Point _startPoint;
    private bool _isDragging;

    public CaptureRegion? SelectedRegion { get; private set; }

    public RegionSelectorWindow(string promptHint)
    {
        InitializeComponent();

        HintText.Text = $"{promptHint}  •  Pressione ESC para cancelar";

        // Cobre todos os monitores conectados (Virtual Screen)
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        Loaded += (_, _) => UpdateOverlayCutout(Rect.Empty);
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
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

    private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging)
            return;

        UpdateSelection(e.GetPosition(RootGrid));
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
            return;

        _isDragging = false;
        ReleaseMouseCapture();

        System.Windows.Point endPoint = e.GetPosition(RootGrid);
        Rect rect = BuildRect(_startPoint, endPoint);

        if (rect.Width < 16 || rect.Height < 16)
        {
            SelectedRegion = null;
            DialogResult = false;
            Close();
            return;
        }

        // PointToScreen converte automaticamente DIPs (WPF) para pixels físicos reais (DPI-aware)
        System.Windows.Point topLeftPx = PointToScreen(rect.TopLeft);
        System.Windows.Point bottomRightPx = PointToScreen(rect.BottomRight);

        int physX = (int)Math.Round(topLeftPx.X);
        int physY = (int)Math.Round(topLeftPx.Y);
        int physW = (int)Math.Round(bottomRightPx.X - topLeftPx.X);
        int physH = (int)Math.Round(bottomRightPx.Y - topLeftPx.Y);

        SelectedRegion = new CaptureRegion(physX, physY, physW, physH).EnsureEvenDimensions();
        DialogResult = true;
        Close();
    }

    private void UpdateSelection(System.Windows.Point currentPoint)
    {
        Rect rect = BuildRect(_startPoint, currentPoint);

        Canvas.SetLeft(SelectionBorder, rect.X);
        Canvas.SetTop(SelectionBorder, rect.Y);
        SelectionBorder.Width = rect.Width;
        SelectionBorder.Height = rect.Height;

        // Calcula dimensões físicas reais para exibir no badge
        System.Windows.Point tl = PointToScreen(rect.TopLeft);
        System.Windows.Point br = PointToScreen(rect.BottomRight);
        int physW = Math.Max(0, (int)Math.Round(br.X - tl.X));
        int physH = Math.Max(0, (int)Math.Round(br.Y - tl.Y));

        DimensionText.Text = $"{physW} × {physH} px";

        double badgeY = rect.Y >= 34 ? rect.Y - 32 : rect.Bottom + 8;
        Canvas.SetLeft(DimensionBadge, rect.X);
        Canvas.SetTop(DimensionBadge, badgeY);

        UpdateOverlayCutout(rect);
    }

    private void UpdateOverlayCutout(Rect cutout)
    {
        var fullGeometry = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        if (cutout.IsEmpty || cutout.Width <= 0 || cutout.Height <= 0)
        {
            DimOverlay.Data = fullGeometry;
            return;
        }

        var holeGeometry = new RectangleGeometry(cutout);
        DimOverlay.Data = new CombinedGeometry(GeometryCombineMode.Exclude, fullGeometry, holeGeometry);
    }

    private static Rect BuildRect(System.Windows.Point p1, System.Windows.Point p2)
    {
        double x = Math.Min(p1.X, p2.X);
        double y = Math.Min(p1.Y, p2.Y);
        double w = Math.Abs(p2.X - p1.X);
        double h = Math.Abs(p2.Y - p1.Y);
        return new Rect(x, y, w, h);
    }
}