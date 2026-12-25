using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LightRec;

public partial class MouseEffectsOverlayWindow : Window
{
    private readonly bool _showHighlight;
    private readonly bool _showClicks;
    private readonly double _highlightSize;
    private readonly Color _leftClickColor;
    private readonly Color _rightClickColor;

    private NativeMethods.LowLevelMouseProc _hookDelegate;
    private IntPtr _hookHandle = IntPtr.Zero;
    private bool _isActive = true;

    private int _latestX;
    private int _latestY;
    private int _moveQueued;

    public MouseEffectsOverlayWindow(AppSettings settings)
    {
        InitializeComponent();

        _showHighlight = settings.ShowMouseHighlight;
        _showClicks = settings.ShowMouseClicks;
        _highlightSize = Math.Max(24, Math.Min(100, settings.MouseHighlightSize));

        Color hlColor = ParseColor(settings.MouseHighlightColor, "#D4AF37");
        _leftClickColor = ParseColor(settings.LeftClickColor, "#F04848");
        _rightClickColor = ParseColor(settings.RightClickColor, "#22C3E6");

        HighlightCircle.Width = _highlightSize;
        HighlightCircle.Height = _highlightSize;
        HighlightCircle.Fill = new SolidColorBrush(Color.FromArgb(105, hlColor.R, hlColor.G, hlColor.B));

        // Cobre todos os monitores (Virtual Screen)
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            // Click-through sem WDA_EXCLUDEFROMCAPTURE para aparecer no video gravado
            NativeMethods.MakeWindowClickThrough(hwnd);
            InstallHook();
            PositionHighlightAtCurrentCursor();
        };

        Closed += (_, _) => UninstallHook();
    }

    public void SetActive(bool active)
    {
        _isActive = active;
        if (!active)
        {
            HighlightCircle.Visibility = Visibility.Collapsed;
        }
        else if (_showHighlight)
        {
            PositionHighlightAtCurrentCursor();
        }
    }

    private void PositionHighlightAtCurrentCursor()
    {
        if (!_showHighlight || !_isActive) return;

        if (NativeMethods.GetCursorPos(out NativeMethods.POINT pt))
        {
            MoveHighlight(pt.x, pt.y);
        }
    }

    private void InstallHook()
    {
        _hookDelegate = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr moduleHandle = NativeMethods.GetModuleHandle(curModule?.ModuleName);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _hookDelegate, moduleHandle, 0);
    }

    private void UninstallHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isActive)
        {
            int msg = wParam.ToInt32();

            if (msg == NativeMethods.WM_MOUSEMOVE && _showHighlight)
            {
                var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                Volatile.Write(ref _latestX, info.pt.x);
                Volatile.Write(ref _latestY, info.pt.y);

                if (Interlocked.Exchange(ref _moveQueued, 1) == 0)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
                    {
                        Interlocked.Exchange(ref _moveQueued, 0);
                        MoveHighlight(Volatile.Read(ref _latestX), Volatile.Read(ref _latestY));
                    }));
                }
            }
            else if ((msg == NativeMethods.WM_LBUTTONDOWN || msg == NativeMethods.WM_RBUTTONDOWN) && _showClicks)
            {
                var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                bool isLeft = (msg == NativeMethods.WM_LBUTTONDOWN);
                Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
                {
                    SpawnClickRipple(info.pt.x, info.pt.y, isLeft ? _leftClickColor : _rightClickColor);
                }));
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void MoveHighlight(int physX, int physY)
    {
        if (!IsLoaded || !_showHighlight || !_isActive) return;

        try
        {
            Point local = PointFromScreen(new Point(physX, physY));
            Canvas.SetLeft(HighlightCircle, local.X - (_highlightSize / 2.0));
            Canvas.SetTop(HighlightCircle, local.Y - (_highlightSize / 2.0));
            HighlightCircle.Visibility = Visibility.Visible;
        }
        catch { }
    }

    private void SpawnClickRipple(int physX, int physY, Color color)
    {
        if (!IsLoaded || !_isActive) return;

        try
        {
            Point local = PointFromScreen(new Point(physX, physY));
            const double ringSize = 44;

            var scale = new ScaleTransform(0.35, 0.35);
            var ring = new Ellipse
            {
                Width = ringSize,
                Height = ringSize,
                Stroke = new SolidColorBrush(color),
                Fill = new SolidColorBrush(Color.FromArgb(45, color.R, color.G, color.B)),
                StrokeThickness = 3.5,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = scale,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(ring, local.X - (ringSize / 2.0));
            Canvas.SetTop(ring, local.Y - (ringSize / 2.0));
            EffectsCanvas.Children.Add(ring);

            var duration = TimeSpan.FromMilliseconds(360);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            var animX = new DoubleAnimation(0.35, 1.35, duration) { EasingFunction = ease };
            var animY = new DoubleAnimation(0.35, 1.35, duration) { EasingFunction = ease };
            var animOp = new DoubleAnimation(0.95, 0.0, duration);

            animOp.Completed += (_, _) => EffectsCanvas.Children.Remove(ring);

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
            ring.BeginAnimation(OpacityProperty, animOp);
        }
        catch { }
    }

    private static Color ParseColor(string hex, string fallbackHex)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return (Color)ColorConverter.ConvertFromString(fallbackHex);
        }
    }
}