using Microsoft.AspNetCore.Components;
using OptionA.Tuner.Models;

namespace OptionA.Tuner.Components;

public partial class NoteDisplay
{
    [Parameter] 
    public NoteInfo? Note { get; set; }
    [Parameter] 
    public bool IsActive { get; set; }
}