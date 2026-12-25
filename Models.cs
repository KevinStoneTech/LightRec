namespace LightRec;

public enum CaptureMode
{
    FullScreen,
    Region
}

public enum AudioSourceMode
{
    None,
    SystemOnly,
    MicOnly,
    SystemAndMic
}

public enum CompressionProfile
{
    H264Balanced,      // Melhor equilíbrio: arquivo pequeno + compatibilidade universal
    H265UltraCompact,  // Menor tamanho possível (HEVC)
    H264HighQuality    // Nitidez máxima para textos pequenos
}

public readonly record struct CaptureRegion(int X, int Y, int Width, int Height)
{
    public bool IsValid => Width >= 16 && Height >= 16;

    // Codecs YUV420P exigem largura e altura pares
    public CaptureRegion EnsureEvenDimensions()
    {
        int w = Width % 2 == 0 ? Width : Width - 1;
        int h = Height % 2 == 0 ? Height : Height - 1;
        return new CaptureRegion(X, Y, Math.Max(16, w), Math.Max(16, h));
    }
}

public sealed class RecordingOptions
{
    public CaptureMode Mode { get; set; } = CaptureMode.FullScreen;
    public CaptureRegion? Region { get; set; }
    public AudioSourceMode AudioMode { get; set; } = AudioSourceMode.SystemOnly;
    public CompressionProfile Profile { get; set; } = CompressionProfile.H264Balanced;
    public int Fps { get; set; } = 24;
    public string OutputDirectory { get; set; } = string.Empty;
}

public sealed record RecordingResult(string FilePath, long SizeBytes, TimeSpan Duration);