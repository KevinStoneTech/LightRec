using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace LightRec;

public partial class MainWindow : Window
{
    private const int HOTKEY_RECORD = 9001;
    private const int HOTKEY_PAUSE = 9002;
    private const int HOTKEY_PRINT_REGION = 9003;
    private const int HOTKEY_PRINT_FULL = 9004;

    private readonly RecordingEngine _engine = new();
    private readonly DispatcherTimer _timer = new();
    private readonly DispatcherTimer _toastTimer = new();
    private readonly Stopwatch _stopwatch = new();

    private CaptureMode _captureMode = CaptureMode.FullScreen;
    private CaptureRegion? _selectedRegion;

    private WinForms.NotifyIcon? _trayIcon;
    private HwndSource? _hwndSource;
    private IntPtr _windowHandle;
    private bool _isProcessing;

    private readonly string _outputRootDir;
    private readonly string _printsDir;

    public MainWindow()
    {
        InitializeComponent();

        _outputRootDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "LightRec");
        _printsDir = Path.Combine(_outputRootDir, "Prints");

        Directory.CreateDirectory(_outputRootDir);
        Directory.CreateDirectory(_printsDir);

        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.Tick += Timer_Tick;

        _toastTimer.Interval = TimeSpan.FromSeconds(4.5);
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        SetupTrayIcon();
        SourceInitialized += MainWindow_SourceInitialized;
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(_windowHandle);
        _hwndSource?.AddHook(WndProc);

        // Oculta a barra da captura por padrão
        ApplyCaptureExclusion(BtnHideFromCapture.IsChecked == true);

