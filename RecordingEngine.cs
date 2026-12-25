using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace LightRec;

public sealed class RecordingEngine : IDisposable
{
    private sealed class SegmentInfo
    {
        public string VideoPath { get; set; }
        public string SystemWavPath { get; set; }
        public string MicWavPath { get; set; }
    }

    private readonly AudioCaptureService _audioService = new AudioCaptureService();
    private readonly List<SegmentInfo> _segments = new List<SegmentInfo>();

    private Process _ffmpegProcess;
    private RecordingOptions _currentOptions;
    private string _sessionTempDir;
    private string _currentVideoSegmentPath;
    private int _segmentIndex;

    public bool IsRecording { get; private set; }
    public bool IsPaused { get; private set; }

    public static string ResolveFfmpegPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDir, "ffmpeg.exe"),
            Path.Combine(baseDir, "tools", "ffmpeg.exe"),
            Path.Combine(Environment.CurrentDirectory, "ffmpeg.exe"),
            Path.Combine(Environment.CurrentDirectory, "tools", "ffmpeg.exe")
        };

        foreach (string c in candidates)
        {
            if (File.Exists(c))
                return c;
        }

        string pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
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
            throw new InvalidOperationException("Já existe uma gravação ativa.");

        string ffmpegPath = ResolveFfmpegPath();
        if (ffmpegPath == null)
        {
            throw new FileNotFoundException(
                "ffmpeg.exe não encontrado. Execute setup_ffmpeg.ps1 ou copie ffmpeg.exe para a pasta do LightRec.");
        }

        Directory.CreateDirectory(options.OutputDirectory);

        _currentOptions = options;
        _segments.Clear();
        _segmentIndex = 0;

        _sessionTempDir = Path.Combine(Path.GetTempPath(), "LightRec_Tmp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_sessionTempDir);

        StartNewSegment(ffmpegPath);

        IsRecording = true;
        IsPaused = false;
    }

    public async Task PauseAsync()
    {
        if (!IsRecording || IsPaused) return;
        await StopCurrentSegmentAsync();
        IsPaused = true;
    }

    public void Resume()
    {
        if (!IsRecording || !IsPaused || _currentOptions == null) return;
        string ffmpegPath = ResolveFfmpegPath() ?? throw new FileNotFoundException("ffmpeg.exe não encontrado.");
        StartNewSegment(ffmpegPath);
        IsPaused = false;
    }

    public async Task<RecordingResult> StopAsync(TimeSpan recordedDuration)
    {
        if (!IsRecording || _currentOptions == null || _sessionTempDir == null)
            throw new InvalidOperationException("Nenhuma gravação ativa.");

        if (!IsPaused)
            await StopCurrentSegmentAsync();

        IsRecording = false;
        IsPaused = false;

        string ffmpegPath = ResolveFfmpegPath() ?? throw new FileNotFoundException("ffmpeg.exe não encontrado.");
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string tag = _currentOptions.Profile == CompressionProfile.H265UltraCompact ? "HEVC" : "MP4";
        string finalPath = Path.Combine(_currentOptions.OutputDirectory, $"Gravacao_{stamp}_{tag}.mp4");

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
        return new RecordingResult
        {
            FilePath = finalPath,
            SizeBytes = sizeBytes,
            Duration = recordedDuration
        };
    }

    private void StartNewSegment(string ffmpegPath)
    {
        _currentVideoSegmentPath = Path.Combine(_sessionTempDir, $"vid_{_segmentIndex}.mp4");

        CaptureRegion region = _currentOptions.TargetRegion.IsValid
            ? _currentOptions.TargetRegion.EnsureEvenDimensions()
            : NativeMethods.GetMonitors()[0].PhysicalBounds;

        int fps = Math.Max(10, Math.Min(60, _currentOptions.Fps));
        int gop = fps * 4;
        int drawMouse = _currentOptions.ShowCursor ? 1 : 0;

        string codecArgs = _currentOptions.Profile switch
        {
            CompressionProfile.H265UltraCompact =>
                $"-c:v libx265 -preset fast -crf 28 -tag:v hvc1 -pix_fmt yuv420p -g {gop} -x265-params log-level=error",
            CompressionProfile.H264HighQuality =>
                $"-c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -g {gop}",
            _ =>
                $"-c:v libx264 -preset fast -crf 24 -pix_fmt yuv420p -g {gop}"
        };

        string args =
            $"-y -hide_banner -loglevel error " +
            $"-f gdigrab -framerate {fps} -draw_mouse {drawMouse} " +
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
            ?? throw new InvalidOperationException("Não foi possível iniciar o FFmpeg.");

        _audioService.StartSegment(
            _currentOptions.RecordSystemAudio,
            _currentOptions.SystemDeviceId,
            _currentOptions.RecordMicrophone,
            _currentOptions.MicrophoneDeviceId,
            _sessionTempDir,
            _segmentIndex);

        _segmentIndex++;
    }

    private async Task StopCurrentSegmentAsync()
    {
        var (sysWav, micWav) = _audioService.StopSegment();

        if (_ffmpegProcess != null)
        {
            var proc = _ffmpegProcess;
            _ffmpegProcess = null;

            try
            {
                if (!proc.HasExited)
                {
                    await proc.StandardInput.WriteLineAsync("q");
                    await proc.StandardInput.FlushAsync();

                    bool exited = await Task.Run(() => proc.WaitForExit(8000));
                    if (!exited && !proc.HasExited)
                    {
                        proc.Kill();
                    }
                }
            }
            catch
            {
                try { if (!proc.HasExited) proc.Kill(); } catch { }
            }
            finally
            {
                proc.Dispose();
            }
        }

        if (!string.IsNullOrEmpty(_currentVideoSegmentPath) &&
            File.Exists(_currentVideoSegmentPath) &&
            new FileInfo(_currentVideoSegmentPath).Length > 0)
        {
            _segments.Add(new SegmentInfo
            {
                VideoPath = _currentVideoSegmentPath,
                SystemWavPath = sysWav,
                MicWavPath = micWav
            });
        }

        _currentVideoSegmentPath = null;
    }

    private async Task FinalizeOutputAsync(string ffmpegPath, string finalPath)
    {
        if (_segments.Count == 0 || _sessionTempDir == null)
            throw new InvalidOperationException("Nenhum dado de vídeo foi gravado.");

        int audioKbps = Math.Max(48, Math.Min(192, _currentOptions.AudioBitrateKbps));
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
                muxArgs =
                    $"-y -hide_banner -loglevel error " +
                    $"-i \"{seg.VideoPath}\" -i \"{seg.SystemWavPath}\" -i \"{seg.MicWavPath}\" " +
                    $"-filter_complex \"[1:a][2:a]amix=inputs=2:duration=longest:dropout_transition=2[aout]\" " +
                    $"-map 0:v:0 -map \"[aout]\" -c:v copy -c:a aac -b:a {audioKbps}k -ac 2 -shortest \"{muxedPath}\"";
            }
            else
            {
                string wav = hasSys ? seg.SystemWavPath : seg.MicWavPath;
                muxArgs =
                    $"-y -hide_banner -loglevel error " +
                    $"-i \"{seg.VideoPath}\" -i \"{wav}\" " +
                    $"-map 0:v:0 -map 1:a:0 -c:v copy -c:a aac -b:a {audioKbps}k -ac 2 -shortest \"{muxedPath}\"";
            }

            await RunFfmpegUtilityAsync(ffmpegPath, muxArgs);
            readySegments.Add(File.Exists(muxedPath) ? muxedPath : seg.VideoPath);
        }

        if (readySegments.Count == 1)
        {
            string fastStartArgs =
                $"-y -hide_banner -loglevel error -i \"{readySegments[0]}\" -c copy -movflags +faststart \"{finalPath}\"";
            await RunFfmpegUtilityAsync(ffmpegPath, fastStartArgs);
        }
        else
        {
            string listFile = Path.Combine(_sessionTempDir, "concat.txt");
            var sb = new StringBuilder();
            foreach (string file in readySegments)
            {
                string escaped = file.Replace("\\", "/").Replace("'", "'\\''");
                sb.AppendLine($"file '{escaped}'");
            }

            File.WriteAllText(listFile, sb.ToString(), new UTF8Encoding(false));

            string concatArgs =
                $"-y -hide_banner -loglevel error -f concat -safe 0 -i \"{listFile}\" -c copy -movflags +faststart \"{finalPath}\"";
            await RunFfmpegUtilityAsync(ffmpegPath, concatArgs);
        }
    }

    private static Task RunFfmpegUtilityAsync(string ffmpegPath, string arguments)
    {
        return Task.Run(() =>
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
                ?? throw new InvalidOperationException("Falha ao executar FFmpeg.");

            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
                throw new InvalidOperationException($"Erro do FFmpeg ao finalizar: {stderr}");
        });
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch { }
    }

    public void Dispose()
    {
        _audioService.Dispose();
        try
        {
            if (_ffmpegProcess != null && !_ffmpegProcess.HasExited)
                _ffmpegProcess.Kill();
        }
        catch { }
        _ffmpegProcess?.Dispose();
    }
}