using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class OrdersView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly Action _onUnauthorized;

    private readonly DateTimePicker _dtFrom = new();
    private readonly DateTimePicker _dtTo = new();
    private readonly ComboBox _cboStatus = new();
    private readonly ComboBox _cboMachine = new();
    private readonly DataGridView _grid;
    private readonly TextBox _txtDetail = new();
    private readonly Label _lblPage = new();
    private readonly Button _btnPrev;
    private readonly Button _btnNext;

    private List<MachineView> _machines = new();
    private int _page = 1;
    private const int PageSize = 20;
    private long _total;

    private sealed record MachineOpt(int? Id, string Label) { public override string ToString() => Label; }

    public OrdersView(IApiClient api, Action onUnauthorized)
    {
        _api = api;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        // Filter bar
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false };

        _dtFrom.Format = DateTimePickerFormat.Short; _dtFrom.Width = 105; _dtFrom.Value = DateTime.Today.AddDays(-7);
        _dtTo.Format = DateTimePickerFormat.Short; _dtTo.Width = 105; _dtTo.Value = DateTime.Today;

        _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboStatus.Width = 145;
        _cboStatus.Items.AddRange(new object[]
        {
            "Tất cả trạng thái", "PENDING_PAYMENT", "PAID", "DISPENSING",
            "COMPLETED", "PAYMENT_FAILED", "EXPIRED", "DISPENSE_FAILED", "REFUNDED"
        });
        _cboStatus.SelectedIndex = 0;

        _cboMachine.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboMachine.Width = 135;
        _cboMachine.Items.Add(new MachineOpt(null, "Tất cả máy"));
        _cboMachine.SelectedIndex = 0;

        var btnSearch = UiHelpers.CreateButton("Tìm kiếm", Color.FromArgb(37, 99, 235), 95);
        btnSearch.Click += async (_, _) => { _page = 1; await LoadOrdersAsync(); };

        bar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Từ:", AutoSize = true, Padding = new Padding(0, 7, 2, 0) }, _dtFrom,
            new Label { Text = "Đến:", AutoSize = true, Padding = new Padding(4, 7, 2, 0) }, _dtTo,
            _cboStatus, _cboMachine, btnSearch
        });

        // Pager bar
        var pager = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 6, 0, 0) };
        _btnPrev = UiHelpers.CreateButton("← Trang trước", Color.FromArgb(71, 85, 105), 115);
        _btnNext = UiHelpers.CreateButton("Trang sau →", Color.FromArgb(71, 85, 105), 115);
        _lblPage.AutoSize = true;
        _lblPage.Padding = new Padding(8, 7, 8, 0);
        _btnPrev.Click += async (_, _) => { if (_page > 1) { _page--; await LoadOrdersAsync(); } };
        _btnNext.Click += async (_, _) => { if (_page * PageSize < _total) { _page++; await LoadOrdersAsync(); } };
        pager.Controls.AddRange(new Control[] { _btnPrev, _btnNext, _lblPage });

        // Split: Grid + Detail
        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 660 };

        _grid = UiHelpers.CreateGrid();
        _grid.Columns.AddRange(
            UiHelpers.Col("ID", nameof(OrderRow.Id), 50),
            UiHelpers.Col("Máy", nameof(OrderRow.MachineCode), 60),
            UiHelpers.Col("Khay", nameof(OrderRow.TrayCode), 55),
            UiHelpers.Col("Sản phẩm", nameof(OrderRow.ProductName), 130),
            UiHelpers.Col("Số tiền", nameof(OrderRow.AmountText), 90),
            UiHelpers.Col("Trạng thái", nameof(OrderRow.Status), 115),
            UiHelpers.Col("Tạo lúc", nameof(OrderRow.CreatedAtText), 130)
        );
        _grid.SelectionChanged += async (_, _) => await LoadDetailAsync();

        _txtDetail.Dock = DockStyle.Fill;
        _txtDetail.Multiline = true;
        _txtDetail.ReadOnly = true;
        _txtDetail.ScrollBars = ScrollBars.Vertical;
        _txtDetail.BackColor = Color.White;
        _txtDetail.Font = new Font("Consolas", 9.5f);
        _txtDetail.Text = "Chọn một đơn hàng để xem chi tiết thanh toán & hoàn tiền.";

        split.Panel1.Controls.Add(_grid);
        split.Panel2.Controls.Add(_txtDetail);

        Controls.Add(split);
        Controls.Add(pager);
        Controls.Add(bar);
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            _machines = await _api.GetMachinesAsync();
            _cboMachine.Items.Clear();
            _cboMachine.Items.Add(new MachineOpt(null, "Tất cả máy"));
            foreach (var m in _machines)
                _cboMachine.Items.Add(new MachineOpt(m.Id, $"{m.Code} — {m.Name}"));
            _cboMachine.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
            return;
        }
        _page = 1;
        await LoadOrdersAsync();
    }

    private async Task LoadOrdersAsync()
    {
        try
        {
            string? status = _cboStatus.SelectedIndex > 0 ? _cboStatus.SelectedItem?.ToString() : null;
            int? machineId = (_cboMachine.SelectedItem as MachineOpt)?.Id;

            var res = await _api.GetOrdersAsync(_dtFrom.Value.Date, _dtTo.Value.Date, status, machineId, _page, PageSize);
            _total = res.Total;
            _grid.DataSource = res.Items.Select(o => new OrderRow(o)).ToList();

            var totalPages = Math.Max(1, (int)Math.Ceiling(_total / (double)PageSize));
            _lblPage.Text = $"Trang {_page} / {totalPages}  (Tổng: {_total} đơn)";
            _btnPrev.Enabled = _page > 1;
            _btnNext.Enabled = _page < totalPages;
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task LoadDetailAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not OrderRow row)
            return;

        try
        {
            var d = await _api.GetOrderAsync(row.Id);
            var lines = new List<string>
            {
                $"ĐƠN HÀNG #{d.Id}",
                $"==============================",
                $"Máy / Khay : {d.MachineCode} — {d.TrayCode}",
                $"Sản phẩm   : {d.ProductName}",
                $"Số tiền    : {UiHelpers.FormatVnd(d.Amount)}",
                $"Trạng thái : {d.Status}",
                $"Tạo lúc    : {UiHelpers.FormatTime(d.CreatedAt)}",
                $"Hết hạn    : {UiHelpers.FormatTime(d.ExpiresAt)}",
                $"Thanh toán : {UiHelpers.FormatTime(d.PaidAt)}",
                $"Bắt đầu nhả: {UiHelpers.FormatTime(d.DispenseStartedAt)}",
                $"Hoàn tất   : {UiHelpers.FormatTime(d.CompletedAt)}",
                ""
            };

            if (d.Payment != null)
            {
                lines.Add("THANH TOÁN:");
                lines.Add($"  Trạng thái : {d.Payment.Status}");
                lines.Add($"  Phương thức: {d.Payment.Method}");
                lines.Add($"  Mã giao dịch: {d.Payment.TransactionCode ?? "—"}");
                lines.Add($"  Số tiền    : {UiHelpers.FormatVnd(d.Payment.Amount)}");
                lines.Add("");
            }

            if (d.Refund != null)
            {
                lines.Add("HOÀN TIỀN:");
                lines.Add($"  Trạng thái : {d.Refund.Status}");
                lines.Add($"  Số tiền    : {UiHelpers.FormatVnd(d.Refund.Amount)}");
                lines.Add($"  Lý do      : {d.Refund.Reason}");
            }

            _txtDetail.Text = string.Join(Environment.NewLine, lines);
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private sealed class OrderRow
    {
        public int Id { get; }
        public string MachineCode { get; }
        public string TrayCode { get; }
        public string ProductName { get; }
        public string AmountText { get; }
        public string Status { get; }
        public string CreatedAtText { get; }

        public OrderRow(OrderListItem o)
        {
            Id = o.Id; MachineCode = o.MachineCode; TrayCode = o.TrayCode;
            ProductName = o.ProductName; AmountText = UiHelpers.FormatVnd(o.Amount);
            Status = o.Status; CreatedAtText = UiHelpers.FormatTime(o.CreatedAt);
        }
    }
}
