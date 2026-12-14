using System.Globalization;
using DeviceSimulator.Config;
using DeviceSimulator.Controls;
using DeviceSimulator.Models;
using DeviceSimulator.Services;
using QRCoder;

namespace DeviceSimulator;

public sealed class MainForm : Form
{
    private static readonly CultureInfo ViCulture = new("vi-VN");

    private readonly DeviceConfig _config;
    private readonly MqttClientService _mqtt;

    // Trạng thái giao dịch hiện tại
    private TraysMessage? _currentTrays;
    private int? _activeOrderId;
    private string? _activeTrayCode;
    private int _activeAmount;
    private string _activeStatus = "IDLE";
    private DateTimeOffset? _expiresAt;
    private bool _isOrderBusy;

    // Header controls
    private readonly Label _lblMachineTitle = new();
    private readonly Label _lblMachineStatus = new();
    private readonly Label _lblConnection = new();
    private readonly Label _lblUpdatedAt = new();

    // Left panel (trays)
    private readonly FlowLayoutPanel _traysPanel = new();
    private readonly Label _lblTraysEmpty = new();

    // Right panel (order & QR)
    private readonly Label _lblOrderBanner = new();
    private readonly Label _lblOrderDetail = new();
    private readonly PictureBox _picQr = new();
    private readonly Label _lblQrText = new();
    private readonly Label _lblCountdown = new();
    private readonly ProgressBar _dispenseBar = new();
    private readonly Button _btnResetOrder = new();

    // Scenario panel (M2 & M3)
    private readonly Button _btnPaySuccess = new();
    private readonly Button _btnPayFail = new();
    private readonly Button _btnPayWrongAmount = new();
    private readonly CheckBox _chkJam = new();
    private readonly CheckBox _chkNoAck = new();
    private readonly Button _btnToggleNetwork = new();

    // Log panel
    private readonly TextBox _txtLog = new();
    private readonly System.Windows.Forms.Timer _countdownTimer = new();
    private readonly System.Windows.Forms.Timer _dispenseTimer = new();
    private int _dispenseProgress;

    public MainForm(DeviceConfig config)
    {
        _config = config;
        _mqtt = new MqttClientService(config);

        Text = $"Vending Machine Simulator — {config.MachineCode}";
        Size = new Size(1180, 780);
        MinimumSize = new Size(1020, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 250, 252);
        Font = new Font("Segoe UI", 9.5f);

        BuildUi();
        WireEvents();

        _countdownTimer.Interval = 500;
        _countdownTimer.Tick += OnCountdownTick;

        _dispenseTimer.Interval = 120;
        _dispenseTimer.Tick += OnDispenseTick;

        SetIdleState("Chọn một khay nước bên trái để bắt đầu mua hàng.");
    }

    private void BuildUi()
    {
        // ----- 1. Header -----
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(16, 8, 16, 8)
        };

        _lblMachineTitle.Text = $"MÁY BÁN NƯỚC {_config.MachineCode}";
        _lblMachineTitle.ForeColor = Color.White;
        _lblMachineTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        _lblMachineTitle.AutoSize = true;
        _lblMachineTitle.Location = new Point(16, 15);

        _lblMachineStatus.Text = "CHỜ DỮ LIỆU";
        _lblMachineStatus.ForeColor = Color.White;
        _lblMachineStatus.BackColor = Color.FromArgb(71, 85, 105);
        _lblMachineStatus.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblMachineStatus.AutoSize = true;
        _lblMachineStatus.Padding = new Padding(8, 4, 8, 4);
        _lblMachineStatus.Location = new Point(250, 16);

        _lblConnection.Text = "● Đang kết nối...";
        _lblConnection.ForeColor = Color.FromArgb(250, 204, 21);
        _lblConnection.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _lblConnection.AutoSize = true;
        _lblConnection.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _lblConnection.Location = new Point(header.Width - 260, 17);

