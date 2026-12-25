using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace LightRec;

public partial class MainWindow : Window
{
    private const int HOTKEY_RECORD = 9001;
    private const int HOTKEY_PAUSE = 9002;
    private const int HOTKEY_PRINT_REGION = 9003;
    private const int HOTKEY_PRINT_FULL = 9004;

    private readonly RecordingEngine _engine = new RecordingEngine();
    private readonly DispatcherTimer _timer = new DispatcherTimer();
    private readonly DispatcherTimer _toastTimer = new DispatcherTimer();
    private readonly Stopwatch _stopwatch = new Stopwatch();

    private AppSettings _settings;
    private List<MonitorInfo> _monitors = new List<MonitorInfo>();
    private int _selectedMonitorIndex;
    private CaptureMode _captureMode = CaptureMode.FullScreen;
    private CaptureRegion? _selectedRegion;

    private RegionFrameWindow _regionFrame;
    private RecordingToolbarWindow _recordingToolbar;
    private MouseEffectsOverlayWindow _mouseOverlay;

    private WinForms.NotifyIcon _trayIcon;
    private Drawing.Icon _appTrayIcon;
    private HwndSource _hwndSource;
    private IntPtr _windowHandle;
    private bool _isProcessing;
    private bool _forceExit;

    private readonly int[] _autoStopOptions = { 0, 5, 10, 15, 30, 60 };
    private int _autoStopIndex;

    public MainWindow()
    {
        InitializeComponent();

        _settings = AppSettings.Load();
        Directory.CreateDirectory(_settings.OutputDirectory);

        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.Tick += Timer_Tick;

        _toastTimer.Interval = TimeSpan.FromSeconds(4.5);
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        LoadDevicesAndMonitors();
        ApplySettingsToMainUi();
        SetupTrayIcon();

        SourceInitialized += MainWindow_SourceInitialized;
    }

