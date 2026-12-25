using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace LightRec;

[DataContract]
public sealed class AppSettings
{
    [DataMember] public string OutputDirectory { get; set; }
    [DataMember] public int CompressionProfileIndex { get; set; } = 0;
    [DataMember] public int Fps { get; set; } = 24;
    [DataMember] public int AudioBitrateKbps { get; set; } = 96;

    // Opções de Mouse (estilo ApowerREC)
    [DataMember] public bool ShowCursor { get; set; } = true;
    [DataMember] public bool ShowMouseHighlight { get; set; } = false;
    [DataMember] public string MouseHighlightColor { get; set; } = "#D4AF37";
    [DataMember] public int MouseHighlightSize { get; set; } = 50;
    [DataMember] public bool ShowMouseClicks { get; set; } = true;
    [DataMember] public string LeftClickColor { get; set; } = "#F04848";
    [DataMember] public string RightClickColor { get; set; } = "#22C3E6";

    // Gravação e Print
    [DataMember] public bool HideToolbarFromCapture { get; set; } = true;
    [DataMember] public bool CountdownBeforeRecord { get; set; } = true;
    [DataMember] public bool MinimizeToTrayOnClose { get; set; } = false;
    [DataMember] public bool OpenFolderAfterRecord { get; set; } = false;
    [DataMember] public bool OpenPrintEditorAfterCapture { get; set; } = true;

    private static string SettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LightRec", "settings.json");

    public static AppSettings CreateDefault()
    {
        return new AppSettings
        {
            OutputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "LightRec"),
            CompressionProfileIndex = 0,
            Fps = 24,
            AudioBitrateKbps = 96,
            ShowCursor = true,
            ShowMouseHighlight = false,
            MouseHighlightColor = "#D4AF37",
            MouseHighlightSize = 50,
            ShowMouseClicks = true,
            LeftClickColor = "#F04848",
            RightClickColor = "#22C3E6",
            HideToolbarFromCapture = true,
            CountdownBeforeRecord = true,
            MinimizeToTrayOnClose = false,
            OpenFolderAfterRecord = false,
            OpenPrintEditorAfterCapture = true
        };
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                using var ms = new MemoryStream(Encoding.UTF8.GetBytes(json));
                var ser = new DataContractJsonSerializer(typeof(AppSettings));
                if (ser.ReadObject(ms) is AppSettings loaded)
                {
                    var def = CreateDefault();
                    if (string.IsNullOrWhiteSpace(loaded.OutputDirectory)) loaded.OutputDirectory = def.OutputDirectory;
                    if (string.IsNullOrWhiteSpace(loaded.MouseHighlightColor)) loaded.MouseHighlightColor = def.MouseHighlightColor;
                    if (string.IsNullOrWhiteSpace(loaded.LeftClickColor)) loaded.LeftClickColor = def.LeftClickColor;
                    if (string.IsNullOrWhiteSpace(loaded.RightClickColor)) loaded.RightClickColor = def.RightClickColor;
                    if (loaded.MouseHighlightSize < 24 || loaded.MouseHighlightSize > 100) loaded.MouseHighlightSize = def.MouseHighlightSize;
                    return loaded;
                }
            }
        }
        catch
        {
        }

        var fallback = CreateDefault();
        fallback.Save();
        return fallback;
    }

    public void Save()
    {
        try
        {
            string dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var ser = new DataContractJsonSerializer(typeof(AppSettings));
            using var ms = new MemoryStream();
            ser.WriteObject(ms, this);
            File.WriteAllText(SettingsFilePath, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
        }
        catch
        {
        }
    }
}