using Microsoft.AspNetCore.Components;
using OptionA.Tuner.Models;

namespace OptionA.Tuner.Components
{
    public partial class StringIndicator
    {
        [Parameter, EditorRequired] public InstrumentDefinition Instrument { get; set; } = default!;
        [Parameter] public NoteInfo? CurrentNote { get; set; }
        [Parameter] public bool IsActive { get; set; }
        [Parameter] public double ReferenceA4 { get; set; } = 440.0;

        private bool IsNearestString(StringDefinition str)
        {
            if (CurrentNote is null) return false;

            var detectedMidi = CurrentNote.MidiNote;
            StringDefinition? nearest = null;
            var smallestDistance = int.MaxValue;

            foreach (var s in Instrument.Strings)
            {
                var distance = Math.Abs(s.MidiNote - detectedMidi);
                if (distance < smallestDistance)
                {
                    smallestDistance = distance;
                    nearest = s;
                }
            }

            return nearest is not null && nearest.MidiNote == str.MidiNote;
        }
    }
}