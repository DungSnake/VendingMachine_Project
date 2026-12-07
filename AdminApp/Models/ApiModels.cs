using System.Net;

namespace AdminApp.Models;

// ---------- Error handling ----------

public class FieldError
{
    public string Field { get; set; } = "";
    public string Message { get; set; } = "";
}

public class ApiErrorBody
{
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public List<FieldError>? Details { get; set; }
}

public class ApiErrorEnvelope
{
    public ApiErrorBody? Error { get; set; }
}

public sealed class ApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public string Code { get; }
    public List<FieldError> Details { get; }

    public ApiException(HttpStatusCode statusCode, string code, string message, List<FieldError>? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Details = details ?? new();
    }
}

// ---------- Auth ----------

public class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public class UserInfo
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
}

public class LoginResponse
{
    public string Token { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public UserInfo User { get; set; } = new();
}

// ---------- Products ----------

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int VolumeMl { get; set; }
    public int Price { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ProductRequest
{
    public string Name { get; set; } = "";
    public int VolumeMl { get; set; }
    public int Price { get; set; }
    public string? ImageUrl { get; set; }
}

public class ActiveRequest
{
    public bool IsActive { get; set; }
}

// ---------- Machines & Trays ----------

public class MachineView
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset? LastHeartbeat { get; set; }
    public string Connection { get; set; } = "";
}

public class CreateMachineRequest
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Location { get; set; }
}

public class UpdateMachineRequest
{
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public string Status { get; set; } = "ACTIVE";
}

public class Tray
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public string Code { get; set; } = "";
    public int? ProductId { get; set; }
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public int Capacity { get; set; }
    public int LowStockThreshold { get; set; }
}

public class CreateTrayRequest
{
    public string Code { get; set; } = "";
    public int? ProductId { get; set; }
    public int Quantity { get; set; }
    public int Capacity { get; set; }
    public int LowStockThreshold { get; set; } = 2;
}

public class UpdateTrayRequest
{
    public int? ProductId { get; set; }
    public int Capacity { get; set; }
    public int LowStockThreshold { get; set; }
}

// ---------- Alerts ----------

public class AlertView
{
    public int? Id { get; set; }
    public int MachineId { get; set; }
    public int? TrayId { get; set; }
    public string Type { get; set; } = "";
    public string Message { get; set; } = "";
    public bool IsResolved { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public int? ResolvedBy { get; set; }
    public bool? Virtual { get; set; }
}

// ---------- Restock ----------

public class RestockSuggestionTray
{
    public int TrayId { get; set; }
    public string TrayCode { get; set; } = "";
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public int Capacity { get; set; }
    public int PlannedQty { get; set; }
}

public class RestockSuggestion
{
    public int MachineId { get; set; }
    public string MachineCode { get; set; } = "";
    public int OutOfStockTrays { get; set; }
    public int LowStockTrays { get; set; }
    public List<RestockSuggestionTray> Trays { get; set; } = new();
}

public class StaffInfo
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public override string ToString() => $"{FullName} ({Username})";
}

public class RestockTicketListItem
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public string MachineCode { get; set; } = "";
    public int? StaffId { get; set; }
    public string? StaffName { get; set; }
    public string Status { get; set; } = "";
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int ItemCount { get; set; }
}

public class RestockItemView
{
    public int TrayId { get; set; }
    public string TrayCode { get; set; } = "";
    public string? ProductName { get; set; }
    public int PlannedQty { get; set; }
    public int? ActualQty { get; set; }
    public int Quantity { get; set; }
    public int Capacity { get; set; }
}

public class RestockTicketDetail : RestockTicketListItem
{
    public List<RestockItemView> Items { get; set; } = new();
}

public class CreateTicketRequest
{
    public int MachineId { get; set; }
    public int? StaffId { get; set; }
    public string? Note { get; set; }
}

public class ConfirmItemRequest
{
    public int TrayId { get; set; }
    public int ActualQty { get; set; }
}

public class ConfirmTicketRequest
{
    public List<ConfirmItemRequest> Items { get; set; } = new();
}

// ---------- Orders ----------

public class OrderListItem
{
    public int Id { get; set; }
    public string MachineCode { get; set; } = "";
    public string TrayCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Amount { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public class PaymentInfo
{
    public string Status { get; set; } = "";
    public string Method { get; set; } = "";
    public string? TransactionCode { get; set; }
    public int Amount { get; set; }
}

public class RefundInfo
{
    public string Status { get; set; } = "";
    public int Amount { get; set; }
    public string Reason { get; set; } = "";
}

public class OrderDetail : OrderListItem
{
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? DispenseStartedAt { get; set; }
    public PaymentInfo? Payment { get; set; }
    public RefundInfo? Refund { get; set; }
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public long Total { get; set; }
}

// ---------- Reports ----------

public class RevenueRow
{
    public string Key { get; set; } = "";
    public long Orders { get; set; }
    public long Revenue { get; set; }
}

public class RevenueReport
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string GroupBy { get; set; } = "";
    public long TotalRevenue { get; set; }
    public long TotalOrders { get; set; }
    public long RefundedAmount { get; set; }
    public List<RevenueRow> Rows { get; set; } = new();
}
