using System.Net.Http.Json;
using Microsoft.JSInterop;
using mspdashboard.Integrations.Contracts;

namespace mspdashboard.Client.Estate;

public sealed class EstateClientFilter {
    private const string StorageKey = "estate_client_id";

    private readonly HttpClient _http;
    private readonly IJSRuntime _js;
    private bool _ready;

    public EstateClientFilter(HttpClient http, IJSRuntime js) {
        _http = http;
        _js = js;
    }

    public Guid? ClientId { get; private set; }
    public IReadOnlyList<EstateClientDto> Clients { get; private set; } = [];
    public int SyncedClientRecordCount { get; private set; }
    public event Action? Changed;

    public async Task EnsureLoadedAsync() {
        if (_ready) {
            return;
        }

        await ReloadAsync();
    }

    public async Task ReloadAsync() {
        try {
            var stored = await _js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
            if (Guid.TryParse(stored, out var parsed)) {
                ClientId = parsed;
            } else {
                ClientId = null;
            }
        } catch (InvalidOperationException) {
            ClientId = null;
        }

        try {
            var response = await _http.GetAsync("api/estate/clients");
            if (response.IsSuccessStatusCode) {
                var list = await response.Content.ReadFromJsonAsync<EstateClientListDto>();
                Clients = list?.Clients ?? [];
                SyncedClientRecordCount = list?.SyncedClientRecordCount ?? 0;
            } else {
                Clients = [];
                SyncedClientRecordCount = 0;
            }
        } catch {
            Clients = [];
            SyncedClientRecordCount = 0;
        }

        if (ClientId is not null && Clients.All(c => c.Id != ClientId)) {
            await SetClientAsync(null);
        }

        _ready = true;
        Changed?.Invoke();
    }

    public async Task SetClientAsync(Guid? clientId) {
        ClientId = clientId;
        try {
            if (clientId is null) {
                await _js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
            } else {
                await _js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, clientId.Value.ToString("D"));
            }
        } catch (InvalidOperationException) {
        }

        Changed?.Invoke();
    }

    public string QuerySuffix() =>
        ClientId is null ? string.Empty : $"?clientId={ClientId.Value:D}";
}
