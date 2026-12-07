using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class ReportsView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly Action _onUnauthorized;

    private readonly DateTimePicker _dtFrom = new();
    private readonly DateTimePicker _dtTo = new();
    private readonly ComboBox _cboGroupBy = new();
    private readonly Label _lblRevenue = new();
    private readonly Label _lblOrders = new();
    private readonly Label _lblRefunded = new();
    private readonly DataGridView _grid;

    public ReportsView(IApiClient api, Action onUnauthorized)
    {
        _api = api;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        // Filter bar
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44 };
        _dtFrom.Format = DateTimePickerFormat.Short; _dtFrom.Width = 110; _dtFrom.Value = DateTime.Today.AddDays(-7);
        _dtTo.Format = DateTimePickerFormat.Short; _dtTo.Width = 110; _dtTo.Value = DateTime.Today;

        _cboGroupBy.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboGroupBy.Width = 140;
        _cboGroupBy.Items.AddRange(new object[] { "Theo ngày (day)", "Theo máy (machine)", "Theo sản phẩm (product)" });
        _cboGroupBy.SelectedIndex = 0;

        var btnRun = UiHelpers.CreateButton("Xem báo cáo", Color.FromArgb(37, 99, 235), 115);
        btnRun.Click += async (_, _) => await RefreshDataAsync();

        bar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Từ ngày:", AutoSize = true, Padding = new Padding(0, 7, 4, 0) }, _dtFrom,
            new Label { Text = "Đến ngày:", AutoSize = true, Padding = new Padding(8, 7, 4, 0) }, _dtTo,
            new Label { Text = "Nhóm theo:", AutoSize = true, Padding = new Padding(8, 7, 4, 0) }, _cboGroupBy,
            btnRun
        });

        // KPI Cards
        var kpiPanel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(0, 6, 0, 10) };
        kpiPanel.Controls.Add(CreateKpiCard("TỔNG DOANH THU", _lblRevenue, Color.FromArgb(22, 163, 74)));
        kpiPanel.Controls.Add(CreateKpiCard("SỐ ĐƠN THÀNH CÔNG", _lblOrders, Color.FromArgb(37, 99, 235)));
        kpiPanel.Controls.Add(CreateKpiCard("TỔNG TIỀN HOÀN", _lblRefunded, Color.FromArgb(217, 119, 6)));

        _grid = UiHelpers.CreateGrid();
        _grid.Columns.AddRange(
            UiHelpers.Col("Nhóm", nameof(RowView.Key), 200),
            UiHelpers.Col("Số đơn", nameof(RowView.Orders), 100),
            UiHelpers.Col("Doanh thu", nameof(RowView.RevenueText), 140)
        );

        Controls.Add(_grid);
        Controls.Add(kpiPanel);
        Controls.Add(bar);
    }

    private static Panel CreateKpiCard(string title, Label valueLabel, Color accent)
    {
        var card = new Panel
        {
            Width = 250,
            Height = 76,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 12, 0),
            Padding = new Padding(12, 8, 12, 8)
        };
        var lblTitle = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 20,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(100, 116, 139)
        };
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        valueLabel.ForeColor = accent;
        valueLabel.Text = "—";
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;

        card.Controls.Add(valueLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    public async Task RefreshDataAsync()
    {
        var groupBy = _cboGroupBy.SelectedIndex switch
        {
            1 => "machine",
            2 => "product",
            _ => "day"
        };

        try
        {
            var r = await _api.GetRevenueReportAsync(_dtFrom.Value.Date, _dtTo.Value.Date, groupBy);
            _lblRevenue.Text = UiHelpers.FormatVnd(r.TotalRevenue);
            _lblOrders.Text = r.TotalOrders.ToString();
            _lblRefunded.Text = UiHelpers.FormatVnd(r.RefundedAmount);
            _grid.DataSource = r.Rows.Select(x => new RowView(x)).ToList();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private sealed class RowView
    {
        public string Key { get; }
        public long Orders { get; }
        public string RevenueText { get; }

        public RowView(RevenueRow r)
        {
            Key = r.Key; Orders = r.Orders; RevenueText = UiHelpers.FormatVnd(r.Revenue);
        }
    }
}
