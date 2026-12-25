using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace LightRec;

public sealed class RecordingEngine : IDisposable
{
    private sealed record SegmentInfo(string VideoPath, string? SystemWavPath, string? MicWavPath);

    private readonly AudioCaptureService _audioService = new();
    private readonly List<SegmentInfo> _segments = new();

    private Process? _ffmpegProcess;
    private RecordingOptions? _currentOptions;
    private string? _sessionTempDir;
    private string? _currentVideoSegmentPath;
    private int _segmentIndex;

    public bool IsRecording { get; private set; }
    public bool IsPaused { get; private set; }

    public static string? ResolveFfmpegPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDir, "ffmpeg.exe"),
            Path.Combine(baseDir, "tools", "ffmpeg.exe"),
            Path.Combine(Environment.CurrentDirectory, "ffmpeg.exe")
        };

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string full = Path.Combine(dir.Trim(), "ffmpeg.exe");
                if (File.Exists(full))
                    return full;
            }
        }

        return null;
    }

    public void Start(RecordingOptions options)
    {
        if (IsRecording)
            throw new InvalidOperationException("Já existe uma gravação em andamento.");

        string? ffmpegPath = ResolveFfmpegPath();
        if (ffmpegPath == null)
        {
            throw new FileNotFoundException(
                "ffmpeg.exe não encontrado. Execute o script setup_ffmpeg.ps1 ou coloque ffmpeg.exe na mesma pasta do LightRec.exe.");
        }

        Directory.CreateDirectory(options.OutputDirectory);

        _currentOptions = options;
        _segments.Clear();
        _segmentIndex = 0;

        _sessionTempDir = Path.Combine(Path.GetTempPath(), "LightRec_Sessions", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_sessionTempDir);

        StartNewSegment(ffmpegPath);

        IsRecording = true;
        IsPaused = false;
    }

    public async Task PauseAsync()
    {
        if (!IsRecording || IsPaused)
            return;

        await StopCurrentSegmentAsync();
        IsPaused = true;
    }

    public void Resume()
    {
        if (!IsRecording || !IsPaused || _currentOptions == null)
            return;

        string ffmpegPath = ResolveFfmpegPath()
            ?? throw new FileNotFoundException("ffmpeg.exe não encontrado.");

        StartNewSegment(ffmpegPath);
        IsPaused = false;
    }

    public async Task<RecordingResult> StopAsync(TimeSpan recordedDuration)
    {
        if (!IsRecording || _currentOptions == null || _sessionTempDir == null)
            throw new InvalidOperationException("Nenhuma gravação ativa.");

        if (!IsPaused)
        {
            await StopCurrentSegmentAsync();
        }

        IsRecording = false;
        IsPaused = false;

        string ffmpegPath = ResolveFfmpegPath()
            ?? throw new FileNotFoundException("ffmpeg.exe não encontrado.");

        string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string codecTag = _currentOptions.Profile == CompressionProfile.H265UltraCompact ? "HEVC" : "MP4";
        string finalPath = Path.Combine(_currentOptions.OutputDirectory, $"Gravacao_{timestamp}_{codecTag}.mp4");

        try
        {
            await FinalizeOutputAsync(ffmpegPath, finalPath);
        }
        finally
        {
            TryDeleteDirectory(_sessionTempDir);
            _sessionTempDir = null;
            _segments.Clear();
        }

        long sizeBytes = File.Exists(finalPath) ? new FileInfo(finalPath).Length : 0;
        return new RecordingResult(finalPath, sizeBytes, recordedDuration);
    }

    private void StartNewSegment(string ffmpegPath)
    {
        if (_currentOptions == null || _sessionTempDir == null)
            return;

        _currentVideoSegmentPath = Path.Combine(_sessionTempDir, $"vid_{_segmentIndex}.mp4");

        CaptureRegion region = _currentOptions.Mode == CaptureMode.Region && _currentOptions.Region is { IsValid: true } r
            ? r.EnsureEvenDimensions()
            : NativeMethods.GetPrimaryScreenPhysicalRegion();

        int fps = Math.Clamp(_currentOptions.Fps, 10, 60);
        int gop = fps * 4; // Keyframe a cada 4s: ótima compressão para telas corporativas

        string codecArgs = _currentOptions.Profile switch
        {
            CompressionProfile.H265UltraCompact =>
                $"-c:v libx265 -preset fast -crf 28 -tag:v hvc1 -pix_fmt yuv420p -g {gop} -x265-params log-level=error",
            CompressionProfile.H264HighQuality =>
                $"-c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -g {gop}",
            _ => // H264Balanced
                $"-c:v libx264 -preset fast -crf 24 -pix_fmt yuv420p -g {gop}"
        };

        // gdigrab funciona em qualquer Windows 10/11 (mesmo sem GPU dedicada ou via RDP)
        string args =
            $"-y -hide_banner -loglevel error " +
            $"-f gdigrab -framerate {fps} -draw_mouse 1 " +
            $"-offset_x {region.X} -offset_y {region.Y} -video_size {region.Width}x{region.Height} " +
            $"-i desktop " +
            $"-vf \"pad=ceil(iw/2)*2:ceil(ih/2)*2\" " +
            $"{codecArgs} " +
            $"\"{_currentVideoSegmentPath}\"";

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        _ffmpegProcess = Process.Start(psi)
            ?? throw new InvalidOperationException("Não foi possível iniciar o processo FFmpeg.");

        // Inicia o áudio sincronizado com o segmento de vídeo
        _audioService.StartSegment(_currentOptions.AudioMode, _sessionTempDir, _segmentIndex);
        _segmentIndex++;
    }

    private async Task StopCurrentSegmentAsync()
    {
        var (sysWav, micWav) = _audioService.StopSegment();

        if (_ffmpegProcess != null)
        {
            try
            {
                if (!_ffmpegProcess.HasExited)
                {
                    await _ffmpegProcess.StandardInput.WriteLineAsync("q");
                    await _ffmpegProcess.StandardInput.FlushAsync();

                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    try
                    {
                        await _ffmpegProcess.WaitForExitAsync(cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        _ffmpegProcess.Kill(true);
                    }
                }
            }
            catch
            {
                try { _ffmpegProcess.Kill(true); } catch { }
            }
            finally
            {
                _ffmpegProcess.Dispose();
                _ffmpegProcess = null;
            }
        }

        if (!string.IsNullOrEmpty(_currentVideoSegmentPath) &&
            File.Exists(_currentVideoSegmentPath) &&
            new FileInfo(_currentVideoSegmentPath).Length > 0)
        {
            _segments.Add(new SegmentInfo(_currentVideoSegmentPath, sysWav, micWav));
        }

        _currentVideoSegmentPath = null;
    }

    private async Task FinalizeOutputAsync(string ffmpegPath, string finalPath)
    {
        if (_segments.Count == 0 || _sessionTempDir == null)
            throw new InvalidOperationException("Nenhum dado de vídeo foi gravado.");

        var readySegments = new List<string>();

        for (int i = 0; i < _segments.Count; i++)
        {
            SegmentInfo seg = _segments[i];
            bool hasSys = !string.IsNullOrEmpty(seg.SystemWavPath);
            bool hasMic = !string.IsNullOrEmpty(seg.MicWavPath);

            if (!hasSys && !hasMic)
            {
                readySegments.Add(seg.VideoPath);
                continue;
            }

            string muxedPath = Path.Combine(_sessionTempDir, $"mux_{i}.mp4");
            string muxArgs;

            if (hasSys && hasMic)
            {
                // Mixa Áudio do Sistema + Microfone e comprime em AAC 96k (leve e nítido)
                muxArgs =
                    $"-y -hide_banner -loglevel error " +
                    $"-i \"{seg.VideoPath}\" -i \"{seg.SystemWavPath}\" -i \"{seg.MicWavPath}\" " +
                    $"-filter_complex \"[1:a][2:a]amix=inputs=2:duration=longest:dropout_transition=2[aout]\" " +
                    $"-map 0:v:0 -map \"[aout]\" -c:v copy -c:a aac -b:a 96k -ac 2 -shortest \"{muxedPath}\"";
            }
            else
            {
                string wavPath = hasSys ? seg.SystemWavPath! : seg.MicWavPath!;
                muxArgs =
                    $"-y -hide_banner -loglevel error " +
                    $"-i \"{seg.VideoPath}\" -i \"{wavPath}\" " +
                    $"-map 0:v:0 -map 1:a:0 -c:v copy -c:a aac -b:a 96k -ac 2 -shortest \"{muxedPath}\"";
            }

            await RunFfmpegUtilityAsync(ffmpegPath, muxArgs);
            readySegments.Add(File.Exists(muxedPath) ? muxedPath : seg.VideoPath);
        }

        if (readySegments.Count == 1)
        {
            // Aplica faststart (moov atom no início) para abertura instantânea no Teams/Navegador
            string fastStartArgs =
                $"-y -hide_banner -loglevel error -i \"{readySegments[0]}\" -c copy -movflags +faststart \"{finalPath}\"";

            await RunFfmpegUtilityAsync(ffmpegPath, fastStartArgs);
        }
        else
        {
            // Concatena múltiplos segmentos (quando houve Pausa/Retomada) sem recodificar
            string listFile = Path.Combine(_sessionTempDir, "concat_list.txt");
            var sb = new StringBuilder();
            foreach (string file in readySegments)
            {
                string escaped = file.Replace("\\", "/").Replace("'", "'\\''");
                sb.AppendLine($"file '{escaped}'");
            }

            await File.WriteAllTextAsync(listFile, sb.ToString(), new UTF8Encoding(false));

            string concatArgs =
                $"-y -hide_banner -loglevel error -f concat -safe 0 -i \"{listFile}\" -c copy -movflags +faststart \"{finalPath}\"";

            await RunFfmpegUtilityAsync(ffmpegPath, concatArgs);
        }
    }

    private static async Task RunFfmpegUtilityAsync(string ffmpegPath, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("Falha ao executar o FFmpeg para finalização.");

        string stderr = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException($"Erro no FFmpeg ao finalizar arquivo: {stderr}");
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Ignora arquivos temporários bloqueados
        }
    }

    public void Dispose()
    {
        _audioService.Dispose();
        try
        {
            if (_ffmpegProcess != null && !_ffmpegProcess.HasExited)
                _ffmpegProcess.Kill(true);
        }
        catch { }
        _ffmpegProcess?.Dispose();
    }
}