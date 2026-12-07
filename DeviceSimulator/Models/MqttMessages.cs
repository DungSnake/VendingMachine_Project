namespace DeviceSimulator.Models;

// ---------- Payload Device -> Server ----------

public class HeartbeatMessage
{
    public string MachineCode { get; set; } = "";
    public DateTimeOffset SentAt { get; set; }
}

public class LwtStatusMessage
{
    public bool Online { get; set; }
}

public class CreateOrderMessage
{
    public string RequestId { get; set; } = "";
    public string MachineCode { get; set; } = "";
    public string TrayCode { get; set; } = "";
}

public class PaymentCallbackMessage
{
    public string RequestId { get; set; } = "";
    public int OrderId { get; set; }
    public string TransactionCode { get; set; } = "";
    public int Amount { get; set; }
    public string Result { get; set; } = "";
}

public class DispenseStartedMessage
{
    public string RequestId { get; set; } = "";
    public int OrderId { get; set; }
}

public class DispenseResultMessage
{
    public string RequestId { get; set; } = "";
    public int OrderId { get; set; }
    public string TrayCode { get; set; } = "";
    public string Result { get; set; } = "";
}

// ---------- Payload Server -> Device ----------

public class TraysMessage
{
    public string MachineCode { get; set; } = "";
    public string MachineStatus { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public List<TrayItem> Trays { get; set; } = new();
}

public class TrayItem
{
    public string TrayCode { get; set; } = "";
    public TrayProductInfo? Product { get; set; }
    public int Quantity { get; set; }
    public bool Available { get; set; }
}

public class TrayProductInfo
{
    public string Name { get; set; } = "";
    public int VolumeMl { get; set; }
    public int Price { get; set; }
    public string? ImageUrl { get; set; }
}

public record ErrorInfo(string Code, string Message);

public class OrderStatusMessage
{
    public string? RequestId { get; set; }
    public int? OrderId { get; set; }
    public string? Status { get; set; }
    public int? Amount { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? QrContent { get; set; }
    public string? Reason { get; set; }
    public int? RefundAmount { get; set; }
    public ErrorInfo? Error { get; set; }
}

public class DispenseCommandMessage
{
    public int OrderId { get; set; }
    public string TrayCode { get; set; } = "";
}
