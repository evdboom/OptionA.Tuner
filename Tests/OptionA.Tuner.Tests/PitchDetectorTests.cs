using OptionA.Tuner.Services;

namespace OptionA.Tuner.Tests;

public class PitchDetectorTests
{
    [Fact]
    public void DetectPitch_Identifies440HzSineWave()
    {
        const int sampleRate = 44100;
        var samples = CreateSineWave(440, sampleRate, 4096, 0.5f);

        var detected = PitchDetector.DetectPitch(samples, sampleRate, noiseFloorRms: 0.01);

        Assert.NotNull(detected);
        Assert.InRange(detected.Value, 439.5, 440.5);
    }

    [Fact]
    public void DetectPitch_RejectsSignalBelowNoiseGate()
    {
        const int sampleRate = 44100;
        var samples = CreateSineWave(440, sampleRate, 4096, 0.005f);

        var detected = PitchDetector.DetectPitch(samples, sampleRate, noiseFloorRms: 0.01);

        Assert.Null(detected);
    }

    private static float[] CreateSineWave(double frequency, int sampleRate, int sampleCount, float amplitude)
    {
        var samples = new float[sampleCount];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = amplitude * (float)Math.Sin(2 * Math.PI * frequency * i / sampleRate);
        }

        return samples;
    }
}
