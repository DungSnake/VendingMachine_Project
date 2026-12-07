using System.Net;
using AdminApp.Models;

namespace AdminApp.Services;

/// <summary>
/// Bản giả lập IApiClient (File 02, M0) dùng khi muốn test giao diện mà chưa bật Server.
/// Bật bằng "Api:UseFake": true trong appsettings.Local.json.
/// </summary>
public sealed class FakeApiClient : IApiClient
{
    private readonly List<Product> _products = new()
    {
        new() { Id = 1, Name = "Nước suối", VolumeMl = 500, Price = 5000, ImageUrl = "/images/nuoc-suoi.png", IsActive = true, CreatedAt = DateTimeOffset.Now },
        new() { Id = 2, Name = "Trà xanh", VolumeMl = 455, Price = 10000, ImageUrl = "/images/tra-xanh.png", IsActive = true, CreatedAt = DateTimeOffset.Now },
        new() { Id = 3, Name = "Coca-Cola", VolumeMl = 330, Price = 12000, ImageUrl = "/images/coca.png", IsActive = true, CreatedAt = DateTimeOffset.Now }
    };

    private readonly List<MachineView> _machines = new()
    {
        new() { Id = 1, Code = "M01", Name = "Máy sảnh A1", Location = "Sảnh tòa A1", Status = "ACTIVE", Connection = "ONLINE", LastHeartbeat = DateTimeOffset.Now },
        new() { Id = 2, Code = "M02", Name = "Máy thư viện", Location = "Thư viện Tạ Quang Bửu", Status = "ACTIVE", Connection = "OFFLINE", LastHeartbeat = DateTimeOffset.Now.AddMinutes(-5) }
    };

    private readonly List<Tray> _trays = new()
    {
        new() { Id = 1, MachineId = 1, Code = "A1", ProductId = 1, ProductName = "Nước suối", Quantity = 8, Capacity = 10, LowStockThreshold = 2 },
        new() { Id = 2, MachineId = 1, Code = "A2", ProductId = 2, ProductName = "Trà xanh", Quantity = 1, Capacity = 10, LowStockThreshold = 2 },
        new() { Id = 3, MachineId = 1, Code = "B1", ProductId = 3, ProductName = "Coca-Cola", Quantity = 0, Capacity = 10, LowStockThreshold = 2 }
    };

    private readonly List<AlertView> _alerts = new()
    {
        new() { Id = 1, MachineId = 1, TrayId = 2, Type = "LOW_STOCK", Message = "Máy M01 khay A2 (Trà xanh) sắp hết hàng: còn 1", IsResolved = false, CreatedAt = DateTimeOffset.Now.AddMinutes(-10) },
        new() { Id = 2, MachineId = 1, TrayId = 3, Type = "OUT_OF_STOCK", Message = "Máy M01 khay B1 (Coca-Cola) đã hết hàng", IsResolved = false, CreatedAt = DateTimeOffset.Now.AddMinutes(-5) },
        new() { Id = null, MachineId = 2, Type = "MACHINE_OFFLINE", Message = "Máy M02 mất kết nối", IsResolved = false, Virtual = true }
    };

    public void SetToken(string? token) { }

