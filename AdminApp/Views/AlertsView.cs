using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class AlertsView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly Action _onUnauthorized;

    private readonly ComboBox _cboResolved = new();
    private readonly ComboBox _cboType = new();
    private readonly ComboBox _cboMachine = new();
    private readonly CheckBox _chkAutoRefresh = new();
    private readonly Label _lblLastUpdated = new();
    private readonly Button _btnResolve;
    private readonly DataGridView _grid;
    private readonly System.Windows.Forms.Timer _refreshTimer = new();

    private List<AlertView> _alerts = new();
    private List<MachineView> _machines = new();
    private bool _isLoading;

    private sealed record MachineOpt(int? Id, string Label) { public override string ToString() => Label; }

    public AlertsView(IApiClient api, Action onUnauthorized)
    {
        _api = api;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, WrapContents = false };

        _cboResolved.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboResolved.Width = 130;
        _cboResolved.Items.AddRange(new object[] { "Chưa xử lý", "Đã xử lý", "Tất cả" });
        _cboResolved.SelectedIndex = 0;
        _cboResolved.SelectedIndexChanged += async (_, _) => await LoadAlertsAsync();

        _cboType.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboType.Width = 155;
        _cboType.Items.AddRange(new object[] { "Tất cả loại", "LOW_STOCK", "OUT_OF_STOCK", "JAMMED", "MACHINE_OFFLINE" });
        _cboType.SelectedIndex = 0;
        _cboType.SelectedIndexChanged += async (_, _) => await LoadAlertsAsync();

        _cboMachine.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboMachine.Width = 150;
        _cboMachine.Items.Add(new MachineOpt(null, "Tất cả máy"));
        _cboMachine.SelectedIndex = 0;
        _cboMachine.SelectedIndexChanged += async (_, _) => await LoadAlertsAsync();

        _btnResolve = UiHelpers.CreateButton("Đánh dấu đã xử lý", Color.FromArgb(22, 163, 74), 150);
        _btnResolve.Click += async (_, _) => await ResolveSelectedAsync();

        var btnRefresh = UiHelpers.CreateButton("Làm mới", Color.FromArgb(71, 85, 105), 90);
        btnRefresh.Click += async (_, _) => await LoadAlertsAsync();

        _chkAutoRefresh.Text = "Tự làm mới (10s)";
        _chkAutoRefresh.Checked = true;
        _chkAutoRefresh.AutoSize = true;
        _chkAutoRefresh.Margin = new Padding(6, 7, 8, 0);
        _chkAutoRefresh.CheckedChanged += (_, _) => _refreshTimer.Enabled = _chkAutoRefresh.Checked && Visible;

        _lblLastUpdated.AutoSize = true;
        _lblLastUpdated.ForeColor = Color.FromArgb(100, 116, 139);
        _lblLastUpdated.Margin = new Padding(4, 8, 0, 0);

        toolbar.Controls.AddRange(new Control[]
        {
            _cboResolved, _cboType, _cboMachine, _btnResolve, btnRefresh, _chkAutoRefresh, _lblLastUpdated
        });

        _grid = UiHelpers.CreateGrid();
        _grid.Columns.AddRange(
            UiHelpers.Col("ID", nameof(AlertRow.IdText), 50),
            UiHelpers.Col("Loại", nameof(AlertRow.Type), 120),
            UiHelpers.Col("Máy", nameof(AlertRow.MachineCode), 70),
            UiHelpers.Col("Nội dung", nameof(AlertRow.Message), 280),
            UiHelpers.Col("Trạng thái", nameof(AlertRow.StatusText), 100),
            UiHelpers.Col("Thời gian", nameof(AlertRow.CreatedAtText), 130)
        );
        _grid.SelectionChanged += (_, _) => UpdateResolveButton();
        _grid.CellFormatting += (_, e) =>
        {
            if (_grid.Columns[e.ColumnIndex].DataPropertyName == nameof(AlertRow.Type) && e.Value is string t)
            {
                e.CellStyle!.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                e.CellStyle.ForeColor = t switch
                {
                    "JAMMED" or "OUT_OF_STOCK" or "MACHINE_OFFLINE" => Color.FromArgb(220, 38, 38),
                    "LOW_STOCK" => Color.FromArgb(217, 119, 6),
                    _ => Color.FromArgb(15, 23, 42)
                };
            }
        };

        Controls.Add(_grid);
        Controls.Add(toolbar);

        // Tự làm mới mỗi 10 giây (File 02, M3)
        _refreshTimer.Interval = 10_000;
        _refreshTimer.Tick += async (_, _) =>
        {
            if (Visible && !_isLoading)
                await LoadAlertsAsync(silent: true);
        };
        VisibleChanged += (_, _) => _refreshTimer.Enabled = Visible && _chkAutoRefresh.Checked;
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            var prevMachineId = (_cboMachine.SelectedItem as MachineOpt)?.Id;
            _machines = await _api.GetMachinesAsync();

            _cboMachine.SelectedIndexChanged -= OnMachineChanged;
            _cboMachine.Items.Clear();
            _cboMachine.Items.Add(new MachineOpt(null, "Tất cả máy"));
            int selIdx = 0;
            for (int i = 0; i < _machines.Count; i++)
            {
                var m = _machines[i];
                _cboMachine.Items.Add(new MachineOpt(m.Id, $"{m.Code} — {m.Name}"));
                if (prevMachineId == m.Id) selIdx = i + 1;
            }
            _cboMachine.SelectedIndex = selIdx;
            _cboMachine.SelectedIndexChanged += OnMachineChanged;
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
            return;
        }

        await LoadAlertsAsync();
        _refreshTimer.Enabled = Visible && _chkAutoRefresh.Checked;
    }

    private async void OnMachineChanged(object? sender, EventArgs e) => await LoadAlertsAsync();

    private async Task LoadAlertsAsync(bool silent = false)
    {
        if (_isLoading) return;
        _isLoading = true;
        try
        {
            bool? resolved = _cboResolved.SelectedIndex switch
            {
                0 => false,
                1 => true,
                _ => null
            };
            string? type = _cboType.SelectedIndex > 0 ? _cboType.SelectedItem?.ToString() : null;
            int? machineId = (_cboMachine.SelectedItem as MachineOpt)?.Id;

            _alerts = await _api.GetAlertsAsync(resolved, machineId, type);
            var machineMap = _machines.ToDictionary(m => m.Id, m => m.Code);
            _grid.DataSource = _alerts.Select(a => new AlertRow(a, machineMap)).ToList();
            _lblLastUpdated.Text = $"Cập nhật: {DateTime.Now:HH:mm:ss}";
            UpdateResolveButton();
        }
        catch (Exception ex)
        {
            if (!silent)
                UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private AlertView? SelectedAlert()
    {
        if (_grid.CurrentRow == null) return null;
        var idx = _grid.CurrentRow.Index;
        return idx >= 0 && idx < _alerts.Count ? _alerts[idx] : null;
    }

    private void UpdateResolveButton()
    {
        var a = SelectedAlert();
        _btnResolve.Enabled = a != null && a.Id.HasValue && a.Virtual != true && !a.IsResolved;
    }

    private async Task ResolveSelectedAsync()
    {
        var a = SelectedAlert();
        if (a == null || !a.Id.HasValue || a.Virtual == true || a.IsResolved) return;

        try
        {
            await _api.ResolveAlertAsync(a.Id.Value);
            await LoadAlertsAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class AlertRow
    {
        public string IdText { get; }
        public string Type { get; }
        public string MachineCode { get; }
        public string Message { get; }
        public string StatusText { get; }
        public string CreatedAtText { get; }

        public AlertRow(AlertView a, Dictionary<int, string> machineMap)
        {
            IdText = a.Virtual == true ? "Ảo" : a.Id?.ToString() ?? "—";
            Type = a.Type;
            MachineCode = machineMap.TryGetValue(a.MachineId, out var code) ? code : $"#{a.MachineId}";
            Message = a.Message;
            StatusText = a.Virtual == true ? "Đang OFFLINE" : (a.IsResolved ? "Đã xử lý" : "Chưa xử lý");
            CreatedAtText = a.Virtual == true ? "Thời gian thực" : UiHelpers.FormatTime(a.CreatedAt);
        }
    }
}