        // Registra atalhos globais (Ctrl + Shift + R / P / S / F)
        uint mods = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT;
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_RECORD, mods, (uint)WinForms.Keys.R);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PAUSE, mods, (uint)WinForms.Keys.P);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PRINT_REGION, mods, (uint)WinForms.Keys.S);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PRINT_FULL, mods, (uint)WinForms.Keys.F);

        // Verifica se o FFmpeg já está disponível
        if (RecordingEngine.ResolveFfmpegPath() == null)
        {
            ShowToast("FFmpeg não encontrado. Execute setup_ffmpeg.ps1 para habilitar gravação de vídeo.", isError: true);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            switch (id)
            {
                case HOTKEY_RECORD:
                    _ = ToggleRecordingAsync();
                    handled = true;
                    break;
                case HOTKEY_PAUSE:
                    _ = TogglePauseAsync();
                    handled = true;
                    break;
                case HOTKEY_PRINT_REGION:
                    CaptureRegionPrint();
                    handled = true;
                    break;
                case HOTKEY_PRINT_FULL:
                    CaptureFullScreenPrint();
                    handled = true;
                    break;
            }
        }

        return IntPtr.Zero;
    }

    private void SetupTrayIcon()
    {
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Mostrar Barra", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Iniciar / Parar Gravação (Ctrl+Shift+R)", null, (_, _) => Dispatcher.Invoke(() => _ = ToggleRecordingAsync()));
        menu.Items.Add("Print de Região (Ctrl+Shift+S)", null, (_, _) => Dispatcher.Invoke(CaptureRegionPrint));
        menu.Items.Add("Print Tela Cheia (Ctrl+Shift+F)", null, (_, _) => Dispatcher.Invoke(CaptureFullScreenPrint));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Abrir Pasta de Arquivos", null, (_, _) => OpenFolder(_outputRootDir));
        menu.Items.Add("Sair", null, (_, _) => Dispatcher.Invoke(Close));

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "LightRec - Gravador de Tela e Print",
            Visible = true,
            ContextMenuStrip = menu
        };

        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreFromTray);
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ApplyCaptureExclusion(bool exclude)
    {
        if (_windowHandle == IntPtr.Zero)
            return;

        NativeMethods.SetWindowDisplayAffinity(
            _windowHandle,
            exclude ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void BtnFullScreen_Click(object sender, RoutedEventArgs e)
    {
        _captureMode = CaptureMode.FullScreen;
        BtnFullScreen.IsChecked = true;
        BtnRegion.IsChecked = false;
        RegionBtnLabel.Text = "Região";
    }

    private void BtnRegion_Click(object sender, RoutedEventArgs e)
    {
        var selector = new RegionSelectorWindow("Arraste para definir a área de gravação");
        bool? ok = selector.ShowDialog();

        if (ok == true && selector.SelectedRegion is { IsValid: true } region)
        {
            _selectedRegion = region;
            _captureMode = CaptureMode.Region;
            BtnRegion.IsChecked = true;
            BtnFullScreen.IsChecked = false;
            RegionBtnLabel.Text = $"{region.Width}×{region.Height}";
            ShowToast($"Região definida: {region.Width}×{region.Height} px");
        }
        else
        {
            BtnRegion.IsChecked = _captureMode == CaptureMode.Region;
            BtnFullScreen.IsChecked = _captureMode == CaptureMode.FullScreen;
        }
    }

    private async void BtnRecord_Click(object sender, RoutedEventArgs e)
    {
        await ToggleRecordingAsync();
    }

    private async void BtnPause_Click(object sender, RoutedEventArgs e)
    {
        await TogglePauseAsync();
    }

    private async Task ToggleRecordingAsync()
    {
        if (_isProcessing)
            return;

        if (!_engine.IsRecording)
        {
            try
            {
                var options = new RecordingOptions
                {
                    Mode = _captureMode,
                    Region = _selectedRegion,
                    AudioMode = (AudioSourceMode)CmbAudio.SelectedIndex,
                    Profile = (CompressionProfile)CmbProfile.SelectedIndex,
                    Fps = GetSelectedFps(),
                    OutputDirectory = _outputRootDir
                };

                _engine.Start(options);
                _stopwatch.Restart();
                _timer.Start();

                UpdateRecordingUiState(isRecording: true, isPaused: false);
            }
            catch (Exception ex)
            {
                ShowToast(ex.Message, isError: true);
            }
        }
        else
        {
            _isProcessing = true;
            _timer.Stop();
            _stopwatch.Stop();
            StatusLabel.Text = "Finalizando...";
            BtnRecord.IsEnabled = false;
            BtnPause.IsEnabled = false;

            try
            {
                RecordingResult result = await _engine.StopAsync(_stopwatch.Elapsed);
                string sizeFormatted = FormatFileSize(result.SizeBytes);
                ShowToast($"Vídeo salvo ({sizeFormatted}): {Path.GetFileName(result.FilePath)}");
            }
            catch (Exception ex)
            {
                ShowToast($"Erro ao salvar vídeo: {ex.Message}", isError: true);
            }
            finally
            {
                _isProcessing = false;
                TimerText.Text = "00:00:00";
                UpdateRecordingUiState(isRecording: false, isPaused: false);
            }
        }
    }

    private async Task TogglePauseAsync()
    {
        if (!_engine.IsRecording || _isProcessing)
            return;

        _isProcessing = true;
        BtnPause.IsEnabled = false;

        try
        {
            if (!_engine.IsPaused)
            {
                _stopwatch.Stop();
                await _engine.PauseAsync();
                UpdateRecordingUiState(isRecording: true, isPaused: true);
            }
            else
            {
                _engine.Resume();
                _stopwatch.Start();
                UpdateRecordingUiState(isRecording: true, isPaused: false);
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Erro ao pausar/retomar: {ex.Message}", isError: true);
        }
        finally
        {
            _isProcessing = false;
            BtnPause.IsEnabled = _engine.IsRecording;
        }
    }

    private void UpdateRecordingUiState(bool isRecording, bool isPaused)
    {
        bool idle = !isRecording;

        BtnFullScreen.IsEnabled = idle;
        BtnRegion.IsEnabled = idle;
        CmbAudio.IsEnabled = idle;
        CmbProfile.IsEnabled = idle;
        CmbFps.IsEnabled = idle;
        BtnRecord.IsEnabled = true;
        BtnPause.IsEnabled = isRecording;

        // Atualiza texto e ícone do botão REC/STOP
        BtnRecord.ApplyTemplate();
        if (BtnRecord.Template.FindName("RecText", BtnRecord) is TextBlock recText)
            recText.Text = isRecording ? "PARAR" : "REC";

        if (BtnRecord.Template.FindName("RecIcon", BtnRecord) is System.Windows.Shapes.Path recIcon)
            recIcon.Data = (Geometry)FindResource(isRecording ? "IconStop" : "IconRecord");

        // Atualiza ícone Pausar/Retomar
        PauseIconPath.Data = (Geometry)FindResource(isPaused ? "IconPlay" : "IconPause");

        if (!isRecording)
        {
            StatusLabel.Text = "Pronto";
            LiveDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#475569"));
        }
        else if (isPaused)
        {
            StatusLabel.Text = "Pausado";
            LiveDot.Fill = (System.Windows.Media.Brush)FindResource("AccentAmber");
        }
        else
        {
            StatusLabel.Text = "Gravando";
            LiveDot.Fill = (System.Windows.Media.Brush)FindResource("AccentRed");
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        TimeSpan t = _stopwatch.Elapsed;
        TimerText.Text = $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";

        if (!_engine.IsPaused)
        {
            // Pisca sutilmente o indicador de gravação
            LiveDot.Opacity = LiveDot.Opacity < 0.5 ? 1.0 : 0.35;
        }
        else
        {
            LiveDot.Opacity = 1.0;
        }
    }

    private void BtnPrintRegion_Click(object sender, RoutedEventArgs e)
    {
        CaptureRegionPrint();
    }

    private void CaptureRegionPrint()
    {
        var selector = new RegionSelectorWindow("Arraste para capturar o Print Screen");
        bool? ok = selector.ShowDialog();

        if (ok == true && selector.SelectedRegion is { IsValid: true } region)
        {
            // Pequena pausa para garantir que a janela de seleção já fechou antes da captura
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                try
                {
                    string file = ScreenshotService.CaptureAndSave(region, _printsDir);
                    ShowToast($"Print salvo e copiado (Ctrl+V): {Path.GetFileName(file)}");
                }
                catch (Exception ex)
                {
                    ShowToast($"Erro no Print: {ex.Message}", isError: true);
                }
            });
        }
    }

    private void CaptureFullScreenPrint()
    {
        try
        {
            CaptureRegion full = NativeMethods.GetPrimaryScreenPhysicalRegion();
            string file = ScreenshotService.CaptureAndSave(full, _printsDir);
            ShowToast($"Print tela cheia salvo e copiado (Ctrl+V): {Path.GetFileName(file)}");
        }
        catch (Exception ex)
        {
            ShowToast($"Erro no Print: {ex.Message}", isError: true);
        }
    }

    private void BtnHideFromCapture_Click(object sender, RoutedEventArgs e)
    {
        bool hide = BtnHideFromCapture.IsChecked == true;
        ApplyCaptureExclusion(hide);
        ShowToast(hide
            ? "Barra oculta durante gravações e prints."
            : "Barra visível durante gravações e prints.");
    }

    private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(_outputRootDir);
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _trayIcon?.ShowBalloonTip(1800, "LightRec em segundo plano", "Use Ctrl+Shift+R para gravar ou Ctrl+Shift+S para print.", WinForms.ToolTipIcon.Info);
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_engine.IsRecording)
        {
            var confirm = System.Windows.MessageBox.Show(
                "Há uma gravação em andamento. Deseja realmente fechar e descartar?",
                "LightRec",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        if (_windowHandle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_RECORD);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PAUSE);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PRINT_REGION);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PRINT_FULL);
        }

        _engine.Dispose();

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
    }

    private int GetSelectedFps() => CmbFps.SelectedIndex switch
    {
        0 => 15,
        1 => 24,
        2 => 30,
        3 => 60,
        _ => 24
    };

    private void ShowToast(string message, bool isError = false)
    {
        ToastText.Text = message;
        ToastBorder.BorderBrush = (System.Windows.Media.Brush)FindResource(isError ? "AccentRed" : "AccentGreen");
        ToastBorder.Visibility = Visibility.Visible;

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }

    private static string FormatFileSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double size = bytes;
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return $"{size:0.##} {units[unit]}";
    }
}