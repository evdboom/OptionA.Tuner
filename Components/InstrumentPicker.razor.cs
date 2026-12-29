using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using OptionA.Tuner.Models;

namespace OptionA.Tuner.Components
{
    public partial class InstrumentPicker
    {
        [Parameter, EditorRequired] public string SelectedName { get; set; } = "";
        [Parameter] public EventCallback<string> SelectedNameChanged { get; set; }

        private bool _isOpen;
        private string _searchText = "";
        private ElementReference _searchInput;
        private bool _suppressNextFocusOut;

        private void Toggle()
        {
            _isOpen = !_isOpen;
            if (_isOpen)
            {
                _searchText = "";
                _suppressNextFocusOut = true;
            }
        }

        private void OnSearchInputFocus()
        {
            _suppressNextFocusOut = true;
        }

        private async Task OnSearchKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Escape")
            {
                _isOpen = false;
                _searchText = "";
            }
        }

        private async Task Select(InstrumentDefinition inst)
        {
            _isOpen = false;
            _searchText = "";
            await SelectedNameChanged.InvokeAsync(inst.Name);
        }

        private void ClearSearch()
        {
            _searchText = "";
        }

        private async Task OnFocusOut()
        {
            if (_suppressNextFocusOut)
            {
                _suppressNextFocusOut = false;
                return;
            }

            // Small delay to allow click events on children to fire first
            await Task.Delay(200);
            _isOpen = false;
            _searchText = "";
        }
    }
}