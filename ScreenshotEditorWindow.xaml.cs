using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace LightRec;

public partial class ScreenshotEditorWindow : Window
{
    private enum EditorTool
    {
        Arrow,
        Rectangle,
        Ellipse,
        Pen,
        Text,
        Blur
    }

    private readonly BitmapSource _sourceBitmap;
    private readonly string _printsDirectory;
    private readonly int _imgWidth;
    private readonly int _imgHeight;
    private readonly Stack<UIElement> _undoStack = new Stack<UIElement>();

    private EditorTool _currentTool = EditorTool.Arrow;
    private Color _currentColor = (Color)ColorConverter.ConvertFromString("#F04848");
    private double _strokeThickness = 4.0;

    private bool _isDrawing;
    private Point _startPoint;
    private UIElement _activePreviewElement;
    private Polyline _activePolyline;
    private TextBox _activeTextBox;

    public string SavedFilePath { get; private set; }
    public bool CopiedToClipboard { get; private set; }

    public ScreenshotEditorWindow(BitmapSource capturedImage, string printsDirectory)
    {
        InitializeComponent();

        if (capturedImage == null)
            throw new ArgumentNullException(nameof(capturedImage));

        _sourceBitmap = capturedImage;
        _printsDirectory = printsDirectory;
        _imgWidth = capturedImage.PixelWidth;
        _imgHeight = capturedImage.PixelHeight;

        BaseImage.Source = _sourceBitmap;
        EditorSurface.Width = _imgWidth;
        EditorSurface.Height = _imgHeight;
        OverlayCanvas.Width = _imgWidth;
        OverlayCanvas.Height = _imgHeight;

        TxtImageDimensions.Text = $"{_imgWidth} × {_imgHeight} px";

        // Ajusta o tamanho inicial da janela de forma proporcional à área útil do monitor
        var workArea = SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(workArea.Width * 0.88, _imgWidth + 80));
        Height = Math.Max(MinHeight, Math.Min(workArea.Height * 0.88, _imgHeight + 165));
    }

    private void ToolRadio_Checked(object sender, RoutedEventArgs e)
    {
        // Evita acesso a controles ainda não instanciados durante o InitializeComponent()
        if (RbArrow == null || RbRect == null || RbEllipse == null ||
            RbPen == null || RbText == null || RbBlur == null || EditorSurface == null)
            return;

        CommitActiveTextBox();

        if (RbArrow.IsChecked == true) _currentTool = EditorTool.Arrow;
        else if (RbRect.IsChecked == true) _currentTool = EditorTool.Rectangle;
        else if (RbEllipse.IsChecked == true) _currentTool = EditorTool.Ellipse;
        else if (RbPen.IsChecked == true) _currentTool = EditorTool.Pen;
        else if (RbText.IsChecked == true) _currentTool = EditorTool.Text;
        else if (RbBlur.IsChecked == true) _currentTool = EditorTool.Blur;

        EditorSurface.Cursor = _currentTool == EditorTool.Text ? Cursors.IBeam : Cursors.Cross;
    }

    private void ColorSwatch_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string hex)
        {
            _currentColor = (Color)ColorConverter.ConvertFromString(hex);
            if (_activeTextBox != null)
                _activeTextBox.Foreground = new SolidColorBrush(_currentColor);
        }
    }

    private void CmbThickness_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbThickness == null) return;

        _strokeThickness = CmbThickness.SelectedIndex switch
        {
            0 => 2.5,
            2 => 7.0,
            _ => 4.0
        };
    }

    private void EditorSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Point pos = e.GetPosition(OverlayCanvas);

        if (_currentTool == EditorTool.Text)
        {
            CommitActiveTextBox();
            CreateInlineTextBox(pos);
            return;
        }

        CommitActiveTextBox();
        _startPoint = pos;
        _isDrawing = true;
        EditorSurface.CaptureMouse();

        var strokeBrush = new SolidColorBrush(_currentColor);

        switch (_currentTool)
        {
            case EditorTool.Arrow:
                var arrow = new Path
                {
                    Stroke = strokeBrush,
                    Fill = strokeBrush,
                    StrokeThickness = _strokeThickness,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                };
                _activePreviewElement = arrow;
                OverlayCanvas.Children.Add(arrow);
                break;

            case EditorTool.Rectangle:
                var rect = new Rectangle
                {
                    Stroke = strokeBrush,
                    StrokeThickness = _strokeThickness,
                    RadiusX = 2,
                    RadiusY = 2
                };
                Canvas.SetLeft(rect, pos.X);
                Canvas.SetTop(rect, pos.Y);
                _activePreviewElement = rect;
                OverlayCanvas.Children.Add(rect);
                break;

            case EditorTool.Ellipse:
                var ellipse = new Ellipse
                {
                    Stroke = strokeBrush,
                    StrokeThickness = _strokeThickness
                };
                Canvas.SetLeft(ellipse, pos.X);
                Canvas.SetTop(ellipse, pos.Y);
                _activePreviewElement = ellipse;
                OverlayCanvas.Children.Add(ellipse);
                break;

            case EditorTool.Pen:
                _activePolyline = new Polyline
                {
                    Stroke = strokeBrush,
                    StrokeThickness = _strokeThickness,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                };
                _activePolyline.Points.Add(pos);
                _activePreviewElement = _activePolyline;
                OverlayCanvas.Children.Add(_activePolyline);
                break;

            case EditorTool.Blur:
                var blurPreview = new Rectangle
                {
                    Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C3E6")),
                    Fill = new SolidColorBrush(Color.FromArgb(65, 34, 195, 230)),
                    StrokeThickness = 1.5,
                    StrokeDashArray = new DoubleCollection { 4, 2 }
                };
                Canvas.SetLeft(blurPreview, pos.X);
                Canvas.SetTop(blurPreview, pos.Y);
                _activePreviewElement = blurPreview;
                OverlayCanvas.Children.Add(blurPreview);
                break;
        }
    }

    private void EditorSurface_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDrawing || _activePreviewElement == null) return;

        Point current = ClampToCanvas(e.GetPosition(OverlayCanvas));

        switch (_currentTool)
        {
            case EditorTool.Arrow:
                if (_activePreviewElement is Path arrowPath)
                    arrowPath.Data = BuildArrowGeometry(_startPoint, current, _strokeThickness);
                break;

            case EditorTool.Rectangle:
            case EditorTool.Ellipse:
            case EditorTool.Blur:
                Rect r = BuildRect(_startPoint, current);
                Canvas.SetLeft(_activePreviewElement, r.X);
                Canvas.SetTop(_activePreviewElement, r.Y);
                if (_activePreviewElement is FrameworkElement fe)
                {
                    fe.Width = r.Width;
                    fe.Height = r.Height;
                }
                break;

            case EditorTool.Pen:
                _activePolyline?.Points.Add(current);
                break;
        }
    }

    private void EditorSurface_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing) return;

        _isDrawing = false;
        EditorSurface.ReleaseMouseCapture();

        Point end = ClampToCanvas(e.GetPosition(OverlayCanvas));

        if (_currentTool == EditorTool.Blur)
        {
            if (_activePreviewElement != null)
                OverlayCanvas.Children.Remove(_activePreviewElement);

            Rect r = BuildRect(_startPoint, end);
            if (r.Width >= 6 && r.Height >= 6)
            {
                int blockSize = CmbThickness.SelectedIndex switch { 0 => 8, 2 => 18, _ => 12 };
                Image mosaicPatch = CreatePixelatedPatch(_sourceBitmap, r, blockSize);
                if (mosaicPatch != null)
                {
                    OverlayCanvas.Children.Add(mosaicPatch);
                    _undoStack.Push(mosaicPatch);
                }
            }
        }
        else if (_activePreviewElement != null)
        {
            bool isTooSmall = _currentTool != EditorTool.Pen &&
                              Math.Abs(end.X - _startPoint.X) < 4 &&
                              Math.Abs(end.Y - _startPoint.Y) < 4;

            if (isTooSmall)
                OverlayCanvas.Children.Remove(_activePreviewElement);
            else
                _undoStack.Push(_activePreviewElement);
        }

        _activePreviewElement = null;
        _activePolyline = null;
    }

    private void CreateInlineTextBox(Point pos)
    {
        double fontSize = 14 + (_strokeThickness * 2.5);
        _activeTextBox = new TextBox
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(_currentColor),
            Background = new SolidColorBrush(Color.FromArgb(140, 20, 22, 26)),
            BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C3E6")),
            BorderThickness = new Thickness(1),
            CaretBrush = Brushes.White,
            Padding = new Thickness(5, 2, 5, 2),
            MinWidth = 90,
            AcceptsReturn = false
        };

        Canvas.SetLeft(_activeTextBox, Math.Max(0, Math.Min(_imgWidth - 100, pos.X)));
        Canvas.SetTop(_activeTextBox, Math.Max(0, Math.Min(_imgHeight - 36, pos.Y - 12)));

        _activeTextBox.KeyDown += (s, args) =>
        {
            if (args.Key == Key.Enter)
            {
                CommitActiveTextBox();
                args.Handled = true;
            }
            else if (args.Key == Key.Escape)
            {
                CancelActiveTextBox();
                args.Handled = true;
            }
        };

        OverlayCanvas.Children.Add(_activeTextBox);
        _activeTextBox.Focus();
    }

    private void CommitActiveTextBox()
    {
        if (_activeTextBox == null) return;

        string text = _activeTextBox.Text?.Trim();
        double left = Canvas.GetLeft(_activeTextBox);
        double top = Canvas.GetTop(_activeTextBox);
        double fontSize = _activeTextBox.FontSize;
        Brush fg = _activeTextBox.Foreground;

        OverlayCanvas.Children.Remove(_activeTextBox);
        _activeTextBox = null;

        if (string.IsNullOrEmpty(text)) return;

        var tb = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = fg,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 4,
                ShadowDepth = 1.5,
                Opacity = 0.9
            }
        };

        Canvas.SetLeft(tb, left + 4);
        Canvas.SetTop(tb, top + 2);
        OverlayCanvas.Children.Add(tb);
        _undoStack.Push(tb);
    }

    private void CancelActiveTextBox()
    {
        if (_activeTextBox == null) return;
        OverlayCanvas.Children.Remove(_activeTextBox);
        _activeTextBox = null;
    }

    private static Geometry BuildArrowGeometry(Point start, Point end, double thickness)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 2) return Geometry.Empty;

        double angle = Math.Atan2(dy, dx);
        double headLength = Math.Max(14, thickness * 4.2);
        double headAngle = Math.PI / 6.5;

        Point shaftEnd = new Point(
            end.X - (headLength * 0.65) * Math.Cos(angle),
            end.Y - (headLength * 0.65) * Math.Sin(angle));

        Point p1 = new Point(
            end.X - headLength * Math.Cos(angle - headAngle),
            end.Y - headLength * Math.Sin(angle - headAngle));

        Point p2 = new Point(
            end.X - headLength * Math.Cos(angle + headAngle),
            end.Y - headLength * Math.Sin(angle + headAngle));

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.LineTo(shaftEnd, true, false);

            ctx.BeginFigure(end, true, true);
            ctx.LineTo(p1, true, false);
            ctx.LineTo(p2, true, false);
        }

        geom.Freeze();
        return geom;
    }

    private static Image CreatePixelatedPatch(BitmapSource source, Rect rect, int blockSize)
    {
        int x = Math.Max(0, (int)Math.Floor(rect.X));
        int y = Math.Max(0, (int)Math.Floor(rect.Y));
        int w = Math.Min(source.PixelWidth - x, (int)Math.Ceiling(rect.Width));
        int h = Math.Min(source.PixelHeight - y, (int)Math.Ceiling(rect.Height));

        if (w <= 1 || h <= 1) return null;

        var cropped = new CroppedBitmap(source, new Int32Rect(x, y, w, h));
        var bgra = new FormatConvertedBitmap(cropped, PixelFormats.Bgra32, null, 0);

        int stride = w * 4;
        byte[] pixels = new byte[h * stride];
        bgra.CopyPixels(pixels, stride, 0);

        for (int by = 0; by < h; by += blockSize)
        {
            int yEnd = Math.Min(h, by + blockSize);
            for (int bx = 0; bx < w; bx += blockSize)
            {
                int xEnd = Math.Min(w, bx + blockSize);
                long sumB = 0, sumG = 0, sumR = 0, sumA = 0;
                int count = 0;

                for (int py = by; py < yEnd; py++)
                {
                    int rowOffset = py * stride;
                    for (int px = bx; px < xEnd; px++)
                    {
                        int idx = rowOffset + (px * 4);
                        sumB += pixels[idx];
                        sumG += pixels[idx + 1];
                        sumR += pixels[idx + 2];
                        sumA += pixels[idx + 3];
                        count++;
                    }
                }

                byte avgB = (byte)(sumB / count);
                byte avgG = (byte)(sumG / count);
                byte avgR = (byte)(sumR / count);
                byte avgA = (byte)(sumA / count);

                for (int py = by; py < yEnd; py++)
                {
                    int rowOffset = py * stride;
                    for (int px = bx; px < xEnd; px++)
                    {
                        int idx = rowOffset + (px * 4);
                        pixels[idx] = avgB;
                        pixels[idx + 1] = avgG;
                        pixels[idx + 2] = avgR;
                        pixels[idx + 3] = avgA;
                    }
                }
            }
        }

        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), pixels, stride, 0);
        wb.Freeze();

        var img = new Image
        {
            Source = wb,
            Width = w,
            Height = h,
            SnapsToDevicePixels = true
        };
        Canvas.SetLeft(img, x);
        Canvas.SetTop(img, y);
        return img;
    }

    private BitmapSource RenderFlattenedBitmap()
    {
        CommitActiveTextBox();
        EditorSurface.UpdateLayout();

        var rtb = new RenderTargetBitmap(_imgWidth, _imgHeight, 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var vb = new VisualBrush(EditorSurface) { Stretch = Stretch.Fill };
            dc.DrawRectangle(vb, null, new Rect(0, 0, _imgWidth, _imgHeight));
        }

        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private void BtnUndo_Click(object sender, RoutedEventArgs e) => UndoLast();

    private void UndoLast()
    {
        if (_activeTextBox != null)
        {
            CancelActiveTextBox();
            return;
        }

        if (_undoStack.Count > 0)
        {
            UIElement last = _undoStack.Pop();
            OverlayCanvas.Children.Remove(last);
        }
    }

    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        CancelActiveTextBox();
        OverlayCanvas.Children.Clear();
        _undoStack.Clear();
    }

    private void BtnCopyOnly_Click(object sender, RoutedEventArgs e)
    {
        BitmapSource finalImg = RenderFlattenedBitmap();
        ScreenshotService.CopyBitmapSourceToClipboard(finalImg);
        CopiedToClipboard = true;
        SavedFilePath = null;
        DialogResult = true;
        Close();
    }

    private void BtnSaveAndCopy_Click(object sender, RoutedEventArgs e)
    {
        BitmapSource finalImg = RenderFlattenedBitmap();
        SavedFilePath = ScreenshotService.SaveBitmapSource(finalImg, _printsDirectory);
        ScreenshotService.CopyBitmapSourceToClipboard(finalImg);
        CopiedToClipboard = true;
        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (_activeTextBox != null) return;

        if (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            UndoLast();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            BtnSaveAndCopy_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            BtnCancel_Click(sender, e);
            e.Handled = true;
        }
    }

    private Point ClampToCanvas(Point p)
    {
        return new Point(
            Math.Max(0, Math.Min(_imgWidth, p.X)),
            Math.Max(0, Math.Min(_imgHeight, p.Y)));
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