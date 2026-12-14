using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class RestockView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly bool _isAdmin;
    private readonly Action _onUnauthorized;

    // Admin suggestions
    private DataGridView? _suggestionsGrid;
    private ComboBox? _cboStaff;
    private TextBox? _txtNote;

    // Tickets list & detail
    private readonly ComboBox _cboStatus = new();
    private readonly DataGridView _ticketsGrid;
    private readonly DataGridView _itemsGrid;
    private readonly Label _lblDetailTitle = new();
    private readonly Button _btnStart;
    private readonly Button _btnConfirm;
    private readonly Button _btnCancel;

    private List<RestockSuggestion> _suggestions = new();
    private List<StaffInfo> _staff = new();
    private List<RestockTicketListItem> _tickets = new();
    private RestockTicketDetail? _selectedDetail;

    public RestockView(IApiClient api, bool isAdmin, Action onUnauthorized)
    {
        _api = api;
        _isAdmin = isAdmin;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        var outerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = _isAdmin ? 200 : 1
        };

        // ----- Panel 1 (Admin only): Gợi ý tiếp hàng & tạo phiếu -----
        if (_isAdmin)
        {
            var sugBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
            sugBar.Controls.Add(new Label
            {
                Text = "Gợi ý tiếp hàng (khẩn nhất ở trên)",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                AutoSize = true,
                Padding = new Padding(0, 7, 12, 0)
            });

            _cboStaff = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
            _txtNote = new TextBox { PlaceholderText = "Ghi chú phiếu...", Width = 180 };
            var btnCreate = UiHelpers.CreateButton("+ Tạo phiếu cho máy chọn", Color.FromArgb(37, 99, 235), 185);
            btnCreate.Click += async (_, _) => await CreateTicketFromSuggestionAsync();

            sugBar.Controls.AddRange(new Control[] { new Label { Text = "Giao cho:", AutoSize = true, Padding = new Padding(0, 7, 4, 0) }, _cboStaff, _txtNote, btnCreate });

            _suggestionsGrid = UiHelpers.CreateGrid();
            _suggestionsGrid.Columns.AddRange(
                UiHelpers.Col("Máy", nameof(SuggestionRow.MachineCode), 70),
                UiHelpers.Col("Khay hết hàng", nameof(SuggestionRow.OutOfStockTrays), 100),
                UiHelpers.Col("Khay sắp hết", nameof(SuggestionRow.LowStockTrays), 100),
                UiHelpers.Col("Chi tiết khay cần châm", nameof(SuggestionRow.Summary), 320)
            );

            outerSplit.Panel1.Controls.Add(_suggestionsGrid);
            outerSplit.Panel1.Controls.Add(sugBar);
        }
        else
        {
            outerSplit.Panel1Collapsed = true;
        }

        // ----- Panel 2: Danh sách phiếu + Chi tiết phiếu -----
        var innerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 520
        };

        // Left: Tickets list
        var listBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40 };
        listBar.Controls.Add(new Label
        {
            Text = _isAdmin ? "Danh sách phiếu tiếp hàng" : "Phiếu tiếp hàng của tôi",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(0, 7, 10, 0)
        });

        _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboStatus.Width = 130;
        _cboStatus.Items.AddRange(new object[] { "Tất cả", "OPEN", "IN_PROGRESS", "DONE", "CANCELLED" });
        _cboStatus.SelectedIndex = 0;
        _cboStatus.SelectedIndexChanged += async (_, _) => await LoadTicketsAsync();

        var btnRefresh = UiHelpers.CreateButton("Làm mới", Color.FromArgb(71, 85, 105), 90);
        btnRefresh.Click += async (_, _) => await RefreshDataAsync();

        listBar.Controls.AddRange(new Control[] { _cboStatus, btnRefresh });

        _ticketsGrid = UiHelpers.CreateGrid();
        _ticketsGrid.Columns.AddRange(
            UiHelpers.Col("ID", nameof(TicketRow.Id), 45),
            UiHelpers.Col("Máy", nameof(TicketRow.MachineCode), 60),
            UiHelpers.Col("Nhân viên", nameof(TicketRow.StaffName), 120),
            UiHelpers.Col("Trạng thái", nameof(TicketRow.Status), 95),
            UiHelpers.Col("Số khay", nameof(TicketRow.ItemCount), 60),
            UiHelpers.Col("Ngày tạo", nameof(TicketRow.CreatedAtText), 120)
        );
        _ticketsGrid.SelectionChanged += async (_, _) => await LoadSelectedTicketDetailAsync();

        innerSplit.Panel1.Controls.Add(_ticketsGrid);
        innerSplit.Panel1.Controls.Add(listBar);

        // Right: Ticket items & actions
        var detailTop = new Panel { Dock = DockStyle.Top, Height = 76 };
        _lblDetailTitle.Dock = DockStyle.Top;
        _lblDetailTitle.Height = 28;
        _lblDetailTitle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _lblDetailTitle.Text = "Chi tiết phiếu: (chọn một phiếu bên trái)";

        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, WrapContents = false };
        _btnStart = UiHelpers.CreateButton("Nhận phiếu", Color.FromArgb(14, 116, 144), 98);
        _btnConfirm = UiHelpers.CreateButton("Xác nhận châm", Color.FromArgb(22, 163, 74), 122);
        _btnCancel = UiHelpers.CreateButton("Hủy phiếu", Color.FromArgb(220, 38, 38), 86);
        _btnCancel.Visible = _isAdmin;

        _btnStart.Click += async (_, _) => await StartTicketAsync();
        _btnConfirm.Click += async (_, _) => await ConfirmTicketAsync();
        _btnCancel.Click += async (_, _) => await CancelTicketAsync();
        actionBar.Controls.AddRange(new Control[] { _btnStart, _btnConfirm, _btnCancel });

        detailTop.Controls.Add(actionBar);
        detailTop.Controls.Add(_lblDetailTitle);

        _itemsGrid = UiHelpers.CreateGrid();
        _itemsGrid.ReadOnly = false;
        var colCode = UiHelpers.Col("Khay", nameof(ItemEditRow.TrayCode), 55); colCode.ReadOnly = true;
        var colProd = UiHelpers.Col("Sản phẩm", nameof(ItemEditRow.ProductName), 130); colProd.ReadOnly = true;
        var colQty = UiHelpers.Col("Hiện có", nameof(ItemEditRow.Quantity), 65); colQty.ReadOnly = true;
        var colCap = UiHelpers.Col("Sức chứa", nameof(ItemEditRow.Capacity), 70); colCap.ReadOnly = true;
        var colPlan = UiHelpers.Col("Dự kiến", nameof(ItemEditRow.PlannedQty), 65); colPlan.ReadOnly = true;
        var colAct = UiHelpers.Col("Thực tế châm (sửa)", nameof(ItemEditRow.ActualQtyInput), 105);
        colAct.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
        _itemsGrid.Columns.AddRange(colCode, colProd, colQty, colCap, colPlan, colAct);

        innerSplit.Panel2.Controls.Add(_itemsGrid);
        innerSplit.Panel2.Controls.Add(detailTop);

        outerSplit.Panel2.Controls.Add(innerSplit);
        Controls.Add(outerSplit);
        UpdateActionButtons();
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            if (_isAdmin)
            {
                _suggestions = await _api.GetRestockSuggestionsAsync();
                _suggestionsGrid!.DataSource = _suggestions.Select(s => new SuggestionRow(s)).ToList();

                _staff = await _api.GetStaffAsync();
                _cboStaff!.Items.Clear();
                foreach (var st in _staff) _cboStaff.Items.Add(st);
                if (_cboStaff.Items.Count > 0) _cboStaff.SelectedIndex = 0;
            }
            await LoadTicketsAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task LoadTicketsAsync()
    {
        try
        {
            var prevId = _selectedDetail?.Id;
            string? status = _cboStatus.SelectedIndex > 0 ? _cboStatus.SelectedItem?.ToString() : null;
            _tickets = await _api.GetRestockTicketsAsync(status);
            _ticketsGrid.DataSource = _tickets.Select(t => new TicketRow(t)).ToList();

            if (prevId.HasValue)
            {
                var idx = _tickets.FindIndex(t => t.Id == prevId.Value);
                if (idx >= 0 && idx < _ticketsGrid.Rows.Count)
                    _ticketsGrid.Rows[idx].Selected = true;
            }
            await LoadSelectedTicketDetailAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task LoadSelectedTicketDetailAsync()
    {
        if (_ticketsGrid.CurrentRow?.DataBoundItem is not TicketRow row)
        {
            _selectedDetail = null;
            _lblDetailTitle.Text = "Chi tiết phiếu: (chưa chọn)";
            _itemsGrid.DataSource = null;
            UpdateActionButtons();
            return;
        }

        try
        {
            _selectedDetail = await _api.GetRestockTicketAsync(row.Id);
            _lblDetailTitle.Text = $"Phiếu #{_selectedDetail.Id} — Máy {_selectedDetail.MachineCode} — {_selectedDetail.Status}" +
                (string.IsNullOrEmpty(_selectedDetail.Note) ? "" : $" ({_selectedDetail.Note})");
            _itemsGrid.DataSource = _selectedDetail.Items.Select(i => new ItemEditRow(i)).ToList();
            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task CreateTicketFromSuggestionAsync()
    {
        if (_suggestionsGrid?.CurrentRow?.DataBoundItem is not SuggestionRow row)
        {
            MessageBox.Show(this, "Vui lòng chọn một máy trong bảng gợi ý.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var staff = _cboStaff?.SelectedItem as StaffInfo;
        try
        {
            await _api.CreateRestockTicketAsync(new CreateTicketRequest
            {
                MachineId = row.MachineId,
                StaffId = staff?.Id,
                Note = string.IsNullOrWhiteSpace(_txtNote?.Text) ? null : _txtNote.Text.Trim()
            });
            if (_txtNote != null) _txtNote.Clear();
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task StartTicketAsync()
    {
        if (_selectedDetail == null) return;
        try
        {
            await _api.StartRestockTicketAsync(_selectedDetail.Id);
            await LoadTicketsAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task ConfirmTicketAsync()
    {
        if (_selectedDetail == null) return;
        _itemsGrid.EndEdit();

        if (_itemsGrid.DataSource is not List<ItemEditRow> rows || rows.Count == 0)
            return;

        var items = new List<ConfirmItemRequest>();
        foreach (var r in rows)
        {
            if (!int.TryParse(r.ActualQtyInput?.Trim(), out var qty) || qty < 0)
            {
                MessageBox.Show(this, $"Số lượng thực tế của khay {r.TrayCode} không hợp lệ.", "Lỗi nhập liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            items.Add(new ConfirmItemRequest { TrayId = r.TrayId, ActualQty = qty });
        }

        try
        {
            await _api.ConfirmRestockTicketAsync(_selectedDetail.Id, new ConfirmTicketRequest { Items = items });
            MessageBox.Show(this, $"Đã xác nhận phiếu #{_selectedDetail.Id}. Tồn kho và cảnh báo đã được cập nhật.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task CancelTicketAsync()
    {
        if (_selectedDetail == null) return;
        if (MessageBox.Show(this, $"Bạn có chắc muốn hủy phiếu #{_selectedDetail.Id}?",
                "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            await _api.CancelRestockTicketAsync(_selectedDetail.Id);
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private void UpdateActionButtons()
    {
        var st = _selectedDetail?.Status;
        _btnStart.Enabled = st == "OPEN";
        _btnConfirm.Enabled = st == "IN_PROGRESS";
        _btnCancel.Enabled = _isAdmin && st is "OPEN" or "IN_PROGRESS";
        _itemsGrid.Columns[^1].ReadOnly = st != "IN_PROGRESS";
    }

    private sealed class SuggestionRow
    {
        public int MachineId { get; }
        public string MachineCode { get; }
        public int OutOfStockTrays { get; }
        public int LowStockTrays { get; }
        public string Summary { get; }

        public SuggestionRow(RestockSuggestion s)
        {
            MachineId = s.MachineId; MachineCode = s.MachineCode;
            OutOfStockTrays = s.OutOfStockTrays; LowStockTrays = s.LowStockTrays;
            Summary = string.Join(", ", s.Trays.Select(t => $"{t.TrayCode} ({t.Quantity}/{t.Capacity}, +{t.PlannedQty})"));
        }
    }

    private sealed class TicketRow
    {
        public int Id { get; }
        public string MachineCode { get; }
        public string StaffName { get; }
        public string Status { get; }
        public int ItemCount { get; }
        public string CreatedAtText { get; }

        public TicketRow(RestockTicketListItem t)
        {
            Id = t.Id; MachineCode = t.MachineCode; StaffName = t.StaffName ?? "(Chưa gán)";
            Status = t.Status; ItemCount = t.ItemCount; CreatedAtText = UiHelpers.FormatTime(t.CreatedAt);
        }
    }

    private sealed class ItemEditRow
    {
        public int TrayId { get; }
        public string TrayCode { get; }
        public string ProductName { get; }
        public int Quantity { get; }
        public int Capacity { get; }
        public int PlannedQty { get; }
        public string ActualQtyInput { get; set; }

        public ItemEditRow(RestockItemView i)
        {
            TrayId = i.TrayId; TrayCode = i.TrayCode; ProductName = i.ProductName ?? "";
            Quantity = i.Quantity; Capacity = i.Capacity; PlannedQty = i.PlannedQty;
            ActualQtyInput = (i.ActualQty ?? i.PlannedQty).ToString();
        }
    }
}
