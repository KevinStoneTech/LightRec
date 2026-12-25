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
    [DataMember] public bool ShowCursor { get; set; } = true;
    [DataMember] public bool HideToolbarFromCapture { get; set; } = true;
    [DataMember] public bool CountdownBeforeRecord { get; set; } = true;
    [DataMember] public bool MinimizeToTrayOnClose { get; set; } = false;
    [DataMember] public bool OpenFolderAfterRecord { get; set; } = false;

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
            HideToolbarFromCapture = true,
            CountdownBeforeRecord = true,
            MinimizeToTrayOnClose = false,
            OpenFolderAfterRecord = false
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
                    if (string.IsNullOrWhiteSpace(loaded.OutputDirectory))
                        loaded.OutputDirectory = CreateDefault().OutputDirectory;
                    return loaded;
                }
            }
        }
        catch
        {
        }

        var def = CreateDefault();
        def.Save();
        return def;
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