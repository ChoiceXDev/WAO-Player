using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace WaoPlayer.Services;

internal sealed class AudioPlayerService : IDisposable
{
    private readonly object _sync = new();
    private readonly HttpClient _httpClient;
    private CancellationTokenSource? _cts;
    private Thread? _streamThread;
    private WasapiOut? _output;
    private BufferedWaveProvider? _buffer;
    private VolumeWaveProvider16? _volumeProvider;
    private string? _deviceId;
    private float _volume = 0.7f;
    private string? _currentUrl;
    private bool _disposed;

    public AudioPlayerService()
    {
        _httpClient = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("WAO-Player/1.0");
    }

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<Exception>? PlaybackFailed;

    public bool IsPlaying { get; private set; }

    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            lock (_sync)
            {
                if (_volumeProvider is not null)
                {
                    _volumeProvider.Volume = _volume;
                }
            }
        }
    }

    public IReadOnlyList<AudioDeviceInfo> GetOutputDevices()
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = new List<AudioDeviceInfo>();
        string? defaultId = null;

        try
        {
            defaultId = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID;
        }
        catch
        {
            // No default device available.
        }

        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            devices.Add(new AudioDeviceInfo(device.ID, device.FriendlyName, device.ID == defaultId));
        }

        return devices;
    }

    public void SetOutputDevice(string? deviceId)
    {
        var restart = false;
        string? url;
        lock (_sync)
        {
            if (string.Equals(_deviceId, deviceId, StringComparison.Ordinal))
            {
                return;
            }

            _deviceId = deviceId;
            restart = IsPlaying && !string.IsNullOrWhiteSpace(_currentUrl);
            url = _currentUrl;
        }

        if (restart && url is not null)
        {
            Play(url);
        }
    }

    public void Play(string streamUrl)
    {
        StopInternal(keepUrl: true);
        _currentUrl = streamUrl;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        IsPlaying = true;
        RaiseStatus("Verbinde…");

        _streamThread = new Thread(() => StreamLoop(streamUrl, token))
        {
            IsBackground = true,
            Name = "WAO-Stream"
        };
        _streamThread.Start();
    }

    public void Pause()
    {
        StopInternal(keepUrl: true);
        IsPlaying = false;
        RaiseStatus("Pausiert");
    }

    public void Stop()
    {
        StopInternal(keepUrl: false);
        IsPlaying = false;
        RaiseStatus("Gestoppt");
    }

    private void StreamLoop(string streamUrl, CancellationToken token)
    {
        HttpResponseMessage? response = null;
        Stream? networkStream = null;
        IMp3FrameDecompressor? decompressor = null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, streamUrl);
            response = _httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            networkStream = response.Content.ReadAsStream(token);
            var readFully = new ReadFullyStream(networkStream);
            var decodeBuffer = new byte[16384 * 4];

            while (!token.IsCancellationRequested)
            {
                Mp3Frame? frame;
                try
                {
                    frame = Mp3Frame.LoadFromStream(readFully);
                }
                catch (EndOfStreamException)
                {
                    break;
                }

                if (frame is null)
                {
                    break;
                }

                if (decompressor is null)
                {
                    decompressor = CreateDecompressor(frame);
                    var buffer = new BufferedWaveProvider(decompressor.OutputFormat)
                    {
                        BufferDuration = TimeSpan.FromSeconds(12),
                        DiscardOnBufferOverflow = true
                    };

                    lock (_sync)
                    {
                        _buffer = buffer;
                    }

                    StartOutput(buffer);
                    RaiseStatus("Live");
                }

                BufferedWaveProvider? currentBuffer;
                lock (_sync)
                {
                    currentBuffer = _buffer;
                }

                if (currentBuffer is null)
                {
                    break;
                }

                while (!token.IsCancellationRequested &&
                       currentBuffer.BufferedDuration.TotalSeconds > 8)
                {
                    Thread.Sleep(80);
                }

                if (token.IsCancellationRequested)
                {
                    break;
                }

                var decoded = decompressor.DecompressFrame(frame, decodeBuffer, 0);
                if (decoded > 0)
                {
                    currentBuffer.AddSamples(decodeBuffer, 0, decoded);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Playback was stopped intentionally.
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
            {
                PlaybackFailed?.Invoke(this, ex);
                RaiseStatus("Streamfehler");
            }
        }
        finally
        {
            decompressor?.Dispose();
            networkStream?.Dispose();
            response?.Dispose();

            if (!token.IsCancellationRequested)
            {
                IsPlaying = false;
            }
        }
    }

    private static IMp3FrameDecompressor CreateDecompressor(Mp3Frame frame)
    {
        var channels = frame.ChannelMode == ChannelMode.Mono ? 1 : 2;
        var waveFormat = new Mp3WaveFormat(frame.SampleRate, channels, frame.FrameLength, frame.BitRate);
        return new AcmMp3FrameDecompressor(waveFormat);
    }

    private void StartOutput(BufferedWaveProvider buffer)
    {
        lock (_sync)
        {
            DisposeOutput_NoLock();

            _volumeProvider = new VolumeWaveProvider16(buffer)
            {
                Volume = _volume
            };

            _output = CreateOutputDevice();
            _output.Init(_volumeProvider);
            _output.Play();
        }
    }

    private WasapiOut CreateOutputDevice()
    {
        using var enumerator = new MMDeviceEnumerator();
        MMDevice device;

        if (!string.IsNullOrWhiteSpace(_deviceId))
        {
            try
            {
                device = enumerator.GetDevice(_deviceId);
                return new WasapiOut(device, AudioClientShareMode.Shared, true, 200);
            }
            catch
            {
                // Fall back to the default device.
            }
        }

        device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return new WasapiOut(device, AudioClientShareMode.Shared, true, 200);
    }

    private void StopInternal(bool keepUrl)
    {
        CancellationTokenSource? cts;
        Thread? thread;

        lock (_sync)
        {
            cts = _cts;
            thread = _streamThread;
            _cts = null;
            _streamThread = null;
        }

        try
        {
            cts?.Cancel();
        }
        catch
        {
            // Ignore cancellation races.
        }

        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
        {
            thread.Join(1500);
        }

        lock (_sync)
        {
            DisposeOutput_NoLock();
            _buffer = null;
            if (!keepUrl)
            {
                _currentUrl = null;
            }
        }

        cts?.Dispose();
    }

    private void DisposeOutput_NoLock()
    {
        try
        {
            _output?.Stop();
        }
        catch
        {
            // Device may already be gone.
        }

        _output?.Dispose();
        _output = null;
        _volumeProvider = null;
    }

    private void RaiseStatus(string status) => StatusChanged?.Invoke(this, status);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopInternal(keepUrl: false);
        _httpClient.Dispose();
    }
}

internal sealed record AudioDeviceInfo(string Id, string Name, bool IsDefault);
