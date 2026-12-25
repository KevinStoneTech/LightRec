using System;

namespace LightRec;

public enum CaptureMode
{
    FullScreen,
    Region
}

public enum CompressionProfile
{
    H264Balanced = 0,     // Melhor equilíbrio: arquivo pequeno + compatível com tudo
    H265UltraCompact = 1, // Menor tamanho possível (HEVC)
    H264HighQuality = 2   // Nitidez máxima para textos e planilhas
}

public struct CaptureRegion
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public CaptureRegion(int x, int y, int width, int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public bool IsValid => Width >= 16 && Height >= 16;

    public CaptureRegion EnsureEvenDimensions()
    {
        int w = Width % 2 == 0 ? Width : Width - 1;
        int h = Height % 2 == 0 ? Height : Height - 1;
        return new CaptureRegion(X, Y, Math.Max(16, w), Math.Max(16, h));
    }
}

public sealed class MonitorInfo
{
    public int Index { get; set; }
    public string DisplayName { get; set; }
    public string DeviceName { get; set; }
    public CaptureRegion PhysicalBounds { get; set; }

    public override string ToString() => DisplayName;
}

public sealed class AudioDeviceItem
{
    public string Id { get; set; }
    public string Name { get; set; }

    public override string ToString() => Name;
}

public sealed class RecordingOptions
{
    public CaptureMode Mode { get; set; } = CaptureMode.FullScreen;
    public CaptureRegion TargetRegion { get; set; }
    public bool RecordSystemAudio { get; set; } = true;
    public string SystemDeviceId { get; set; }
    public bool RecordMicrophone { get; set; } = false;
    public string MicrophoneDeviceId { get; set; }
    public CompressionProfile Profile { get; set; } = CompressionProfile.H264Balanced;
    public int Fps { get; set; } = 24;
    public int AudioBitrateKbps { get; set; } = 96;
    public bool ShowCursor { get; set; } = true;
    public string OutputDirectory { get; set; }
}

public sealed class RecordingResult
{
    public string FilePath { get; set; }
    public long SizeBytes { get; set; }
    public TimeSpan Duration { get; set; }
}

public sealed class MediaFileItem
{
    public string FilePath { get; set; }
    public string FileName { get; set; }
    public string FileType { get; set; }
    public string SizeText { get; set; }
    public string DateText { get; set; }
}