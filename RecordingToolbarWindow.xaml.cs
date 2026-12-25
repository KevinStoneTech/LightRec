using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LightRec;

public partial class RecordingToolbarWindow : Window
{
    public event Action PauseRequested;
    public event Action StopRequested;
    public event Action QuickPrintRequested;

    private readonly bool _excludeFromCapture;

    public RecordingToolbarWindow(bool excludeFromCapture, int? autoStopMinutes)
    {
        InitializeComponent();
        _excludeFromCapture = excludeFromCapture;

        if (autoStopMinutes.HasValue && autoStopMinutes.Value > 0)
        {
            AutoStopHint.Text = $"/ {autoStopMinutes.Value:00}:00";
            AutoStopHint.Visibility = Visibility.Visible;
        }

        SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (_excludeFromCapture)
                NativeMethods.SetWindowDisplayAffinity(hwnd, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        };

        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 16;
            Top = area.Bottom - ActualHeight - 16;
        };
    }

    public void UpdateTime(TimeSpan elapsed, bool isPaused)
    {
        TimerText.Text = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        RecDot.Fill = (Brush)FindResource(isPaused ? "AccentAmber" : "AccentRed");
        RecDot.Opacity = isPaused ? 1.0 : (RecDot.Opacity < 0.5 ? 1.0 : 0.35);
        PauseIcon.Data = (Geometry)FindResource(isPaused ? "IconPlay" : "IconPause");
    }

    public void SetProcessingState()
    {
        BtnPause.IsEnabled = false;
        BtnStop.IsEnabled = false;
        TimerText.Text = "Salvando...";
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void BtnPause_Click(object sender, RoutedEventArgs e) => PauseRequested?.Invoke();
    private void BtnStop_Click(object sender, RoutedEventArgs e) => StopRequested?.Invoke();
    private void BtnQuickPrint_Click(object sender, RoutedEventArgs e) => QuickPrintRequested?.Invoke();
}