    private Drawing.Icon LoadApplicationIcon()
    {
        try
        {
            string exePath = Assembly.GetExecutingAssembly().Location;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (extracted != null) return extracted;
            }
        }
        catch { }

        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"));
            if (res?.Stream != null)
                return new Drawing.Icon(res.Stream);
        }
        catch { }

        return Drawing.SystemIcons.Application;
    }

    private void LoadDevicesAndMonitors()
    {
        _monitors = NativeMethods.GetMonitors();
        _selectedMonitorIndex = 0;
        UpdateMonitorCardLabel();

        CmbSpeakers.ItemsSource = AudioCaptureService.GetPlaybackDevices();
        CmbSpeakers.SelectedIndex = 0;

        CmbMic.ItemsSource = AudioCaptureService.GetCaptureDevices();
        CmbMic.SelectedIndex = 0;
    }

    private void ApplySettingsToMainUi()
    {
        CmbProfile.SelectedIndex = Math.Max(0, Math.Min(2, _settings.CompressionProfileIndex));
    }

    private void UpdateMonitorCardLabel()
    {
        if (_monitors.Count > 0)
            TxtDisplayLabel.Text = $"Exibição {_monitors[_selectedMonitorIndex].Index}";
    }

    private void MainWindow_SourceInitialized(object sender, EventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(_windowHandle);
        _hwndSource?.AddHook(WndProc);

        if (_settings.HideToolbarFromCapture)
            NativeMethods.SetWindowDisplayAffinity(_windowHandle, NativeMethods.WDA_EXCLUDEFROMCAPTURE);

        uint mods = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT;
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_RECORD, mods, (uint)WinForms.Keys.R);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PAUSE, mods, (uint)WinForms.Keys.P);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PRINT_REGION, mods, (uint)WinForms.Keys.S);
        NativeMethods.RegisterHotKey(_windowHandle, HOTKEY_PRINT_FULL, mods, (uint)WinForms.Keys.F);

        if (RecordingEngine.ResolveFfmpegPath() == null)
            ShowToast("FFmpeg não encontrado. Execute setup_ffmpeg.ps1 para habilitar gravação.", true);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            switch (wParam.ToInt32())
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
        menu.Items.Add("Abrir LightRec", null, (_, _) => Dispatcher.Invoke(RestoreFromTray));
        menu.Items.Add("Gravar / Parar (Ctrl+Shift+R)", null, (_, _) => Dispatcher.Invoke(() => _ = ToggleRecordingAsync()));
        menu.Items.Add("Print de Região (Ctrl+Shift+S)", null, (_, _) => Dispatcher.Invoke(CaptureRegionPrint));
        menu.Items.Add("Print Tela Cheia (Ctrl+Shift+F)", null, (_, _) => Dispatcher.Invoke(CaptureFullScreenPrint));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Abrir Pasta de Saída", null, (_, _) => OpenFolder(_settings.OutputDirectory));
        menu.Items.Add("Sair", null, (_, _) => Dispatcher.Invoke(() => { _forceExit = true; Close(); }));

        _appTrayIcon = LoadApplicationIcon();

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = _appTrayIcon,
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

    private void CardFullScreen_Click(object sender, MouseButtonEventArgs e)
    {
        if (_captureMode == CaptureMode.FullScreen && _monitors.Count > 1)
        {
            _selectedMonitorIndex = (_selectedMonitorIndex + 1) % _monitors.Count;
            UpdateMonitorCardLabel();
            var m = _monitors[_selectedMonitorIndex];
            ShowToast($"Monitor selecionado: {m.DisplayName}");
        }

        _captureMode = CaptureMode.FullScreen;
        CardFullScreen.BorderBrush = (Brush)FindResource("AccentCyan");
        CardRegion.BorderBrush = Brushes.Transparent;
        TxtRegionLabel.Text = "Personalizar";
        HideRegionFrame();
    }

    private void CardRegion_Click(object sender, MouseButtonEventArgs e)
    {
        HideRegionFrame();
        var selector = new RegionSelectorWindow("Arraste para selecionar a região de gravação");
        if (selector.ShowDialog() == true && selector.SelectedRegion.HasValue && selector.SelectedRegion.Value.IsValid)
        {
            _selectedRegion = selector.SelectedRegion.Value;
            _captureMode = CaptureMode.Region;

            CardRegion.BorderBrush = (Brush)FindResource("AccentCyan");
            CardFullScreen.BorderBrush = Brushes.Transparent;
            TxtRegionLabel.Text = $"{_selectedRegion.Value.Width} × {_selectedRegion.Value.Height}";

            ShowRegionFrame(_selectedRegion.Value);
            ShowToast($"Região definida: {_selectedRegion.Value.Width} × {_selectedRegion.Value.Height} px");
        }
    }

    private void CardPrint_Click(object sender, MouseButtonEventArgs e)
    {
        CaptureRegionPrint();
    }

    private void ShowRegionFrame(CaptureRegion region)
    {
        if (_regionFrame == null)
        {
            _regionFrame = new RegionFrameWindow();
            _regionFrame.Show();
        }
        _regionFrame.UpdateRegion(region);
    }

    private void HideRegionFrame()
    {
        if (_regionFrame != null)
        {
            _regionFrame.Close();
            _regionFrame = null;
        }
    }

    private void StartMouseEffectsIfEnabled()
    {
        StopMouseEffects();
        if (_settings.ShowMouseHighlight || _settings.ShowMouseClicks)
        {
            _mouseOverlay = new MouseEffectsOverlayWindow(_settings);
            _mouseOverlay.Show();
        }
    }

    private void StopMouseEffects()
    {
        if (_mouseOverlay != null)
        {
            _mouseOverlay.Close();
            _mouseOverlay = null;
        }
    }

    private void CmbProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settings != null && CmbProfile.SelectedIndex >= 0)
        {
            _settings.CompressionProfileIndex = CmbProfile.SelectedIndex;
            _settings.Save();
        }
    }

    private void BtnAutoStop_Click(object sender, RoutedEventArgs e)
    {
        _autoStopIndex = (_autoStopIndex + 1) % _autoStopOptions.Length;
        int min = _autoStopOptions[_autoStopIndex];
        TxtAutoStop.Text = min == 0 ? "Parada auto" : $"Parar: {min}m";
        ShowToast(min == 0
            ? "Parada automática desativada."
            : $"Parada automática definida para {min} minutos.");
    }

    private async void BtnRec_Click(object sender, RoutedEventArgs e)
    {
        await ToggleRecordingAsync();
    }

    private async Task ToggleRecordingAsync()
    {
        if (_isProcessing) return;

        if (!_engine.IsRecording)
        {
            _isProcessing = true;
            try
            {
                if (_settings.CountdownBeforeRecord && IsVisible)
                {
                    for (int i = 3; i >= 1; i--)
                    {
                        BtnRec.Content = i.ToString();
                        await Task.Delay(750);
                    }
                    BtnRec.Content = "REC";
                }

                CaptureRegion target = _captureMode == CaptureMode.Region && _selectedRegion.HasValue && _selectedRegion.Value.IsValid
                    ? _selectedRegion.Value
                    : _monitors[_selectedMonitorIndex].PhysicalBounds;

                var speaker = CmbSpeakers.SelectedItem as AudioDeviceItem;
                var mic = CmbMic.SelectedItem as AudioDeviceItem;

                var options = new RecordingOptions
                {
                    Mode = _captureMode,
                    TargetRegion = target,
                    RecordSystemAudio = ToggleSystemAudio.IsChecked == true,
                    SystemDeviceId = speaker?.Id,
                    RecordMicrophone = ToggleMic.IsChecked == true,
                    MicrophoneDeviceId = mic?.Id,
                    Profile = (CompressionProfile)_settings.CompressionProfileIndex,
                    Fps = _settings.Fps,
                    AudioBitrateKbps = _settings.AudioBitrateKbps,
                    ShowCursor = _settings.ShowCursor,
                    OutputDirectory = _settings.OutputDirectory
                };

                _engine.Start(options);
                _stopwatch.Restart();
                _timer.Start();

                Hide();
                StartMouseEffectsIfEnabled();

                int autoMin = _autoStopOptions[_autoStopIndex];
                _recordingToolbar = new RecordingToolbarWindow(_settings.HideToolbarFromCapture, autoMin > 0 ? autoMin : (int?)null);
                _recordingToolbar.PauseRequested += () => _ = TogglePauseAsync();
                _recordingToolbar.StopRequested += () => _ = ToggleRecordingAsync();
                _recordingToolbar.QuickPrintRequested += CaptureRegionPrint;
                _recordingToolbar.Show();
            }
            catch (Exception ex)
            {
                BtnRec.Content = "REC";
                StopMouseEffects();
                ShowToast(ex.Message, true);
            }
            finally
            {
                _isProcessing = false;
            }
        }
        else
        {
            _isProcessing = true;
            _timer.Stop();
            _stopwatch.Stop();
            StopMouseEffects();
            _recordingToolbar?.SetProcessingState();

            try
            {
                RecordingResult result = await _engine.StopAsync(_stopwatch.Elapsed);

                _recordingToolbar?.Close();
                _recordingToolbar = null;

                RestoreFromTray();
                RefreshRecentFiles();

                ShowToast($"Vídeo salvo ({FormatFileSize(result.SizeBytes)}): {Path.GetFileName(result.FilePath)}");

                if (_settings.OpenFolderAfterRecord)
                    OpenFolder(_settings.OutputDirectory);
            }
            catch (Exception ex)
            {
                _recordingToolbar?.Close();
                _recordingToolbar = null;
                RestoreFromTray();
                ShowToast($"Erro ao finalizar: {ex.Message}", true);
            }
            finally
            {
                _isProcessing = false;
            }
        }
    }

    private async Task TogglePauseAsync()
    {
        if (!_engine.IsRecording || _isProcessing) return;

        _isProcessing = true;
        try
        {
            if (!_engine.IsPaused)
            {
                _stopwatch.Stop();
                _mouseOverlay?.SetActive(false);
                await _engine.PauseAsync();
            }
            else
            {
                _engine.Resume();
                _stopwatch.Start();
                _mouseOverlay?.SetActive(true);
            }
            _recordingToolbar?.UpdateTime(_stopwatch.Elapsed, _engine.IsPaused);
        }
        catch (Exception ex)
        {
            ShowToast($"Erro ao pausar: {ex.Message}", true);
        }
        finally
        {
            _isProcessing = false;
        }
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        _recordingToolbar?.UpdateTime(_stopwatch.Elapsed, _engine.IsPaused);

        int autoMin = _autoStopOptions[_autoStopIndex];
        if (autoMin > 0 && !_engine.IsPaused && _stopwatch.Elapsed.TotalMinutes >= autoMin)
        {
            _ = ToggleRecordingAsync();
        }
    }

    private void CaptureRegionPrint()
    {
        bool wasFrameVisible = _regionFrame != null;
        if (wasFrameVisible) _regionFrame.Hide();

        var selector = new RegionSelectorWindow("Arraste para capturar o Print Screen");
        bool? ok = selector.ShowDialog();

        if (wasFrameVisible) _regionFrame?.Show();

        if (ok == true && selector.SelectedRegion.HasValue && selector.SelectedRegion.Value.IsValid)
        {
            CaptureRegion region = selector.SelectedRegion.Value;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                ProcessCapturedPrint(region);
            }));
        }
    }

    private void CaptureFullScreenPrint()
    {
        CaptureRegion full = _monitors[_selectedMonitorIndex].PhysicalBounds;
        ProcessCapturedPrint(full);
    }

    private void ProcessCapturedPrint(CaptureRegion region)
    {
        try
        {
            string printsDir = Path.Combine(_settings.OutputDirectory, "Prints");

            if (_settings.OpenPrintEditorAfterCapture && !_engine.IsRecording)
            {
                BitmapSource captured = ScreenshotService.CaptureToBitmapSource(region);
                var editor = new ScreenshotEditorWindow(captured, printsDir);
                if (editor.ShowDialog() == true)
                {
                    RefreshRecentFiles();
                    if (!string.IsNullOrEmpty(editor.SavedFilePath))
                        ShowToast($"Print editado salvo e copiado (Ctrl+V): {Path.GetFileName(editor.SavedFilePath)}");
                    else if (editor.CopiedToClipboard)
                        ShowToast("Print editado copiado para a Área de Transferência (Ctrl+V).");
                }
            }
            else
            {
                string file = ScreenshotService.CaptureAndSave(region, printsDir);
                RefreshRecentFiles();
                ShowToast($"Print salvo e copiado (Ctrl+V): {Path.GetFileName(file)}");
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Erro no Print: {ex.Message}", true);
        }
    }

    private void BtnPrintFull_Click(object sender, RoutedEventArgs e)
    {
        CaptureFullScreenPrint();
    }

    private void BtnToggleVideoList_Click(object sender, RoutedEventArgs e)
    {
        if (VideoListDrawer.Visibility == Visibility.Visible)
        {
            VideoListDrawer.Visibility = Visibility.Collapsed;
        }
        else
        {
            RefreshRecentFiles();
            VideoListDrawer.Visibility = Visibility.Visible;
        }
    }

    private void RefreshRecentFiles()
    {
        var items = new List<MediaFileItem>();
        try
        {
            var files = new List<FileInfo>();
            if (Directory.Exists(_settings.OutputDirectory))
                files.AddRange(new DirectoryInfo(_settings.OutputDirectory).GetFiles("*.mp4"));

            string printsDir = Path.Combine(_settings.OutputDirectory, "Prints");
            if (Directory.Exists(printsDir))
                files.AddRange(new DirectoryInfo(printsDir).GetFiles("*.png"));

            foreach (var f in files.OrderByDescending(x => x.LastWriteTime).Take(15))
            {
                items.Add(new MediaFileItem
                {
                    FilePath = f.FullName,
                    FileName = f.Name,
                    FileType = f.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "PNG" : "MP4",
                    SizeText = FormatFileSize(f.Length),
                    DateText = f.LastWriteTime.ToString("dd/MM/yyyy HH:mm")
                });
            }
        }
        catch { }

        LstRecentFiles.ItemsSource = items;
    }

    private void BtnPlayItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path && File.Exists(path))
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
    }

    private void BtnDeleteItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path && File.Exists(path))
        {
            try
            {
                File.Delete(path);
                RefreshRecentFiles();
            }
            catch (Exception ex)
            {
                ShowToast($"Não foi possível excluir: {ex.Message}", true);
            }
        }
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SettingsWindow(_settings) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _settings = dlg.Settings;
            Directory.CreateDirectory(_settings.OutputDirectory);
            ApplySettingsToMainUi();

            if (_windowHandle != IntPtr.Zero)
            {
                NativeMethods.SetWindowDisplayAffinity(
                    _windowHandle,
                    _settings.HideToolbarFromCapture ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);
            }

            ShowToast("Configurações salvas.");
        }
    }

    private void BtnOpenFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(_settings.OutputDirectory);

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _trayIcon?.ShowBalloonTip(1600, "LightRec em segundo plano", "Ctrl+Shift+R: Gravar | Ctrl+Shift+S: Print", WinForms.ToolTipIcon.Info);
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.MinimizeToTrayOnClose && !_forceExit)
        {
            BtnMinimize_Click(sender, e);
            return;
        }
        Close();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        string confirmMessage = _engine.IsRecording
            ? "Existe uma gravação em andamento. Deseja realmente encerrar a aplicação?"
            : "Encerrar aplicação?";

        MessageBoxImage icon = _engine.IsRecording ? MessageBoxImage.Warning : MessageBoxImage.Question;

        MessageBoxResult answer = IsVisible
            ? MessageBox.Show(this, confirmMessage, "LightRec", MessageBoxButton.YesNo, icon, MessageBoxResult.No)
            : MessageBox.Show(confirmMessage, "LightRec", MessageBoxButton.YesNo, icon, MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            _forceExit = false;
            e.Cancel = true;
            return;
        }

        _timer.Stop();
        _toastTimer.Stop();
        _stopwatch.Stop();

        StopMouseEffects();
        HideRegionFrame();
        _recordingToolbar?.Close();
        _recordingToolbar = null;

        if (_hwndSource != null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }

        if (_windowHandle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_RECORD);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PAUSE);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PRINT_REGION);
            NativeMethods.UnregisterHotKey(_windowHandle, HOTKEY_PRINT_FULL);
            _windowHandle = IntPtr.Zero;
        }

        _engine.Dispose();

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _appTrayIcon?.Dispose();
        _appTrayIcon = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Application.Current?.Shutdown();
    }

    private void ShowToast(string message, bool isError = false)
    {
        ToastText.Text = message;
        ToastBorder.BorderBrush = (Brush)FindResource(isError ? "AccentRed" : "AccentGreen");
        ToastBorder.Visibility = Visibility.Visible;

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{path}\"", UseShellExecute = true });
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