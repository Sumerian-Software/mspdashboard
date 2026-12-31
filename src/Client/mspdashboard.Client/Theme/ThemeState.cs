using Microsoft.JSInterop;

namespace mspdashboard.Client.Theme;

public sealed class ThemeState {
    private readonly IJSRuntime _js;
    private bool _ready;

    public ThemeState(IJSRuntime js) {
        _js = js;
    }

    public bool IsDarkMode { get; private set; }
    public event Action? Changed;

    public async Task EnsureLoadedAsync() {
        if (_ready) {
            return;
        }

        try {
            IsDarkMode = await _js.InvokeAsync<bool>("mspTheme.load");
        } catch (JSException) {
            IsDarkMode = false;
        } catch (InvalidOperationException) {
            IsDarkMode = false;
        }

        _ready = true;
        Changed?.Invoke();
    }

    public async Task ToggleAsync() {
        IsDarkMode = !IsDarkMode;
        try {
            await _js.InvokeVoidAsync("mspTheme.save", IsDarkMode);
        } catch (JSException) {
        } catch (InvalidOperationException) {
        }

        Changed?.Invoke();
    }
}
