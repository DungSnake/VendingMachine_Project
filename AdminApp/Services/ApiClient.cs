using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AdminApp.Config;
using AdminApp.Models;

namespace AdminApp.Services;

public sealed class ApiClient : IApiClient, IDisposable
{
    private readonly HttpClient _http;

    public ApiClient(string baseUrl)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public void SetToken(string? token)
    {
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    // ---------- Auth ----------
    public Task<LoginResponse> LoginAsync(string username, string password) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "auth/login", new LoginRequest { Username = username, Password = password });

    // ---------- Products ----------
    public Task<List<Product>> GetProductsAsync() =>
        SendAsync<List<Product>>(HttpMethod.Get, "products");

    public Task<Product> CreateProductAsync(ProductRequest req) =>
        SendAsync<Product>(HttpMethod.Post, "products", req);

    public Task<Product> UpdateProductAsync(int id, ProductRequest req) =>
        SendAsync<Product>(HttpMethod.Put, $"products/{id}", req);

    public Task<Product> SetProductActiveAsync(int id, bool isActive) =>
        SendAsync<Product>(HttpMethod.Patch, $"products/{id}/active", new ActiveRequest { IsActive = isActive });

    // ---------- Machines & Trays ----------
    public Task<List<MachineView>> GetMachinesAsync() =>
        SendAsync<List<MachineView>>(HttpMethod.Get, "machines");

    public Task<MachineView> CreateMachineAsync(CreateMachineRequest req) =>
        SendAsync<MachineView>(HttpMethod.Post, "machines", req);

    public Task<MachineView> UpdateMachineAsync(int id, UpdateMachineRequest req) =>
        SendAsync<MachineView>(HttpMethod.Put, $"machines/{id}", req);

    public Task<List<Tray>> GetTraysAsync(int machineId) =>
        SendAsync<List<Tray>>(HttpMethod.Get, $"machines/{machineId}/trays");

    public Task<Tray> CreateTrayAsync(int machineId, CreateTrayRequest req) =>
        SendAsync<Tray>(HttpMethod.Post, $"machines/{machineId}/trays", req);

    public Task<Tray> UpdateTrayAsync(int trayId, UpdateTrayRequest req) =>
        SendAsync<Tray>(HttpMethod.Put, $"trays/{trayId}", req);

    // ---------- Alerts ----------
    public Task<List<AlertView>> GetAlertsAsync(bool? resolved = null, int? machineId = null, string? type = null)
    {
        var q = BuildQuery(
            ("resolved", resolved?.ToString().ToLowerInvariant()),
            ("machineId", machineId?.ToString()),
            ("type", type));
        return SendAsync<List<AlertView>>(HttpMethod.Get, $"alerts{q}");
    }

    public Task<AlertView> ResolveAlertAsync(int alertId) =>
        SendAsync<AlertView>(HttpMethod.Post, $"alerts/{alertId}/resolve");

    // ---------- Restock ----------
    public Task<List<RestockSuggestion>> GetRestockSuggestionsAsync() =>
        SendAsync<List<RestockSuggestion>>(HttpMethod.Get, "restock/suggestions");

    public Task<List<StaffInfo>> GetStaffAsync() =>
        SendAsync<List<StaffInfo>>(HttpMethod.Get, "staff");

    public Task<RestockTicketDetail> CreateRestockTicketAsync(CreateTicketRequest req) =>
        SendAsync<RestockTicketDetail>(HttpMethod.Post, "restock-tickets", req);

    public Task<List<RestockTicketListItem>> GetRestockTicketsAsync(string? status = null, int? machineId = null)
    {
        var q = BuildQuery(
            ("status", status),
            ("machineId", machineId?.ToString()));
        return SendAsync<List<RestockTicketListItem>>(HttpMethod.Get, $"restock-tickets{q}");
    }

    public Task<RestockTicketDetail> GetRestockTicketAsync(int ticketId) =>
        SendAsync<RestockTicketDetail>(HttpMethod.Get, $"restock-tickets/{ticketId}");

    public Task<RestockTicketDetail> StartRestockTicketAsync(int ticketId) =>
        SendAsync<RestockTicketDetail>(HttpMethod.Post, $"restock-tickets/{ticketId}/start");

    public Task<RestockTicketDetail> ConfirmRestockTicketAsync(int ticketId, ConfirmTicketRequest req) =>
        SendAsync<RestockTicketDetail>(HttpMethod.Post, $"restock-tickets/{ticketId}/confirm", req);

    public Task<RestockTicketDetail> CancelRestockTicketAsync(int ticketId) =>
        SendAsync<RestockTicketDetail>(HttpMethod.Post, $"restock-tickets/{ticketId}/cancel");

    // ---------- Orders ----------
    public Task<PagedResult<OrderListItem>> GetOrdersAsync(DateTime? from = null, DateTime? to = null,
        string? status = null, int? machineId = null, int page = 1, int pageSize = 20)
    {
        var q = BuildQuery(
            ("from", from?.ToString("yyyy-MM-dd")),
            ("to", to?.ToString("yyyy-MM-dd")),
            ("status", status),
            ("machineId", machineId?.ToString()),
            ("page", page.ToString()),
            ("pageSize", pageSize.ToString()));
        return SendAsync<PagedResult<OrderListItem>>(HttpMethod.Get, $"orders{q}");
    }

    public Task<OrderDetail> GetOrderAsync(int orderId) =>
        SendAsync<OrderDetail>(HttpMethod.Get, $"orders/{orderId}");

    // ---------- Reports ----------
    public Task<RevenueReport> GetRevenueReportAsync(DateTime? from = null, DateTime? to = null, string groupBy = "day")
    {
        var q = BuildQuery(
            ("from", from?.ToString("yyyy-MM-dd")),
            ("to", to?.ToString("yyyy-MM-dd")),
            ("groupBy", groupBy));
        return SendAsync<RevenueReport>(HttpMethod.Get, $"reports/revenue{q}");
    }

    // ---------- Core HTTP helper ----------

    private async Task<T> SendAsync<T>(HttpMethod method, string relativeUrl, object? body = null)
    {
        using var req = new HttpRequestMessage(method, relativeUrl);
        if (body != null)
        {
            var json = JsonSerializer.Serialize(body, JsonDefaults.Options);
            req.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(0, "NETWORK_ERROR", $"Không kết nối được Server ({_http.BaseAddress}): {ex.Message}");
        }
        catch (TaskCanceledException)
        {
            throw new ApiException(0, "TIMEOUT", "Server phản hồi quá lâu (timeout).");
        }

        var text = await resp.Content.ReadAsStringAsync();

        if (!resp.IsSuccessStatusCode)
        {
            ApiErrorBody? err = null;
            try
            {
                err = JsonSerializer.Deserialize<ApiErrorEnvelope>(text, JsonDefaults.Options)?.Error;
            }
            catch { }

            throw new ApiException(
                resp.StatusCode,
                err?.Code ?? resp.StatusCode.ToString(),
                err?.Message ?? $"Lỗi HTTP {(int)resp.StatusCode}",
                err?.Details);
        }

        var result = JsonSerializer.Deserialize<T>(text, JsonDefaults.Options);
        return result ?? throw new ApiException(resp.StatusCode, "PARSE_ERROR", "Không đọc được dữ liệu từ Server.");
    }

    private static string BuildQuery(params (string Key, string? Value)[] pairs)
    {
        var items = pairs
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}")
            .ToList();
        return items.Count == 0 ? "" : "?" + string.Join("&", items);
    }

    public void Dispose() => _http.Dispose();
}
