using System;
using System.Collections.Generic;
using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LightRec;

public sealed class AudioCaptureService : IDisposable
{
    private WasapiLoopbackCapture _systemCapture;
    private WaveFileWriter _systemWriter;
    private WasapiOut _silenceKeepAlive;

    private IWaveIn _micCapture;
    private WaveFileWriter _micWriter;

    private readonly object _syncLock = new object();

    public string CurrentSystemWavPath { get; private set; }
    public string CurrentMicWavPath { get; private set; }

    public static List<AudioDeviceItem> GetPlaybackDevices()
    {
        var list = new List<AudioDeviceItem>
        {
            new AudioDeviceItem { Id = string.Empty, Name = "Padrão - Alto-falantes" }
        };

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                list.Add(new AudioDeviceItem { Id = dev.ID, Name = dev.FriendlyName });
            }
        }
        catch { }

        return list;
    }

    public static List<AudioDeviceItem> GetCaptureDevices()
    {
        var list = new List<AudioDeviceItem>
        {
            new AudioDeviceItem { Id = string.Empty, Name = "Padrão - Microfone" }
        };

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                list.Add(new AudioDeviceItem { Id = dev.ID, Name = dev.FriendlyName });
            }
        }
        catch { }

        return list;
    }

    public void StartSegment(bool recordSystem, string systemDeviceId, bool recordMic, string micDeviceId, string tempDirectory, int segmentIndex)
    {
        StopSegment();

        if (recordSystem)
        {
            StartSystemLoopback(systemDeviceId, Path.Combine(tempDirectory, $"sys_{segmentIndex}.wav"));
        }

        if (recordMic)
        {
            StartMicrophone(micDeviceId, Path.Combine(tempDirectory, $"mic_{segmentIndex}.wav"));
        }
    }

    private void StartSystemLoopback(string deviceId, string outputPath)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = !string.IsNullOrEmpty(deviceId)
                ? enumerator.GetDevice(deviceId)
                : enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

            // Mantém fluxo contínuo de clock para o WASAPI não pausar em momentos de silêncio
            try
            {
                _silenceKeepAlive = new WasapiOut(device, AudioClientShareMode.Shared, false, 100);
                _silenceKeepAlive.Init(new SilenceProvider(new WaveFormat(48000, 16, 2)));
                _silenceKeepAlive.Play();
            }
            catch
            {
                _silenceKeepAlive?.Dispose();
                _silenceKeepAlive = null;
            }

            _systemCapture = new WasapiLoopbackCapture(device);
            _systemWriter = new WaveFileWriter(outputPath, _systemCapture.WaveFormat);
            CurrentSystemWavPath = outputPath;

            _systemCapture.DataAvailable += (_, e) =>
            {
                lock (_syncLock)
                {
                    if (_systemWriter != null && e.BytesRecorded > 0)
                        _systemWriter.Write(e.Buffer, 0, e.BytesRecorded);
                }
            };

            _systemCapture.StartRecording();
        }
        catch
        {
            CleanupSystem();
        }
    }

    private void StartMicrophone(string deviceId, string outputPath)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = !string.IsNullOrEmpty(deviceId)
                ? enumerator.GetDevice(deviceId)
                : enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);

            _micCapture = new WasapiCapture(device);
            _micWriter = new WaveFileWriter(outputPath, _micCapture.WaveFormat);
            CurrentMicWavPath = outputPath;

            _micCapture.DataAvailable += (_, e) =>
            {
                lock (_syncLock)
                {
                    if (_micWriter != null && e.BytesRecorded > 0)
                        _micWriter.Write(e.Buffer, 0, e.BytesRecorded);
                }
            };

            _micCapture.StartRecording();
        }
        catch
        {
            CleanupMic();
            TryStartFallbackMic(outputPath);
        }
    }

    private void TryStartFallbackMic(string outputPath)
    {
        try
        {
            if (WaveInEvent.DeviceCount == 0) return;

            var fallback = new WaveInEvent
            {
                WaveFormat = new WaveFormat(48000, 16, 1),
                BufferMilliseconds = 50
            };

            _micCapture = fallback;
            _micWriter = new WaveFileWriter(outputPath, fallback.WaveFormat);
            CurrentMicWavPath = outputPath;

            fallback.DataAvailable += (_, e) =>
            {
                lock (_syncLock)
                {
                    if (_micWriter != null && e.BytesRecorded > 0)
                        _micWriter.Write(e.Buffer, 0, e.BytesRecorded);
                }
            };

            fallback.StartRecording();
        }
        catch
        {
            CleanupMic();
        }
    }

    public (string SystemWav, string MicWav) StopSegment()
    {
        string sysPath = CurrentSystemWavPath;
        string micPath = CurrentMicWavPath;

        CleanupSystem();
        CleanupMic();

        if (!IsValidWav(sysPath)) sysPath = null;
        if (!IsValidWav(micPath)) micPath = null;

        return (sysPath, micPath);
    }

    private static bool IsValidWav(string path)
    {
        return !string.IsNullOrEmpty(path) && File.Exists(path) && new FileInfo(path).Length > 64;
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