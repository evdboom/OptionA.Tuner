using Microsoft.AspNetCore.Components;
using OptionA.Tuner.Models;
using OptionA.Tuner.Services;

namespace OptionA.Tuner.Pages
{
    public partial class Tuner
    {
        // Settings
        private int ReferenceA4 { get; set; } = 440;
        private string SelectedInstrumentName { get; set; } = "Cello";
        private InstrumentDefinition _selectedInstrument = InstrumentDefinition.Cello;
        private int NoiseGateDb { get; set; } = -35;

        // State
        private NoteInfo? _currentNote;
        private bool _isDetecting;
        private bool _isSupported = true;
        private double _smoothedCents;
        private string? _initializationError;
        private string? _audioError;

        private double NoiseGateRms => Math.Pow(10, NoiseGateDb / 20.0);

        // Smoothing buffer
        private readonly Queue<double> _centsHistory = new();
        private const int SmoothingWindow = 5;

        private bool CanIncrementPitch => ReferenceA4 < 446;
        private bool CanDecrementPitch => ReferenceA4 > 438;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                try
                {
                    // Restore saved preferences
                    var savedInstrument = await LocalStorage.GetInstrumentAsync();
                    if (savedInstrument is not null && InstrumentDefinition.All.Any(i => i.Name == savedInstrument))
                    {
                        SelectedInstrumentName = savedInstrument;
                        _selectedInstrument = InstrumentDefinition.All.First(i => i.Name == savedInstrument);
                    }

                    var savedPitch = await LocalStorage.GetReferenceA4Async();
                    if (savedPitch is not null && savedPitch >= 438 && savedPitch <= 446)
                    {
                        ReferenceA4 = savedPitch.Value;
                    }

                    var savedNoiseGate = await LocalStorage.GetNoiseGateDbAsync();
                    if (savedNoiseGate is not null && savedNoiseGate >= -60 && savedNoiseGate <= -10)
                    {
                        NoiseGateDb = savedNoiseGate.Value;
                    }

                    _isSupported = await AudioCapture.CheckSupportedAsync();
                }
                catch (Exception ex)
                {
                    _initializationError = "The tuner could not initialize. Please reload the page and try again.";
                    Console.Error.WriteLine($"Tuner initialization failed: {ex.Message}");
                }

                StateHasChanged();
            }
        }

        private async Task StartListening()
        {
            _audioError = null;

            try
            {
                AudioCapture.OnPitchReceived += ProcessPitch;
                await AudioCapture.StartAsync(NoiseGateRms);
                _isDetecting = true;
            }
            catch (Exception ex)
            {
                _isDetecting = false;
                AudioCapture.OnPitchReceived -= ProcessPitch;
                _audioError = "Microphone access could not be started. Check the permission and reload the page.";
                Console.Error.WriteLine($"Failed to start microphone: {ex.Message}");
            }
        }

        private async Task StopListening()
        {
            AudioCapture.OnPitchReceived -= ProcessPitch;
            await AudioCapture.StopAsync();
            _isDetecting = false;
            _currentNote = null;
            _smoothedCents = 0;
            _centsHistory.Clear();
        }

        // Track previous render values to skip needless Blazor diffs
        private string? _lastRenderedNote;
        private int _lastRenderedOctave;
        private int _lastRenderedCentsRounded;

        private void ProcessPitch(double? frequency)
        {
            if (frequency.HasValue)
            {
                var note = NoteMapper.Map(frequency.Value, ReferenceA4);

                _currentNote = note;

                // Smoothing
                _centsHistory.Enqueue(note.CentsOffset);
                while (_centsHistory.Count > SmoothingWindow)
                {
                    _centsHistory.Dequeue();
                }

                _smoothedCents = _centsHistory.Average();
            }
            else
            {
                // No pitch detected — don't immediately clear; keep showing last note briefly
                // This prevents flickering during brief silences
            }

            // Only re-render when the displayed values actually changed
            var currentCentsRounded = (int)Math.Round(_smoothedCents);
            if (_currentNote?.Name != _lastRenderedNote
                || _currentNote?.Octave != _lastRenderedOctave
                || currentCentsRounded != _lastRenderedCentsRounded)
            {
                _lastRenderedNote = _currentNote?.Name;
                _lastRenderedOctave = _currentNote?.Octave ?? 0;
                _lastRenderedCentsRounded = currentCentsRounded;
                InvokeAsync(StateHasChanged);
            }
        }

        private async Task OnInstrumentChanged()
        {
            _selectedInstrument = InstrumentDefinition.All.First(i => i.Name == SelectedInstrumentName);
            await LocalStorage.SetInstrumentAsync(SelectedInstrumentName);
        }

        private async Task OnInstrumentPickerChanged(string name)
        {
            SelectedInstrumentName = name;
            await OnInstrumentChanged();
        }

        private async Task IncrementPitch()
        {
            if (CanIncrementPitch)
            {
                ReferenceA4++;
                await LocalStorage.SetReferenceA4Async(ReferenceA4);
            }
        }

        private async Task DecrementPitch()
        {
            if (CanDecrementPitch)
            {
                ReferenceA4--;
                await LocalStorage.SetReferenceA4Async(ReferenceA4);
            }
        }

        private async Task OnNoiseGateChanged(ChangeEventArgs args)
        {
                if (int.TryParse(args.Value?.ToString(), out var value) && value >= -60 && value <= -10)
                {
                    NoiseGateDb = value;

                    try
                    {
                        await LocalStorage.SetNoiseGateDbAsync(NoiseGateDb);
                        await AudioCapture.SetNoiseFloorAsync(NoiseGateRms);
                        _audioError = null;
                    }
                    catch (Exception ex)
                    {
                        _audioError = "The noise gate could not be updated. Please reload the page and try again.";
                        Console.Error.WriteLine($"Failed to update noise gate: {ex.Message}");
                    }
                }
            }

            public void Dispose()
        {
            AudioCapture.OnPitchReceived -= ProcessPitch;
        }
    }
}