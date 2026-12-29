using Microsoft.JSInterop;

namespace OptionA.Tuner.Services;

public class LocalStorageService(IJSRuntime js)
{
    private const string InstrumentKey = "tuner_instrument";
    private const string ReferenceA4Key = "tuner_referenceA4";
    private const string NoiseGateDbKey = "tuner_noiseGateDb";

    public string? LastError { get; private set; }

    public async Task<string?> GetInstrumentAsync()
    {
        return await GetItemAsync(InstrumentKey);
    }

    public async Task SetInstrumentAsync(string instrument)
    {
        await SetItemAsync(InstrumentKey, instrument);
    }

    public async Task<int?> GetReferenceA4Async()
    {
        var value = await GetItemAsync(ReferenceA4Key);
        return int.TryParse(value, out var result) ? result : null;
    }

    public async Task SetReferenceA4Async(int referenceA4)
    {
        await SetItemAsync(ReferenceA4Key, referenceA4.ToString());
    }

    public async Task<int?> GetNoiseGateDbAsync()
    {
        var value = await GetItemAsync(NoiseGateDbKey);
        return int.TryParse(value, out var result) ? result : null;
    }

    public async Task SetNoiseGateDbAsync(int noiseGateDb)
    {
        await SetItemAsync(NoiseGateDbKey, noiseGateDb.ToString());
    }

    private async Task<string?> GetItemAsync(string key)
    {
        try
        {
            return await js.InvokeAsync<string?>("localStorage.getItem", key);
        }
        catch (Exception ex)
        {
            LastError = "Preferences could not be loaded; defaults are being used.";
            Console.Error.WriteLine($"Failed to read local storage key '{key}': {ex.Message}");
            return null;
        }
    }

    private async Task SetItemAsync(string key, string value)
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", key, value);
        }
        catch (Exception ex)
        {
            LastError = "Preferences could not be saved.";
            Console.Error.WriteLine($"Failed to write local storage key '{key}': {ex.Message}");
        }
    }
}
