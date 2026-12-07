using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class MachinesView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly bool _isAdmin;
    private readonly Action _onUnauthorized;

    private readonly DataGridView _machinesGrid;
    private readonly DataGridView _traysGrid;
    private readonly Label _lblSelectedMachine = new();

    private List<MachineView> _machines = new();
    private List<Tray> _trays = new();
    private List<Product> _products = new();

    public MachinesView(IApiClient api, bool isAdmin, Action onUnauthorized)
    {
        _api = api;
        _isAdmin = isAdmin;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 240
        };

        // ----- Top: Machines -----
        var topToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42 };
        var lblM = new Label
        {
            Text = "Danh sách máy",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(0, 7, 16, 0)
        };
        topToolbar.Controls.Add(lblM);

        if (_isAdmin)
        {
            var btnAddM = UiHelpers.CreateButton("+ Thêm máy", Color.FromArgb(37, 99, 235), 115);
            var btnEditM = UiHelpers.CreateButton("Sửa máy", Color.FromArgb(14, 116, 144), 95);
            btnAddM.Click += async (_, _) => await OpenMachineDialogAsync(null);
            btnEditM.Click += async (_, _) =>
            {
                var m = SelectedMachine();
                if (m != null) await OpenMachineDialogAsync(m);
            };
            topToolbar.Controls.AddRange(new Control[] { btnAddM, btnEditM });
        }

        var btnRefresh = UiHelpers.CreateButton("Làm mới", Color.FromArgb(71, 85, 105), 95);
        btnRefresh.Click += async (_, _) => await RefreshDataAsync();
        topToolbar.Controls.Add(btnRefresh);

        _machinesGrid = UiHelpers.CreateGrid();
        _machinesGrid.Columns.AddRange(
            UiHelpers.Col("Mã máy", nameof(MachineRow.Code), 70),
            UiHelpers.Col("Tên máy", nameof(MachineRow.Name), 150),
            UiHelpers.Col("Vị trí", nameof(MachineRow.Location), 180),
            UiHelpers.Col("Trạng thái", nameof(MachineRow.Status), 100),
            UiHelpers.Col("Kết nối", nameof(MachineRow.Connection), 90),
            UiHelpers.Col("Heartbeat cuối", nameof(MachineRow.LastHeartbeatText), 140)
        );
        _machinesGrid.SelectionChanged += async (_, _) => await LoadTraysForSelectedAsync();
        _machinesGrid.CellFormatting += (_, e) =>
        {
            if (_machinesGrid.Columns[e.ColumnIndex].DataPropertyName == nameof(MachineRow.Connection) && e.Value is string s)
            {
                e.CellStyle!.ForeColor = s == "ONLINE" ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
                e.CellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            }
        };

        split.Panel1.Controls.Add(_machinesGrid);
        split.Panel1.Controls.Add(topToolbar);

        // ----- Bottom: Trays -----
        var botToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 6, 0, 0) };
        _lblSelectedMachine.Text = "Khay của máy:";
        _lblSelectedMachine.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        _lblSelectedMachine.AutoSize = true;
        _lblSelectedMachine.Padding = new Padding(0, 6, 16, 0);
        botToolbar.Controls.Add(_lblSelectedMachine);

        if (_isAdmin)
        {
            var btnAddT = UiHelpers.CreateButton("+ Thêm khay", Color.FromArgb(37, 99, 235), 115);
            var btnEditT = UiHelpers.CreateButton("Gán SP / Sửa khay", Color.FromArgb(14, 116, 144), 145);
            btnAddT.Click += async (_, _) => await OpenTrayDialogAsync(null);
            btnEditT.Click += async (_, _) =>
            {
                var t = SelectedTray();
                if (t != null) await OpenTrayDialogAsync(t);
            };
            botToolbar.Controls.AddRange(new Control[] { btnAddT, btnEditT });
        }

        _traysGrid = UiHelpers.CreateGrid();
        _traysGrid.Columns.AddRange(
            UiHelpers.Col("Mã khay", nameof(Tray.Code), 75),
            UiHelpers.Col("Sản phẩm", nameof(Tray.ProductName), 180),
            UiHelpers.Col("Tồn kho", nameof(Tray.Quantity), 80),
            UiHelpers.Col("Sức chứa", nameof(Tray.Capacity), 80),
            UiHelpers.Col("Ngưỡng cảnh báo", nameof(Tray.LowStockThreshold), 110)
        );

        split.Panel2.Controls.Add(_traysGrid);
        split.Panel2.Controls.Add(botToolbar);

        Controls.Add(split);
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            var prevId = SelectedMachine()?.Id;
            _machines = await _api.GetMachinesAsync();
            _products = await _api.GetProductsAsync();

            _machinesGrid.DataSource = _machines.Select(m => new MachineRow(m)).ToList();

            if (prevId.HasValue)
            {
                var idx = _machines.FindIndex(m => m.Id == prevId.Value);
                if (idx >= 0 && idx < _machinesGrid.Rows.Count)
                    _machinesGrid.Rows[idx].Selected = true;
            }

            await LoadTraysForSelectedAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private async Task LoadTraysForSelectedAsync()
    {
        var m = SelectedMachine();
        if (m == null)
        {
            _lblSelectedMachine.Text = "Khay của máy: (chưa chọn)";
            _trays = new();
            _traysGrid.DataSource = null;
            return;
        }

        _lblSelectedMachine.Text = $"Khay của máy {m.Code} — {m.Name}:";
        try
        {
            _trays = await _api.GetTraysAsync(m.Id);
            _traysGrid.DataSource = _trays;
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private MachineView? SelectedMachine() =>
        _machinesGrid.CurrentRow?.DataBoundItem is MachineRow r
            ? _machines.FirstOrDefault(m => m.Id == r.Id)
            : null;

    private Tray? SelectedTray() => _traysGrid.CurrentRow?.DataBoundItem as Tray;

    private async Task OpenMachineDialogAsync(MachineView? existing)
    {
        using var dlg = new MachineDialog(_api, existing);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await RefreshDataAsync();
    }

    private async Task OpenTrayDialogAsync(Tray? existing)
    {
        var m = SelectedMachine();
        if (m == null) return;
        using var dlg = new TrayDialog(_api, m.Id, existing, _products);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await LoadTraysForSelectedAsync();
    }

    private sealed class MachineRow
    {
        public int Id { get; }
        public string Code { get; }
        public string Name { get; }
        public string Location { get; }
        public string Status { get; }
        public string Connection { get; }
        public string LastHeartbeatText { get; }

        public MachineRow(MachineView m)
        {
            Id = m.Id; Code = m.Code; Name = m.Name; Location = m.Location ?? "";
            Status = m.Status; Connection = m.Connection;
            LastHeartbeatText = UiHelpers.FormatTime(m.LastHeartbeat);
        }
    }

    private sealed class MachineDialog : Form
    {
        private readonly IApiClient _api;
        private readonly MachineView? _existing;
        private readonly ErrorProvider _ep = new();
        private readonly TextBox _txtCode = new();
        private readonly TextBox _txtName = new();
        private readonly TextBox _txtLoc = new();
        private readonly ComboBox _cboStatus = new();
        private readonly Label _lblErr = new();
        private readonly Dictionary<string, Control> _fields;

        public MachineDialog(IApiClient api, MachineView? existing)
        {
            _api = api; _existing = existing;
            _ep.ContainerControl = this;
            Text = existing == null ? "Thêm máy mới" : $"Sửa máy {existing.Code}";
            Size = new Size(430, 310);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; BackColor = Color.White;

            var tbl = new TableLayoutPanel { Dock = DockStyle.Top, Height = 175, ColumnCount = 2, RowCount = 4, Padding = new Padding(16, 14, 26, 4) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _txtCode.Dock = DockStyle.Fill; _txtName.Dock = DockStyle.Fill; _txtLoc.Dock = DockStyle.Fill;
            _cboStatus.Dock = DockStyle.Fill; _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStatus.Items.AddRange(new object[] { "ACTIVE", "MAINTENANCE" });

            if (existing != null)
            {
                _txtCode.Text = existing.Code; _txtCode.ReadOnly = true;
                _txtName.Text = existing.Name;
                _txtLoc.Text = existing.Location ?? "";
                _cboStatus.SelectedItem = existing.Status;
            }
            else
            {
                _cboStatus.SelectedItem = "ACTIVE";
                _cboStatus.Enabled = false;
            }

            tbl.Controls.Add(new Label { Text = "Mã máy:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            tbl.Controls.Add(_txtCode, 1, 0);
            tbl.Controls.Add(new Label { Text = "Tên máy:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            tbl.Controls.Add(_txtName, 1, 1);
            tbl.Controls.Add(new Label { Text = "Vị trí:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
            tbl.Controls.Add(_txtLoc, 1, 2);
            tbl.Controls.Add(new Label { Text = "Trạng thái:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
            tbl.Controls.Add(_cboStatus, 1, 3);

            _fields = new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = _txtCode, ["name"] = _txtName, ["location"] = _txtLoc, ["status"] = _cboStatus
            };

            _lblErr.Dock = DockStyle.Top; _lblErr.Height = 40; _lblErr.Padding = new Padding(16, 2, 16, 2);
            _lblErr.ForeColor = Color.FromArgb(220, 38, 38); _lblErr.Visible = false;

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 16, 6) };
            var btnCancel = UiHelpers.CreateButton("Hủy", Color.FromArgb(100, 116, 139), 85);
            var btnSave = UiHelpers.CreateButton("Lưu", Color.FromArgb(37, 99, 235), 90);
            btnCancel.Click += (_, _) => Close();
            btnSave.Click += async (_, _) => await SaveAsync(btnSave);
            btnPanel.Controls.AddRange(new Control[] { btnCancel, btnSave });

            Controls.Add(_lblErr); Controls.Add(tbl); Controls.Add(btnPanel);
        }

        private async Task SaveAsync(Button btn)
        {
            UiHelpers.ClearFieldErrors(_ep, _fields, _lblErr);
            btn.Enabled = false;
            try
            {
                if (_existing == null)
                    await _api.CreateMachineAsync(new CreateMachineRequest { Code = _txtCode.Text.Trim(), Name = _txtName.Text.Trim(), Location = _txtLoc.Text.Trim() });
                else
                    await _api.UpdateMachineAsync(_existing.Id, new UpdateMachineRequest { Name = _txtName.Text.Trim(), Location = _txtLoc.Text.Trim(), Status = _cboStatus.SelectedItem?.ToString() ?? "ACTIVE" });

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (ApiException ex) { UiHelpers.ApplyFieldErrors(_ep, _fields, ex, _lblErr); }
            finally { btn.Enabled = true; }
        }
    }

    private sealed class TrayDialog : Form
    {
        private readonly IApiClient _api;
        private readonly int _machineId;
        private readonly Tray? _existing;
        private readonly ErrorProvider _ep = new();
        private readonly TextBox _txtCode = new();
        private readonly ComboBox _cboProduct = new();
        private readonly TextBox _txtQty = new();
        private readonly TextBox _txtCap = new();
        private readonly TextBox _txtLow = new();
        private readonly Label _lblErr = new();
        private readonly Dictionary<string, Control> _fields;

        private sealed record ProductOption(int? Id, string Label) { public override string ToString() => Label; }

        public TrayDialog(IApiClient api, int machineId, Tray? existing, List<Product> products)
        {
            _api = api; _machineId = machineId; _existing = existing;
            _ep.ContainerControl = this;
            Text = existing == null ? "Thêm khay mới" : $"Sửa khay {existing.Code}";
            Size = new Size(440, 345);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; BackColor = Color.White;

            var tbl = new TableLayoutPanel { Dock = DockStyle.Top, Height = 210, ColumnCount = 2, RowCount = 5, Padding = new Padding(16, 14, 26, 4) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _txtCode.Dock = DockStyle.Fill; _txtQty.Dock = DockStyle.Fill; _txtCap.Dock = DockStyle.Fill; _txtLow.Dock = DockStyle.Fill;
            _cboProduct.Dock = DockStyle.Fill; _cboProduct.DropDownStyle = ComboBoxStyle.DropDownList;

            _cboProduct.Items.Add(new ProductOption(null, "(Chưa gán sản phẩm)"));
            foreach (var p in products)
                _cboProduct.Items.Add(new ProductOption(p.Id, $"{p.Name} ({p.VolumeMl}ml — {UiHelpers.FormatVnd(p.Price)}){(p.IsActive ? "" : " [Ngừng]")}"));
            _cboProduct.SelectedIndex = 0;

            if (existing != null)
            {
                _txtCode.Text = existing.Code; _txtCode.ReadOnly = true;
                _txtQty.Text = existing.Quantity.ToString(); _txtQty.ReadOnly = true;
                _txtCap.Text = existing.Capacity.ToString();
                _txtLow.Text = existing.LowStockThreshold.ToString();
                for (int i = 0; i < _cboProduct.Items.Count; i++)
                    if (_cboProduct.Items[i] is ProductOption opt && opt.Id == existing.ProductId)
                        _cboProduct.SelectedIndex = i;
            }
            else
            {
                _txtQty.Text = "0"; _txtCap.Text = "10"; _txtLow.Text = "2";
            }

            tbl.Controls.Add(new Label { Text = "Mã khay:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            tbl.Controls.Add(_txtCode, 1, 0);
            tbl.Controls.Add(new Label { Text = "Sản phẩm:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            tbl.Controls.Add(_cboProduct, 1, 1);
            tbl.Controls.Add(new Label { Text = "Số chai ban đầu:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
            tbl.Controls.Add(_txtQty, 1, 2);
            tbl.Controls.Add(new Label { Text = "Sức chứa (1-30):", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
            tbl.Controls.Add(_txtCap, 1, 3);
            tbl.Controls.Add(new Label { Text = "Ngưỡng sắp hết:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
            tbl.Controls.Add(_txtLow, 1, 4);

            _fields = new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = _txtCode, ["productId"] = _cboProduct, ["quantity"] = _txtQty,
                ["capacity"] = _txtCap, ["lowStockThreshold"] = _txtLow
            };

            _lblErr.Dock = DockStyle.Top; _lblErr.Height = 40; _lblErr.Padding = new Padding(16, 2, 16, 2);
            _lblErr.ForeColor = Color.FromArgb(220, 38, 38); _lblErr.Visible = false;

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 16, 6) };
            var btnCancel = UiHelpers.CreateButton("Hủy", Color.FromArgb(100, 116, 139), 85);
            var btnSave = UiHelpers.CreateButton("Lưu", Color.FromArgb(37, 99, 235), 90);
            btnCancel.Click += (_, _) => Close();
            btnSave.Click += async (_, _) => await SaveAsync(btnSave);
            btnPanel.Controls.AddRange(new Control[] { btnCancel, btnSave });

            Controls.Add(_lblErr); Controls.Add(tbl); Controls.Add(btnPanel);
        }

        private async Task SaveAsync(Button btn)
        {
            UiHelpers.ClearFieldErrors(_ep, _fields, _lblErr);
            int.TryParse(_txtQty.Text.Trim(), out var qty);
            int.TryParse(_txtCap.Text.Trim(), out var cap);
            int.TryParse(_txtLow.Text.Trim(), out var low);
            var prodId = (_cboProduct.SelectedItem as ProductOption)?.Id;

            btn.Enabled = false;
            try
            {
                if (_existing == null)
                    await _api.CreateTrayAsync(_machineId, new CreateTrayRequest { Code = _txtCode.Text.Trim(), ProductId = prodId, Quantity = qty, Capacity = cap, LowStockThreshold = low });
                else
                    await _api.UpdateTrayAsync(_existing.Id, new UpdateTrayRequest { ProductId = prodId, Capacity = cap, LowStockThreshold = low });

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (ApiException ex) { UiHelpers.ApplyFieldErrors(_ep, _fields, ex, _lblErr); }
            finally { btn.Enabled = true; }
        }
    }
}