        _lblUpdatedAt.Text = "";
        _lblUpdatedAt.ForeColor = Color.FromArgb(148, 163, 184);
        _lblUpdatedAt.Font = new Font("Segoe UI", 8.5f);
        _lblUpdatedAt.AutoSize = true;
        _lblUpdatedAt.Location = new Point(390, 19);

        header.Controls.AddRange(new Control[] { _lblMachineTitle, _lblMachineStatus, _lblUpdatedAt, _lblConnection });
        header.Resize += (_, _) =>
        {
            _lblConnection.Location = new Point(header.Width - _lblConnection.Width - 18, 17);
        };

        // ----- 2. Bottom MQTT Log -----
        var logPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 165,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(10, 6, 10, 8)
        };

        var logHeader = new Panel { Dock = DockStyle.Top, Height = 26 };
        var lblLogTitle = new Label
        {
            Text = "MQTT LOG (TX / RX / SYS)",
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(0, 4)
        };
        var btnClearLog = new Button
        {
            Text = "Xóa log",
            Width = 76,
            Height = 23,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.FromArgb(226, 232, 240),
            BackColor = Color.FromArgb(51, 65, 85),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(logHeader.Width - 78, 1)
        };
        btnClearLog.FlatAppearance.BorderSize = 0;
        btnClearLog.Click += (_, _) => _txtLog.Clear();
        logHeader.Controls.Add(lblLogTitle);
        logHeader.Controls.Add(btnClearLog);
        logHeader.Resize += (_, _) => btnClearLog.Location = new Point(logHeader.Width - btnClearLog.Width, 1);

        _txtLog.Dock = DockStyle.Fill;
        _txtLog.Multiline = true;
        _txtLog.ReadOnly = true;
        _txtLog.ScrollBars = ScrollBars.Vertical;
        _txtLog.BackColor = Color.FromArgb(2, 6, 23);
        _txtLog.ForeColor = Color.FromArgb(226, 232, 240);
        _txtLog.Font = new Font("Consolas", 9f);
        _txtLog.BorderStyle = BorderStyle.None;

        logPanel.Controls.Add(_txtLog);
        logPanel.Controls.Add(logHeader);

        // ----- 3. Right Column (Order + Scenario Controls) -----
        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 370,
            Padding = new Padding(10, 12, 14, 12),
            BackColor = Color.FromArgb(241, 245, 249)
        };

        var orderGroup = new GroupBox
        {
            Text = "Màn hình giao dịch",
            Dock = DockStyle.Top,
            Height = 356,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.White,
            Padding = new Padding(10)
        };

        _lblOrderBanner.Dock = DockStyle.Top;
        _lblOrderBanner.Height = 32;
        _lblOrderBanner.TextAlign = ContentAlignment.MiddleCenter;
        _lblOrderBanner.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _lblOrderBanner.ForeColor = Color.White;
        _lblOrderBanner.BackColor = Color.FromArgb(37, 99, 235);

        _lblOrderDetail.Dock = DockStyle.Top;
        _lblOrderDetail.Height = 46;
        _lblOrderDetail.TextAlign = ContentAlignment.MiddleCenter;
        _lblOrderDetail.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        _lblOrderDetail.ForeColor = Color.FromArgb(30, 41, 59);

        _picQr.Dock = DockStyle.Top;
        _picQr.Height = 140;
        _picQr.SizeMode = PictureBoxSizeMode.Zoom;
        _picQr.BackColor = Color.White;

        _lblQrText.Dock = DockStyle.Top;
        _lblQrText.Height = 20;
        _lblQrText.TextAlign = ContentAlignment.MiddleCenter;
        _lblQrText.Font = new Font("Consolas", 8.5f);
        _lblQrText.ForeColor = Color.FromArgb(100, 116, 139);

        _lblCountdown.Dock = DockStyle.Top;
        _lblCountdown.Height = 24;
        _lblCountdown.TextAlign = ContentAlignment.MiddleCenter;
        _lblCountdown.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _lblCountdown.ForeColor = Color.FromArgb(234, 88, 12);

        _dispenseBar.Dock = DockStyle.Top;
        _dispenseBar.Height = 14;
        _dispenseBar.Minimum = 0;
        _dispenseBar.Maximum = 100;
        _dispenseBar.Visible = false;

        _btnResetOrder.Text = "Xong / Chọn món khác";
        _btnResetOrder.Dock = DockStyle.Bottom;
        _btnResetOrder.Height = 32;
        _btnResetOrder.FlatStyle = FlatStyle.Flat;
        _btnResetOrder.BackColor = Color.FromArgb(226, 232, 240);
        _btnResetOrder.ForeColor = Color.FromArgb(15, 23, 42);
        _btnResetOrder.Visible = false;
        _btnResetOrder.Click += (_, _) => SetIdleState("Chọn một khay nước bên trái để bắt đầu mua hàng.");

        orderGroup.Controls.Add(_btnResetOrder);
        orderGroup.Controls.Add(_dispenseBar);
        orderGroup.Controls.Add(_lblCountdown);
        orderGroup.Controls.Add(_lblQrText);
        orderGroup.Controls.Add(_picQr);
        orderGroup.Controls.Add(_lblOrderDetail);
        orderGroup.Controls.Add(_lblOrderBanner);

        // Bảng điều khiển kịch bản (M2 & M3)
        var scenarioGroup = new GroupBox
        {
            Text = "Bảng điều khiển kịch bản (Giả lập)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.White,
            Padding = new Padding(10)
        };

        var scenarioFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        StyleActionButton(_btnPaySuccess, "Thanh toán THÀNH CÔNG", Color.FromArgb(22, 163, 74));
        StyleActionButton(_btnPayFail, "Thanh toán THẤT BẠI", Color.FromArgb(220, 38, 38));
        StyleActionButton(_btnPayWrongAmount, "Thanh toán SAI SỐ TIỀN (BR-06)", Color.FromArgb(217, 119, 6));

        _chkJam.Text = "Giả lập KẸT HÀNG khi nhả (JAMMED)";
        _chkJam.AutoSize = true;
        _chkJam.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        _chkJam.Margin = new Padding(2, 6, 2, 2);

        _chkNoAck.Text = "Giả lập KHÔNG phản hồi nhả (No ACK)";
        _chkNoAck.AutoSize = true;
        _chkNoAck.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        _chkNoAck.Margin = new Padding(2, 2, 2, 6);

        StyleActionButton(_btnToggleNetwork, "Ngắt mạng (giả lập OFFLINE)", Color.FromArgb(71, 85, 105));

        scenarioFlow.Controls.AddRange(new Control[]
        {
            _btnPaySuccess, _btnPayFail, _btnPayWrongAmount,
            _chkJam, _chkNoAck, _btnToggleNetwork
        });
        scenarioGroup.Controls.Add(scenarioFlow);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 10 };
        rightPanel.Controls.Add(scenarioGroup);
        rightPanel.Controls.Add(spacer);
        rightPanel.Controls.Add(orderGroup);

        // ----- 4. Left Main Area (Trays Grid) -----
        var leftPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };

        var lblGridTitle = new Label
        {
            Text = "Danh sách khay nước",
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        _lblTraysEmpty.Text = "Đang chờ danh sách khay từ Server (vending/" + _config.MachineCode + "/trays)...";
        _lblTraysEmpty.Dock = DockStyle.Top;
        _lblTraysEmpty.Height = 40;
        _lblTraysEmpty.ForeColor = Color.FromArgb(100, 116, 139);
        _lblTraysEmpty.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

        _traysPanel.Dock = DockStyle.Fill;
        _traysPanel.AutoScroll = true;
        _traysPanel.WrapContents = true;
        _traysPanel.FlowDirection = FlowDirection.LeftToRight;

        leftPanel.Controls.Add(_traysPanel);
        leftPanel.Controls.Add(_lblTraysEmpty);
        leftPanel.Controls.Add(lblGridTitle);

        // Thứ tự thêm vào Form cho Dock đúng
        Controls.Add(leftPanel);
        Controls.Add(rightPanel);
        Controls.Add(logPanel);
        Controls.Add(header);
    }

    private static void StyleActionButton(Button btn, string text, Color backColor)
    {
        btn.Text = text;
        btn.Width = 315;
        btn.Height = 32;
        btn.Margin = new Padding(2, 3, 2, 3);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = backColor;
        btn.ForeColor = Color.White;
        btn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        btn.Cursor = Cursors.Hand;
    }

    private void WireEvents()
    {
        Load += async (_, _) => await _mqtt.StartAsync();
        FormClosing += async (_, _) =>
        {
            _countdownTimer.Stop();
            _dispenseTimer.Stop();
            await _mqtt.DisposeAsync();
        };

        _mqtt.ConnectionChanged += (connected, text) => OnUi(() =>
        {
            _lblConnection.Text = (connected ? "● " : "○ ") + text;
            _lblConnection.ForeColor = connected ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113);
            _btnToggleNetwork.Text = _mqtt.IsNetworkCut ? "Kết nối lại MQTT" : "Ngắt mạng (giả lập OFFLINE)";
            _btnToggleNetwork.BackColor = _mqtt.IsNetworkCut ? Color.FromArgb(37, 99, 235) : Color.FromArgb(71, 85, 105);
            UpdateScenarioButtons();
        });

        _mqtt.TraysReceived += trays => OnUi(() =>
        {
            _currentTrays = trays;
            RenderTrays();
        });

        _mqtt.OrderStatusReceived += msg => OnUi(() => HandleOrderStatus(msg));
        _mqtt.DispenseCommandReceived += cmd => OnUi(() => _ = HandleDispenseCommandAsync(cmd));
        _mqtt.LogAdded += (dir, text) => OnUi(() => AppendLog(dir, text));
        _mqtt.RequestTimedOut += reqId => OnUi(() =>
        {
            if (_isOrderBusy && _activeStatus is "CREATING" or "PENDING_PAYMENT" or "PAID" or "DISPENSING")
            {
                ShowTerminalState("KHÔNG CÓ PHẢN HỒI", Color.FromArgb(220, 38, 38),
                    $"Đã gửi lại 3 lần (requestId={reqId[..8]}...) nhưng Server không phản hồi.");
            }
        });

        _btnPaySuccess.Click += async (_, _) => await TriggerPaymentAsync("SUCCESS", _activeAmount);
        _btnPayFail.Click += async (_, _) => await TriggerPaymentAsync("FAILED", _activeAmount);
        _btnPayWrongAmount.Click += async (_, _) => await TriggerPaymentAsync("SUCCESS", Math.Max(0, _activeAmount - 1000));

        _btnToggleNetwork.Click += async (_, _) =>
        {
            _btnToggleNetwork.Enabled = false;
            try
            {
                if (_mqtt.IsNetworkCut)
                    await _mqtt.ReconnectAsync();
                else
                    await _mqtt.DisconnectSimulatedAsync();
            }
            finally
            {
                _btnToggleNetwork.Enabled = true;
            }
        };
    }

    // ---------- Trays rendering ----------

    private void RenderTrays()
    {
        if (_currentTrays == null) return;

        var status = _currentTrays.MachineStatus;
        _lblMachineStatus.Text = status;
        _lblMachineStatus.BackColor = status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase)
            ? Color.FromArgb(22, 163, 74)
            : Color.FromArgb(217, 119, 6);
        _lblUpdatedAt.Text = $"Cập nhật: {_currentTrays.UpdatedAt:HH:mm:ss dd/MM/yyyy}";
        _lblTraysEmpty.Visible = _currentTrays.Trays.Count == 0;
        if (_currentTrays.Trays.Count == 0)
            _lblTraysEmpty.Text = "Máy chưa có khay nào.";

        _traysPanel.SuspendLayout();
        foreach (Control c in _traysPanel.Controls)
            c.Dispose();
        _traysPanel.Controls.Clear();

        foreach (var tray in _currentTrays.Trays)
        {
            var card = new TrayCardControl(tray, status, _isOrderBusy);
            card.TrayClicked += OnTrayClicked;
            _traysPanel.Controls.Add(card);
        }
        _traysPanel.ResumeLayout();
    }

    private async void OnTrayClicked(TrayItem tray)
    {
        if (_isOrderBusy || !_mqtt.IsConnected)
            return;

        _mqtt.ResetOrderTracking();
        _isOrderBusy = true;
        _activeOrderId = null;
        _activeTrayCode = tray.TrayCode;
        _activeAmount = tray.Product?.Price ?? 0;
        _activeStatus = "CREATING";
        _expiresAt = null;

        _lblOrderBanner.Text = "ĐANG TẠO ĐƠN...";
        _lblOrderBanner.BackColor = Color.FromArgb(37, 99, 235);
        _lblOrderDetail.Text = $"Khay {tray.TrayCode} — {tray.Product?.Name}\nĐang gửi yêu cầu lên Server...";
        ClearQr();
        _lblCountdown.Text = "";
        _dispenseBar.Visible = false;
        _btnResetOrder.Visible = false;

        RenderTrays();
        UpdateScenarioButtons();

        await _mqtt.SendOrderCreateAsync(tray.TrayCode);
    }

    // ---------- Order lifecycle ----------

    private void HandleOrderStatus(OrderStatusMessage msg)
    {
        // Trường hợp yêu cầu bị từ chối (có error)
        if (msg.Error != null)
        {
            ShowTerminalState($"LỖI: {msg.Error.Code}", Color.FromArgb(220, 38, 38), msg.Error.Message);
            return;
        }

        if (msg.OrderId.HasValue)
            _activeOrderId = msg.OrderId.Value;

        if (msg.Amount.HasValue)
            _activeAmount = msg.Amount.Value;

        var status = msg.Status ?? "";
        _activeStatus = status;

        switch (status)
        {
            case "PENDING_PAYMENT":
                _isOrderBusy = true;
                _expiresAt = msg.ExpiresAt;
                _lblOrderBanner.Text = "CHỜ THANH TOÁN (QR)";
                _lblOrderBanner.BackColor = Color.FromArgb(37, 99, 235);
                _lblOrderDetail.Text = $"Đơn #{_activeOrderId} — Khay {_activeTrayCode}\nSố tiền: {string.Format(ViCulture, "{0:N0} đ", _activeAmount)}";
                RenderQr(msg.QrContent);
                _dispenseBar.Visible = false;
                _btnResetOrder.Visible = false;
                UpdateCountdownText();
                _countdownTimer.Start();
                break;

            case "PAID":
                _countdownTimer.Stop();
                _lblCountdown.Text = "";
                ClearQr();
                _lblOrderBanner.Text = "ĐÃ THANH TOÁN";
                _lblOrderBanner.BackColor = Color.FromArgb(2, 132, 199);
                _lblOrderDetail.Text = $"Đơn #{_activeOrderId} đã thanh toán thành công.\nĐang chờ lệnh nhả hàng...";
                break;

            case "DISPENSING":
                _lblOrderBanner.Text = "ĐANG NHẢ HÀNG...";
                _lblOrderBanner.BackColor = Color.FromArgb(14, 116, 144);
                _lblOrderDetail.Text = $"Đơn #{_activeOrderId} — Đang đẩy chai ở khay {_activeTrayCode}...";
                StartDispenseAnimation();
                break;

            case "COMPLETED":
                _dispenseTimer.Stop();
                _dispenseBar.Value = 100;
                ShowTerminalState("HOÀN TẤT — MỜI LẤY NƯỚC", Color.FromArgb(22, 163, 74),
                    $"Đơn #{_activeOrderId} thành công. Cảm ơn quý khách!");
                break;

            case "PAYMENT_FAILED":
                _countdownTimer.Stop();
                ShowTerminalState("THANH TOÁN THẤT BẠI", Color.FromArgb(220, 38, 38),
                    $"Đơn #{_activeOrderId} thanh toán thất bại hoặc sai số tiền.");
                break;

            case "EXPIRED":
                _countdownTimer.Stop();
                ShowTerminalState("ĐƠN ĐÃ HẾT HẠN", Color.FromArgb(217, 119, 6),
                    $"Đơn #{_activeOrderId} quá thời gian thanh toán (120 giây).");
                break;

            case "DISPENSE_FAILED":
                _dispenseTimer.Stop();
                _lblOrderBanner.Text = "NHẢ HÀNG THẤT BẠI";
                _lblOrderBanner.BackColor = Color.FromArgb(220, 38, 38);
                _lblOrderDetail.Text = $"Đơn #{_activeOrderId} nhả hàng lỗi. Đang xử lý hoàn tiền...";
                break;

            case "REFUNDED":
                _dispenseTimer.Stop();
                var reasonText = msg.Reason switch
                {
                    "JAMMED" => "Kẹt hàng tại khay",
                    "DISPENSE_TIMEOUT" => "Quá 30s không nhận kết quả nhả",
                    "DEVICE_NO_ACK" => "Quá 60s máy không phản hồi lệnh nhả",
                    _ => msg.Reason ?? "Lỗi nhả hàng"
                };
                var refundAmt = msg.RefundAmount ?? _activeAmount;
                ShowTerminalState("ĐÃ HOÀN TIỀN", Color.FromArgb(180, 83, 9),
                    $"Đơn #{_activeOrderId} đã hoàn {string.Format(ViCulture, "{0:N0} đ", refundAmt)}.\nLý do: {reasonText}.");
                break;
        }

        UpdateScenarioButtons();
        RenderTrays();
    }

    private async Task HandleDispenseCommandAsync(DispenseCommandMessage cmd)
    {
        if (_chkNoAck.Checked)
        {
            AppendLog("SYS", $"[Kịch bản No ACK] Bỏ qua lệnh nhả hàng cho đơn #{cmd.OrderId} khay {cmd.TrayCode}.");
            return;
        }

        _activeOrderId = cmd.OrderId;
        _activeTrayCode = cmd.TrayCode;
        await _mqtt.SendDispenseStartedAsync(cmd.OrderId);
    }

    private async Task TriggerPaymentAsync(string result, int amount)
    {
        if (!_activeOrderId.HasValue || _activeStatus != "PENDING_PAYMENT" || !_mqtt.IsConnected)
            return;

        _btnPaySuccess.Enabled = false;
        _btnPayFail.Enabled = false;
        _btnPayWrongAmount.Enabled = false;

        await _mqtt.SendPaymentCallbackAsync(_activeOrderId.Value, amount, result);
    }

    // ---------- Timers & Animations ----------

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        if (!_expiresAt.HasValue || _activeStatus != "PENDING_PAYMENT")
        {
            _countdownTimer.Stop();
            return;
        }

        var remaining = _expiresAt.Value - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            _countdownTimer.Stop();
            _activeStatus = "EXPIRED";
            ShowTerminalState("ĐÃ HẾT THỜI GIAN THANH TOÁN", Color.FromArgb(217, 119, 6),
                $"Đơn #{_activeOrderId} hết hạn sau 120 giây. Vui lòng chọn lại.");
            return;
        }

        UpdateCountdownText();
    }

    private void UpdateCountdownText()
    {
        if (!_expiresAt.HasValue) return;
        var remaining = _expiresAt.Value - DateTimeOffset.UtcNow;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        _lblCountdown.Text = $"Hết hạn sau: {(int)remaining.TotalMinutes:D2}:{remaining.Seconds:D2}";
    }

    private void StartDispenseAnimation()
    {
        _dispenseProgress = 0;
        _dispenseBar.Value = 0;
        _dispenseBar.Visible = true;
        _dispenseTimer.Start();
    }

    private async void OnDispenseTick(object? sender, EventArgs e)
    {
        _dispenseProgress = Math.Min(100, _dispenseProgress + 6);
        _dispenseBar.Value = _dispenseProgress;

        if (_dispenseProgress >= 100)
        {
            _dispenseTimer.Stop();
            if (_activeOrderId.HasValue && !string.IsNullOrEmpty(_activeTrayCode))
            {
                var result = _chkJam.Checked ? "JAMMED" : "OK";
                await _mqtt.SendDispenseResultAsync(_activeOrderId.Value, _activeTrayCode, result);
            }
        }
    }

    // ---------- UI State Helpers ----------

    private void SetIdleState(string message)
    {
        _countdownTimer.Stop();
        _dispenseTimer.Stop();
        _mqtt.ResetOrderTracking();

        _isOrderBusy = false;
        _activeOrderId = null;
        _activeTrayCode = null;
        _activeAmount = 0;
        _activeStatus = "IDLE";
        _expiresAt = null;

        _lblOrderBanner.Text = "SẴN SÀNG";
        _lblOrderBanner.BackColor = Color.FromArgb(37, 99, 235);
        _lblOrderDetail.Text = message;
        ClearQr();
        _lblCountdown.Text = "";
        _dispenseBar.Visible = false;
        _btnResetOrder.Visible = false;

        UpdateScenarioButtons();
        RenderTrays();
    }

    private void ShowTerminalState(string title, Color bannerColor, string detail)
    {
        _countdownTimer.Stop();
        _dispenseTimer.Stop();
        _isOrderBusy = false;

        _lblOrderBanner.Text = title;
        _lblOrderBanner.BackColor = bannerColor;
        _lblOrderDetail.Text = detail;
        ClearQr();
        _lblCountdown.Text = "";
        _dispenseBar.Visible = false;
        _btnResetOrder.Visible = true;

        UpdateScenarioButtons();
        RenderTrays();
    }

    private void UpdateScenarioButtons()
    {
        var canPay = _mqtt.IsConnected && _isOrderBusy && _activeOrderId.HasValue && _activeStatus == "PENDING_PAYMENT";
        _btnPaySuccess.Enabled = canPay;
        _btnPayFail.Enabled = canPay;
        _btnPayWrongAmount.Enabled = canPay;
    }

    private void RenderQr(string? content)
    {
        ClearQr();
        if (string.IsNullOrWhiteSpace(content)) return;

        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
            var qr = new BitmapByteQRCode(data);
            var bytes = qr.GetGraphic(6);
            using var ms = new MemoryStream(bytes);
            using var temp = Image.FromStream(ms);
            _picQr.Image = new Bitmap(temp);
            _lblQrText.Text = content;
        }
        catch (Exception ex)
        {
            _lblQrText.Text = content;
            AppendLog("ERR", $"Không vẽ được mã QR: {ex.Message}");
        }
    }

    private void ClearQr()
    {
        var old = _picQr.Image;
        _picQr.Image = null;
        old?.Dispose();
        _lblQrText.Text = "";
    }

    private void AppendLog(string dir, string text)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] [{dir,-3}] {text}{Environment.NewLine}";
        _txtLog.AppendText(line);
        if (_txtLog.TextLength > 30000)
        {
            _txtLog.Text = _txtLog.Text[^15000..];
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
        }
    }

    private void OnUi(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
            BeginInvoke(action);
        else
            action();
    }
}
