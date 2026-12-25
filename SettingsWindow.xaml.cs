using System;
using System.Windows;
using System.Windows.Controls;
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
            ShowMouseHighlight = current.ShowMouseHighlight,
            MouseHighlightColor = current.MouseHighlightColor,
            MouseHighlightSize = current.MouseHighlightSize,
            ShowMouseClicks = current.ShowMouseClicks,
            LeftClickColor = current.LeftClickColor,
            RightClickColor = current.RightClickColor,
            HideToolbarFromCapture = current.HideToolbarFromCapture,
            CountdownBeforeRecord = current.CountdownBeforeRecord,
            MinimizeToTrayOnClose = current.MinimizeToTrayOnClose,
            OpenFolderAfterRecord = current.OpenFolderAfterRecord,
            OpenPrintEditorAfterCapture = current.OpenPrintEditorAfterCapture
        };

        BindToUi();
    }

    private void BindToUi()
    {
        TxtOutputDir.Text = Settings.OutputDirectory;
        CmbCodec.SelectedIndex = Settings.CompressionProfileIndex;
        CmbFps.SelectedIndex = Settings.Fps switch { 15 => 0, 24 => 1, 30 => 2, 60 => 3, _ => 1 };
        CmbAudioBitrate.SelectedIndex = Settings.AudioBitrateKbps switch { 64 => 0, 96 => 1, 128 => 2, _ => 1 };

        // Mouse
        ChkShowCursor.IsChecked = Settings.ShowCursor;
        ChkShowHighlight.IsChecked = Settings.ShowMouseHighlight;
        SldHighlightSize.Value = Math.Max(24, Math.Min(96, Settings.MouseHighlightSize));
        TxtHighlightSize.Text = $"{(int)SldHighlightSize.Value}px";
        SelectRadioByTag(Settings.MouseHighlightColor, HlYellow, HlCyan, HlRed, HlGreen, HlWhite);

        ChkShowClicks.IsChecked = Settings.ShowMouseClicks;
        SelectRadioByTag(Settings.LeftClickColor, LcRed, LcAmber, LcPink);
        SelectRadioByTag(Settings.RightClickColor, RcCyan, RcBlue, RcGreen);

        // Gravação e Print
        ChkHideToolbar.IsChecked = Settings.HideToolbarFromCapture;
        ChkCountdown.IsChecked = Settings.CountdownBeforeRecord;
        ChkPrintEditor.IsChecked = Settings.OpenPrintEditorAfterCapture;
        ChkOpenFolder.IsChecked = Settings.OpenFolderAfterRecord;
        ChkMinimizeToTray.IsChecked = Settings.MinimizeToTrayOnClose;
    }

    private static void SelectRadioByTag(string hex, params RadioButton[] buttons)
    {
        foreach (var rb in buttons)
        {
            if (rb.Tag is string tag && tag.Equals(hex, StringComparison.OrdinalIgnoreCase))
            {
                rb.IsChecked = true;
                return;
            }
        }
        if (buttons.Length > 0) buttons[0].IsChecked = true;
    }

    private static string GetSelectedTag(string fallback, params RadioButton[] buttons)
    {
        foreach (var rb in buttons)
        {
            if (rb.IsChecked == true && rb.Tag is string tag)
                return tag;
        }
        return fallback;
    }

    private void SldHighlightSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtHighlightSize != null)
            TxtHighlightSize.Text = $"{(int)e.NewValue}px";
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
        Settings.ShowMouseHighlight = ChkShowHighlight.IsChecked == true;
        Settings.MouseHighlightColor = GetSelectedTag("#D4AF37", HlYellow, HlCyan, HlRed, HlGreen, HlWhite);
        Settings.MouseHighlightSize = (int)SldHighlightSize.Value;
        Settings.ShowMouseClicks = ChkShowClicks.IsChecked == true;
        Settings.LeftClickColor = GetSelectedTag("#F04848", LcRed, LcAmber, LcPink);
        Settings.RightClickColor = GetSelectedTag("#22C3E6", RcCyan, RcBlue, RcGreen);

        Settings.HideToolbarFromCapture = ChkHideToolbar.IsChecked == true;
        Settings.CountdownBeforeRecord = ChkCountdown.IsChecked == true;
        Settings.OpenPrintEditorAfterCapture = ChkPrintEditor.IsChecked == true;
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