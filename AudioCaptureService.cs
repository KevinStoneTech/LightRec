using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LightRec;

public sealed class AudioCaptureService : IDisposable
{
    private WasapiLoopbackCapture? _systemCapture;
    private WaveFileWriter? _systemWriter;
    private WasapiOut? _silenceKeepAlive;

    private WaveInEvent? _micCapture;
    private WaveFileWriter? _micWriter;

    private readonly object _syncLock = new();

    public string? CurrentSystemWavPath { get; private set; }
    public string? CurrentMicWavPath { get; private set; }

    public void StartSegment(AudioSourceMode mode, string tempDirectory, int segmentIndex)
    {
        StopSegment();

        if (mode == AudioSourceMode.None)
            return;

        if (mode is AudioSourceMode.SystemOnly or AudioSourceMode.SystemAndMic)
        {
            StartSystemLoopback(Path.Combine(tempDirectory, $"sys_{segmentIndex}.wav"));
        }

        if (mode is AudioSourceMode.MicOnly or AudioSourceMode.SystemAndMic)
        {
            StartMicrophone(Path.Combine(tempDirectory, $"mic_{segmentIndex}.wav"));
        }
    }

    private void StartSystemLoopback(string outputPath)
    {
        try
        {
            // Mantém o clock do WASAPI ativo mesmo quando não há áudio tocando no Windows
            try
            {
                _silenceKeepAlive = new WasapiOut(AudioClientShareMode.Shared, 100);
                _silenceKeepAlive.Init(new SilenceProvider(new WaveFormat(48000, 16, 2)));
                _silenceKeepAlive.Play();
            }
            catch
            {
                _silenceKeepAlive?.Dispose();
                _silenceKeepAlive = null;
            }

            _systemCapture = new WasapiLoopbackCapture();
            _systemWriter = new WaveFileWriter(outputPath, _systemCapture.WaveFormat);
            CurrentSystemWavPath = outputPath;

            _systemCapture.DataAvailable += (_, e) =>
            {
                lock (_syncLock)
                {
                    if (_systemWriter != null && e.BytesRecorded > 0)
                    {
                        _systemWriter.Write(e.Buffer, 0, e.BytesRecorded);
                    }
                }
            };

            _systemCapture.StartRecording();
        }
        catch
        {
            CleanupSystem();
        }
    }

    private void StartMicrophone(string outputPath)
    {
        try
        {
            if (WaveInEvent.DeviceCount == 0)
                return;

            _micCapture = new WaveInEvent
            {
                WaveFormat = new WaveFormat(48000, 16, 1),
                BufferMilliseconds = 50
            };

            _micWriter = new WaveFileWriter(outputPath, _micCapture.WaveFormat);
            CurrentMicWavPath = outputPath;

            _micCapture.DataAvailable += (_, e) =>
            {
                lock (_syncLock)
                {
                    if (_micWriter != null && e.BytesRecorded > 0)
                    {
                        _micWriter.Write(e.Buffer, 0, e.BytesRecorded);
                    }
                }
            };

            _micCapture.StartRecording();
        }
        catch
        {
            CleanupMic();
        }
    }

    public (string? SystemWav, string? MicWav) StopSegment()
    {
        string? sysPath = CurrentSystemWavPath;
        string? micPath = CurrentMicWavPath;

        CleanupSystem();
        CleanupMic();

        if (!IsValidWav(sysPath)) sysPath = null;
        if (!IsValidWav(micPath)) micPath = null;

        return (sysPath, micPath);
    }

    private static bool IsValidWav(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return false;

        return new FileInfo(path).Length > 64;
    }

    private void CleanupSystem()
    {
        try { _systemCapture?.StopRecording(); } catch { }
        try { _silenceKeepAlive?.Stop(); } catch { }

        lock (_syncLock)
        {
            _systemWriter?.Dispose();
            _systemWriter = null;
        }

        _systemCapture?.Dispose();
        _systemCapture = null;

        _silenceKeepAlive?.Dispose();
        _silenceKeepAlive = null;

        CurrentSystemWavPath = null;
    }

    private void CleanupMic()
    {
        try { _micCapture?.StopRecording(); } catch { }

        lock (_syncLock)
        {
            _micWriter?.Dispose();
            _micWriter = null;
        }

        _micCapture?.Dispose();
        _micCapture = null;

        CurrentMicWavPath = null;
    }

    public void Dispose()
    {
        StopSegment();
    }
}