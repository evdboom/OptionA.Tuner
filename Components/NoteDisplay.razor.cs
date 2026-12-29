using Microsoft.AspNetCore.Components;

namespace OptionA.Tuner.Components
{
    public partial class NoteDisplay
    {
        [Parameter] public OptionA.Tuner.Models.NoteInfo? Note { get; set; }
        [Parameter] public bool IsActive { get; set; }
    }
}