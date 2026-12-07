using AdminApp.Models;

namespace AdminApp.Services;

public interface IApiClient
{
    void SetToken(string? token);

    // Auth
    Task<LoginResponse> LoginAsync(string username, string password);

    // Products
    Task<List<Product>> GetProductsAsync();
    Task<Product> CreateProductAsync(ProductRequest req);
    Task<Product> UpdateProductAsync(int id, ProductRequest req);
    Task<Product> SetProductActiveAsync(int id, bool isActive);

    // Machines & Trays
    Task<List<MachineView>> GetMachinesAsync();
    Task<MachineView> CreateMachineAsync(CreateMachineRequest req);
    Task<MachineView> UpdateMachineAsync(int id, UpdateMachineRequest req);
    Task<List<Tray>> GetTraysAsync(int machineId);
    Task<Tray> CreateTrayAsync(int machineId, CreateTrayRequest req);
    Task<Tray> UpdateTrayAsync(int trayId, UpdateTrayRequest req);

    // Alerts
    Task<List<AlertView>> GetAlertsAsync(bool? resolved = null, int? machineId = null, string? type = null);
    Task<AlertView> ResolveAlertAsync(int alertId);

    // Restock
    Task<List<RestockSuggestion>> GetRestockSuggestionsAsync();
    Task<List<StaffInfo>> GetStaffAsync();
    Task<RestockTicketDetail> CreateRestockTicketAsync(CreateTicketRequest req);
    Task<List<RestockTicketListItem>> GetRestockTicketsAsync(string? status = null, int? machineId = null);
    Task<RestockTicketDetail> GetRestockTicketAsync(int ticketId);
    Task<RestockTicketDetail> StartRestockTicketAsync(int ticketId);
    Task<RestockTicketDetail> ConfirmRestockTicketAsync(int ticketId, ConfirmTicketRequest req);
    Task<RestockTicketDetail> CancelRestockTicketAsync(int ticketId);

    // Orders
    Task<PagedResult<OrderListItem>> GetOrdersAsync(DateTime? from = null, DateTime? to = null,
        string? status = null, int? machineId = null, int page = 1, int pageSize = 20);
    Task<OrderDetail> GetOrderAsync(int orderId);

    // Reports
    Task<RevenueReport> GetRevenueReportAsync(DateTime? from = null, DateTime? to = null, string groupBy = "day");
}
