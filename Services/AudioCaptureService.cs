using Microsoft.JSInterop;

namespace OptionA.Tuner.Services;

public sealed class AudioCaptureService(IJSRuntime jsRuntime) : IAsyncDisposable
{
    private readonly IJSRuntime _jsRuntime = jsRuntime;
    private IJSObjectReference? _module;
    private DotNetObjectReference<AudioCaptureService>? _dotNetRef;

    public bool IsListening { get; private set; }
    public bool? IsSupported { get; private set; } = true;
    public int SampleRate { get; private set; } = 44100;

    public event Action<double?>? OnPitchReceived;

    private async Task EnsureModuleAsync()
    {
        try
        {
            _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/audioInterop.js");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to load audio interop module: {ex.Message}");
            throw;
        }
    }

    public async Task<bool> CheckSupportedAsync()
    {
        await EnsureModuleAsync();

        try
        {
            IsSupported = await _module!.InvokeAsync<bool>("isSupported");
            return IsSupported.Value;
        }
        catch (Exception ex)
        {
            IsSupported = false;
            Console.Error.WriteLine($"Failed to check microphone support: {ex.Message}");
            throw;
        }
    }

    public async Task StartAsync(double noiseFloorRms)
    {
        if (IsListening)
        {
            return;
        }

        await EnsureModuleAsync();

        _dotNetRef = DotNetObjectReference.Create(this);

        try
        {
            var sampleRate = await _module!.InvokeAsync<double>("startMicrophone", _dotNetRef, noiseFloorRms);
            SampleRate = (int)sampleRate;
            IsListening = true;
        }
        catch (Exception ex)
        {
            _dotNetRef?.Dispose();
            _dotNetRef = null;
            Console.WriteLine($"Failed to start microphone: {ex.Message}");
            throw;
        }
    }

    public async Task SetNoiseFloorAsync(double noiseFloorRms)
    {
        if (IsListening)
        {
            await EnsureModuleAsync();

            try
            {
                await _module!.InvokeVoidAsync("setNoiseFloor", noiseFloorRms);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Failed to update microphone noise gate: {ex.Message}");
                throw;
            }
        }
    }

    public async Task StopAsync()
    {
        if (!IsListening)
        {
            return;
        }

        await EnsureModuleAsync();
        try
        {
            await _module!.InvokeVoidAsync("stopMicrophone");
        }
        catch (JSException ex)
        {
            Console.Error.WriteLine($"Failed to stop microphone: {ex.Message}");
        }

        IsListening = false;
        _dotNetRef?.Dispose();
        _dotNetRef = null;
    }

    [JSInvokable]
    public void ReceivePitch(double? frequency)
    {
        OnPitchReceived?.Invoke(frequency);
    }

    public async ValueTask DisposeAsync()
    {
        if (IsListening)
        {
            await StopAsync();
        }

        if (_module is not null)
        {
            await _module.DisposeAsync();
            _module = null;
        }

        _dotNetRef?.Dispose();
        _dotNetRef = null;
    }
}
