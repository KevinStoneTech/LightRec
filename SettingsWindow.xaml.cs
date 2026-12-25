using System.Windows;
using System.Windows.Input;
using WinForms = System.Windows.Forms;

namespace LightRec;

public partial class SettingsWindow : Window
{
    public AppSettings Settings { get; private set; }

    public SettingsWindow(AppSettings current)
    {
        InitializeComponent();
        Settings = new AppSettings
        {
            OutputDirectory = current.OutputDirectory,
            CompressionProfileIndex = current.CompressionProfileIndex,
            Fps = current.Fps,
            AudioBitrateKbps = current.AudioBitrateKbps,
            ShowCursor = current.ShowCursor,
            HideToolbarFromCapture = current.HideToolbarFromCapture,
            CountdownBeforeRecord = current.CountdownBeforeRecord,
            MinimizeToTrayOnClose = current.MinimizeToTrayOnClose,
            OpenFolderAfterRecord = current.OpenFolderAfterRecord
        };

        BindToUi();
    }

    private void BindToUi()
    {
        TxtOutputDir.Text = Settings.OutputDirectory;
        CmbCodec.SelectedIndex = Settings.CompressionProfileIndex;
        CmbFps.SelectedIndex = Settings.Fps switch
        {
            15 => 0,
            24 => 1,
            30 => 2,
            60 => 3,
            _ => 1
        };
        CmbAudioBitrate.SelectedIndex = Settings.AudioBitrateKbps switch
        {
            64 => 0,
            96 => 1,
            128 => 2,
            _ => 1
        };

        ChkShowCursor.IsChecked = Settings.ShowCursor;
        ChkHideToolbar.IsChecked = Settings.HideToolbarFromCapture;
        ChkCountdown.IsChecked = Settings.CountdownBeforeRecord;
        ChkOpenFolder.IsChecked = Settings.OpenFolderAfterRecord;
        ChkMinimizeToTray.IsChecked = Settings.MinimizeToTrayOnClose;
    }

    private void TabChanged(object sender, RoutedEventArgs e)
    {
        if (PanelSaida == null) return;
        PanelSaida.Visibility = TabSaida.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelMouse.Visibility = TabMouse.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelAtalhos.Visibility = TabAtalhos.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelGravacao.Visibility = TabGravacao.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BtnBrowseDir_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new WinForms.FolderBrowserDialog
        {
            Description = "Escolha a pasta para salvar gravações e prints",
            SelectedPath = TxtOutputDir.Text
        };

        if (dialog.ShowDialog() == WinForms.DialogResult.OK)
        {
            TxtOutputDir.Text = dialog.SelectedPath;
        }
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        Settings = AppSettings.CreateDefault();
        BindToUi();
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        Settings.OutputDirectory = TxtOutputDir.Text;
        Settings.CompressionProfileIndex = CmbCodec.SelectedIndex >= 0 ? CmbCodec.SelectedIndex : 0;
        Settings.Fps = CmbFps.SelectedIndex switch { 0 => 15, 1 => 24, 2 => 30, 3 => 60, _ => 24 };
        Settings.AudioBitrateKbps = CmbAudioBitrate.SelectedIndex switch { 0 => 64, 1 => 96, 2 => 128, _ => 96 };
        Settings.ShowCursor = ChkShowCursor.IsChecked == true;
        Settings.HideToolbarFromCapture = ChkHideToolbar.IsChecked == true;
        Settings.CountdownBeforeRecord = ChkCountdown.IsChecked == true;
        Settings.OpenFolderAfterRecord = ChkOpenFolder.IsChecked == true;
        Settings.MinimizeToTrayOnClose = ChkMinimizeToTray.IsChecked == true;

        Settings.Save();
        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}