    public Task<LoginResponse> LoginAsync(string username, string password)
    {
        if (username == "admin" && password == "Admin@123")
            return Task.FromResult(new LoginResponse { Token = "fake-admin", ExpiresAt = DateTimeOffset.Now.AddHours(8), User = new() { Id = 1, Username = "admin", FullName = "Quản trị viên", Role = "ADMIN" } });
        if (username == "staff1" && password == "Staff@123")
            return Task.FromResult(new LoginResponse { Token = "fake-staff", ExpiresAt = DateTimeOffset.Now.AddHours(8), User = new() { Id = 2, Username = "staff1", FullName = "Nhân viên tiếp hàng 1", Role = "STAFF" } });
        throw new ApiException(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS", "Sai tên đăng nhập hoặc mật khẩu");
    }

    public Task<List<Product>> GetProductsAsync() => Task.FromResult(_products.ToList());
    public Task<Product> CreateProductAsync(ProductRequest req)
    {
        var p = new Product { Id = _products.Max(x => x.Id) + 1, Name = req.Name, VolumeMl = req.VolumeMl, Price = req.Price, ImageUrl = req.ImageUrl, IsActive = true, CreatedAt = DateTimeOffset.Now };
        _products.Add(p);
        return Task.FromResult(p);
    }
    public Task<Product> UpdateProductAsync(int id, ProductRequest req)
    {
        var p = _products.First(x => x.Id == id);
        p.Name = req.Name; p.VolumeMl = req.VolumeMl; p.Price = req.Price; p.ImageUrl = req.ImageUrl;
        return Task.FromResult(p);
    }
    public Task<Product> SetProductActiveAsync(int id, bool isActive)
    {
        var p = _products.First(x => x.Id == id);
        p.IsActive = isActive;
        return Task.FromResult(p);
    }

    public Task<List<MachineView>> GetMachinesAsync() => Task.FromResult(_machines.ToList());
    public Task<MachineView> CreateMachineAsync(CreateMachineRequest req)
    {
        var m = new MachineView { Id = _machines.Max(x => x.Id) + 1, Code = req.Code, Name = req.Name, Location = req.Location, Status = "ACTIVE", Connection = "OFFLINE" };
        _machines.Add(m);
        return Task.FromResult(m);
    }
    public Task<MachineView> UpdateMachineAsync(int id, UpdateMachineRequest req)
    {
        var m = _machines.First(x => x.Id == id);
        m.Name = req.Name; m.Location = req.Location; m.Status = req.Status;
        return Task.FromResult(m);
    }
    public Task<List<Tray>> GetTraysAsync(int machineId) => Task.FromResult(_trays.Where(t => t.MachineId == machineId).ToList());
    public Task<Tray> CreateTrayAsync(int machineId, CreateTrayRequest req)
    {
        var prod = _products.FirstOrDefault(p => p.Id == req.ProductId);
        var t = new Tray { Id = _trays.Max(x => x.Id) + 1, MachineId = machineId, Code = req.Code, ProductId = req.ProductId, ProductName = prod?.Name, Quantity = req.Quantity, Capacity = req.Capacity, LowStockThreshold = req.LowStockThreshold };
        _trays.Add(t);
        return Task.FromResult(t);
    }
    public Task<Tray> UpdateTrayAsync(int trayId, UpdateTrayRequest req)
    {
        var t = _trays.First(x => x.Id == trayId);
        var prod = _products.FirstOrDefault(p => p.Id == req.ProductId);
        t.ProductId = req.ProductId; t.ProductName = prod?.Name; t.Capacity = req.Capacity; t.LowStockThreshold = req.LowStockThreshold;
        return Task.FromResult(t);
    }

    public Task<List<AlertView>> GetAlertsAsync(bool? resolved = null, int? machineId = null, string? type = null) =>
        Task.FromResult(_alerts.Where(a =>
            (!resolved.HasValue || a.IsResolved == resolved.Value) &&
            (!machineId.HasValue || a.MachineId == machineId.Value) &&
            (string.IsNullOrEmpty(type) || a.Type == type)).ToList());

    public Task<AlertView> ResolveAlertAsync(int alertId)
    {
        var a = _alerts.First(x => x.Id == alertId);
        a.IsResolved = true; a.ResolvedAt = DateTimeOffset.Now;
        return Task.FromResult(a);
    }

    public Task<List<RestockSuggestion>> GetRestockSuggestionsAsync() => Task.FromResult(new List<RestockSuggestion>());
    public Task<List<StaffInfo>> GetStaffAsync() => Task.FromResult(new List<StaffInfo> { new() { Id = 2, Username = "staff1", FullName = "Nhân viên tiếp hàng 1" } });
    public Task<RestockTicketDetail> CreateRestockTicketAsync(CreateTicketRequest req) => throw new ApiException(HttpStatusCode.NotImplemented, "FAKE", "Chạy Server thật để tạo phiếu.");
    public Task<List<RestockTicketListItem>> GetRestockTicketsAsync(string? status = null, int? machineId = null) => Task.FromResult(new List<RestockTicketListItem>());
    public Task<RestockTicketDetail> GetRestockTicketAsync(int ticketId) => throw new ApiException(HttpStatusCode.NotFound, "NOT_FOUND", "Không có phiếu.");
    public Task<RestockTicketDetail> StartRestockTicketAsync(int ticketId) => throw new ApiException(HttpStatusCode.NotImplemented, "FAKE", "Chạy Server thật.");
    public Task<RestockTicketDetail> ConfirmRestockTicketAsync(int ticketId, ConfirmTicketRequest req) => throw new ApiException(HttpStatusCode.NotImplemented, "FAKE", "Chạy Server thật.");
    public Task<RestockTicketDetail> CancelRestockTicketAsync(int ticketId) => throw new ApiException(HttpStatusCode.NotImplemented, "FAKE", "Chạy Server thật.");
    public Task<PagedResult<OrderListItem>> GetOrdersAsync(DateTime? from = null, DateTime? to = null, string? status = null, int? machineId = null, int page = 1, int pageSize = 20) =>
        Task.FromResult(new PagedResult<OrderListItem> { Page = page, PageSize = pageSize, Total = 0 });
    public Task<OrderDetail> GetOrderAsync(int orderId) => throw new ApiException(HttpStatusCode.NotFound, "NOT_FOUND", "Không có đơn.");
    public Task<RevenueReport> GetRevenueReportAsync(DateTime? from = null, DateTime? to = null, string groupBy = "day") =>
        Task.FromResult(new RevenueReport { From = DateTime.Today.ToString("yyyy-MM-dd"), To = DateTime.Today.ToString("yyyy-MM-dd"), GroupBy = groupBy });
}
