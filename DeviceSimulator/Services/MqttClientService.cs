using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using DeviceSimulator.Config;
using DeviceSimulator.Models;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Extensions.ManagedClient;
using MQTTnet.Packets;
using MQTTnet.Protocol;

namespace DeviceSimulator.Services;

/// <summary>
/// Quản lý kết nối MQTT của Device Simulator:
/// - ClientId = MachineCode (BR-19), LWT trên vending/{m}/status (BR-12)
/// - Heartbeat ngay khi kết nối và định kỳ 15 giây (QoS 0)
/// - Tự gửi lại yêu cầu sau 5 giây, tối đa 3 lần nếu chưa nhận phản hồi cùng requestId (File 02, M3)
/// - Bỏ qua trạng thái trùng (orderId + status) khi QoS 1 giao lặp (API.md A2)
/// </summary>
public sealed class MqttClientService : IAsyncDisposable
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private const int MaxRetries = 3;

    private readonly DeviceConfig _config;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pendingRetries = new();
    private readonly object _dedupeLock = new();

    private IManagedMqttClient? _client;
    private ManagedMqttClientOptions? _options;
    private CancellationTokenSource? _heartbeatCts;
    private Task? _heartbeatTask;
    private bool _isDisconnectedByUser;
    private (int OrderId, string Status)? _lastAppliedStatus;

    public string MachineCode => _config.MachineCode;
    public bool IsConnected => _client?.IsConnected ?? false;
    public bool IsNetworkCut => _isDisconnectedByUser;

    public event Action<bool, string>? ConnectionChanged;
    public event Action<TraysMessage>? TraysReceived;
    public event Action<OrderStatusMessage>? OrderStatusReceived;
    public event Action<DispenseCommandMessage>? DispenseCommandReceived;
    public event Action<string, string>? LogAdded; // (direction: TX/RX/SYS/ERR, text)
    public event Action<string>? RequestTimedOut;  // requestId hết 3 lần thử lại

    public MqttClientService(DeviceConfig config)
    {
        _config = config;
    }

    public async Task StartAsync()
    {
        if (string.IsNullOrWhiteSpace(_config.MqttUsername) || string.IsNullOrWhiteSpace(_config.MqttPassword))
        {
            Log("ERR", "Thiếu Mqtt:Username hoặc Mqtt:Password trong appsettings.Local.json. Chưa thể kết nối broker.");
            ConnectionChanged?.Invoke(false, "Thiếu cấu hình MQTT");
            return;
        }

        var lwtPayload = JsonSerializer.Serialize(new LwtStatusMessage { Online = false }, JsonDefaults.Options);

        var clientOptions = new MqttClientOptionsBuilder()
            .WithTcpServer(_config.MqttHost, _config.MqttPort)
            .WithClientId(_config.MachineCode)
            .WithCredentials(_config.MqttUsername, _config.MqttPassword)
            .WithCleanSession()
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithWillTopic($"vending/{_config.MachineCode}/status")
            .WithWillPayload(lwtPayload)
            .WithWillQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .WithWillRetain(false)
            .Build();

        _options = new ManagedMqttClientOptionsBuilder()
            .WithAutoReconnectDelay(TimeSpan.FromSeconds(5))
            .WithClientOptions(clientOptions)
            .Build();

        var client = new MqttFactory().CreateManagedMqttClient();
        client.ConnectedAsync += OnConnectedAsync;
        client.DisconnectedAsync += OnDisconnectedAsync;
        client.ConnectingFailedAsync += OnConnectingFailedAsync;
        client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;

        _client = client;

        await client.SubscribeAsync(new[]
        {
            Filter($"vending/{_config.MachineCode}/trays"),
            Filter($"vending/{_config.MachineCode}/order/status"),
            Filter($"vending/{_config.MachineCode}/dispense/command")
        });

        _isDisconnectedByUser = false;
        Log("SYS", $"Đang kết nối MQTT {_config.MqttHost}:{_config.MqttPort} (ClientId={_config.MachineCode})...");
        await client.StartAsync(_options);
    }

    public async Task DisconnectSimulatedAsync()
    {
        _isDisconnectedByUser = true;
        StopHeartbeatLoop();
        CancelAllPendingRetries();

        if (_client != null)
        {
            // Gửi trạng thái offline trước khi ngắt để mô phỏng mất kết nối ngay trên AdminApp
            if (_client.IsConnected)
            {
                await PublishRawAsync($"vending/{_config.MachineCode}/status",
                    JsonSerializer.Serialize(new LwtStatusMessage { Online = false }, JsonDefaults.Options),
                    MqttQualityOfServiceLevel.AtLeastOnce);
                await Task.Delay(150);
            }
            await _client.StopAsync();
        }

        Log("SYS", "Đã ngắt kết nối mạng (giả lập).");
        ConnectionChanged?.Invoke(false, "Đã ngắt mạng (giả lập)");
    }

    public async Task ReconnectAsync()
    {
        if (_client == null || _options == null)
        {
            await StartAsync();
            return;
        }

        _isDisconnectedByUser = false;
        Log("SYS", "Đang kết nối lại MQTT...");
        ConnectionChanged?.Invoke(false, "Đang kết nối lại...");
        await _client.StartAsync(_options);
    }

    // ---------- Publish các yêu cầu mua hàng (kèm retry 5s x 3 lần) ----------

    public Task<string> SendOrderCreateAsync(string trayCode)
    {
        var requestId = Guid.NewGuid().ToString();
        var msg = new CreateOrderMessage
        {
            RequestId = requestId,
            MachineCode = _config.MachineCode,
            TrayCode = trayCode
        };
        return PublishWithRetryAsync($"vending/{_config.MachineCode}/order/create", requestId, msg);
    }

    public Task<string> SendPaymentCallbackAsync(int orderId, int amount, string result, string? transactionCode = null)
    {
        var requestId = Guid.NewGuid().ToString();
        var txn = transactionCode ?? $"TXN-{_config.MachineCode}-{NowVietnam():yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var msg = new PaymentCallbackMessage
        {
            RequestId = requestId,
            OrderId = orderId,
            TransactionCode = txn,
            Amount = amount,
            Result = result
        };
        return PublishWithRetryAsync($"vending/{_config.MachineCode}/payment/callback", requestId, msg);
    }

    public Task<string> SendDispenseStartedAsync(int orderId)
    {
        var requestId = Guid.NewGuid().ToString();
        var msg = new DispenseStartedMessage
        {
            RequestId = requestId,
            OrderId = orderId
        };
        return PublishWithRetryAsync($"vending/{_config.MachineCode}/dispense/started", requestId, msg);
    }

    public Task<string> SendDispenseResultAsync(int orderId, string trayCode, string result)
    {
        var requestId = Guid.NewGuid().ToString();
        var msg = new DispenseResultMessage
        {
            RequestId = requestId,
            OrderId = orderId,
            TrayCode = trayCode,
            Result = result
        };
        return PublishWithRetryAsync($"vending/{_config.MachineCode}/dispense/result", requestId, msg);
    }

    public void ResetOrderTracking()
    {
        CancelAllPendingRetries();
        lock (_dedupeLock)
        {
            _lastAppliedStatus = null;
        }
    }

    // ---------- Internal MQTT handlers ----------

    private async Task OnConnectedAsync(MqttClientConnectedEventArgs e)
    {
        Log("SYS", $"Đã kết nối broker MQTT ({_config.MqttHost}:{_config.MqttPort}).");
        ConnectionChanged?.Invoke(true, "Đã kết nối");

        // Gửi ngay một heartbeat khi kết nối xong (API.md A3 & File 02 mục 3)
        await PublishHeartbeatAsync();
        StartHeartbeatLoop();
    }

    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        StopHeartbeatLoop();
        if (!_isDisconnectedByUser)
        {
            Log("SYS", $"Mất kết nối broker ({e.Reason}). Đang tự kết nối lại sau 5 giây...");
            ConnectionChanged?.Invoke(false, "Mất kết nối (đang thử lại...)");
        }
        return Task.CompletedTask;
    }

    private Task OnConnectingFailedAsync(ConnectingFailedEventArgs e)
    {
        if (!_isDisconnectedByUser)
        {
            Log("ERR", $"Kết nối broker thất bại: {e.Exception?.Message}");
            ConnectionChanged?.Invoke(false, "Không kết nối được broker");
        }
        return Task.CompletedTask;
    }

    private Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var topic = e.ApplicationMessage.Topic;
        var payload = e.ApplicationMessage.PayloadSegment.Count > 0
            ? Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment)
            : "";

        Log("RX", $"{topic}  {payload}");

        try
        {
            if (topic == $"vending/{_config.MachineCode}/trays")
            {
                var trays = JsonSerializer.Deserialize<TraysMessage>(payload, JsonDefaults.Options);
                if (trays != null)
                    TraysReceived?.Invoke(trays);
            }
            else if (topic == $"vending/{_config.MachineCode}/order/status")
            {
                var status = JsonSerializer.Deserialize<OrderStatusMessage>(payload, JsonDefaults.Options);
                if (status != null)
                    HandleOrderStatus(status);
            }
            else if (topic == $"vending/{_config.MachineCode}/dispense/command")
            {
                var cmd = JsonSerializer.Deserialize<DispenseCommandMessage>(payload, JsonDefaults.Options);
                if (cmd != null)
                    DispenseCommandReceived?.Invoke(cmd);
            }
        }
        catch (Exception ex)
        {
            Log("ERR", $"Lỗi đọc JSON từ {topic}: {ex.Message}");
        }

        return Task.CompletedTask;
    }

    private void HandleOrderStatus(OrderStatusMessage msg)
    {
        // Hủy retry nếu nhận được phản hồi khớp requestId
        if (!string.IsNullOrEmpty(msg.RequestId))
            CancelPendingRetry(msg.RequestId);

        // Chống xử lý trùng QoS 1 bằng cặp (orderId, status) — chỉ áp dụng khi không có error
        if (msg.Error == null && msg.OrderId.HasValue && !string.IsNullOrEmpty(msg.Status))
        {
            var key = (msg.OrderId.Value, msg.Status);
            lock (_dedupeLock)
            {
                if (_lastAppliedStatus == key)
                {
                    Log("SYS", $"Bỏ qua order/status trùng (orderId={key.Item1}, status={key.Item2}).");
                    return;
                }
                _lastAppliedStatus = key;
            }
        }

        OrderStatusReceived?.Invoke(msg);
    }

    // ---------- Heartbeat ----------

    private void StartHeartbeatLoop()
    {
        StopHeartbeatLoop();
        var cts = new CancellationTokenSource();
        _heartbeatCts = cts;
        _heartbeatTask = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(HeartbeatInterval);
            try
            {
                while (await timer.WaitForNextTickAsync(cts.Token))
                {
                    if (IsConnected && !_isDisconnectedByUser)
                        await PublishHeartbeatAsync();
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    private void StopHeartbeatLoop()
    {
        try { _heartbeatCts?.Cancel(); } catch { }
        _heartbeatCts?.Dispose();
        _heartbeatCts = null;
    }

    private Task PublishHeartbeatAsync()
    {
        var hb = new HeartbeatMessage
        {
            MachineCode = _config.MachineCode,
            SentAt = NowVietnam()
        };
        var json = JsonSerializer.Serialize(hb, JsonDefaults.Options);
        return PublishRawAsync($"vending/{_config.MachineCode}/heartbeat", json, MqttQualityOfServiceLevel.AtMostOnce, logPayload: false);
    }

    // ---------- Publish + Retry (5s x 3) ----------

    private async Task<string> PublishWithRetryAsync<T>(string topic, string requestId, T body)
    {
        var json = JsonSerializer.Serialize(body, JsonDefaults.Options);
        var cts = new CancellationTokenSource();
        _pendingRetries[requestId] = cts;

        await PublishRawAsync(topic, json, MqttQualityOfServiceLevel.AtLeastOnce);

        _ = Task.Run(async () =>
        {
            try
            {
                for (int attempt = 1; attempt <= MaxRetries; attempt++)
                {
                    await Task.Delay(RetryDelay, cts.Token);
                    if (cts.IsCancellationRequested) return;

                    Log("SYS", $"Chưa có phản hồi cho requestId={requestId[..8]}..., gửi lại lần {attempt}/{MaxRetries}");
                    await PublishRawAsync(topic, json, MqttQualityOfServiceLevel.AtLeastOnce);
                }

                // Chờ thêm 1 nhịp sau lần gửi lại cuối
                await Task.Delay(RetryDelay, cts.Token);
                if (!cts.IsCancellationRequested)
                {
                    CancelPendingRetry(requestId);
                    Log("ERR", $"Hết thời gian chờ phản hồi (requestId={requestId[..8]}...).");
                    RequestTimedOut?.Invoke(requestId);
                }
            }
            catch (OperationCanceledException) { }
        });

        return requestId;
    }

    private async Task PublishRawAsync(string topic, string payload, MqttQualityOfServiceLevel qos, bool logPayload = true)
    {
        if (_client == null)
        {
            Log("ERR", $"Chưa khởi tạo MQTT client, không thể gửi {topic}");
            return;
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(qos)
            .Build();

        await _client.EnqueueAsync(message);
        if (logPayload)
            Log("TX", $"{topic}  {payload}");
    }

    private void CancelPendingRetry(string requestId)
    {
        if (_pendingRetries.TryRemove(requestId, out var cts))
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }
    }

    private void CancelAllPendingRetries()
    {
        foreach (var key in _pendingRetries.Keys.ToList())
            CancelPendingRetry(key);
    }

    private static MqttTopicFilter Filter(string topic) =>
        new MqttTopicFilterBuilder()
            .WithTopic(topic)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

    private static DateTimeOffset NowVietnam() => DateTimeOffset.UtcNow.ToOffset(VietnamOffset);

    private void Log(string dir, string text) => LogAdded?.Invoke(dir, text);

    public async ValueTask DisposeAsync()
    {
        StopHeartbeatLoop();
        CancelAllPendingRetries();
        if (_client != null)
        {
            try { await _client.StopAsync(); } catch { }
            _client.Dispose();
            _client = null;
        }
        if (_heartbeatTask != null)
        {
            try { await _heartbeatTask; } catch { }
        }
    }
}
