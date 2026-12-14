using AdminApp.Models;
using AdminApp.Services;
using AdminApp.Views;

namespace AdminApp.Forms;

public sealed class MainForm : Form
{
    private readonly IApiClient _api;
    private readonly UserInfo _user;
    private readonly bool _isAdmin;

    private readonly Panel _contentHost = new();
    private readonly Label _lblSectionTitle = new();
    private readonly List<Button> _navButtons = new();
    private readonly Dictionary<string, UserControl> _views = new();

    public bool ReloginRequested { get; private set; }

    public MainForm(IApiClient api, UserInfo user)
    {
        _api = api;
        _user = user;
        _isAdmin = user.Role.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);

        Text = $"Quản lý Máy Bán Nước — {user.FullName} ({user.Role})";
        Size = new Size(1240, 780);
        MinimumSize = new Size(1020, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 250, 252);
        Font = new Font("Segoe UI", 9.5f);

        BuildLayout();

        Load += async (_, _) => await SwitchViewAsync("machines", "Máy & Khay");
    }

    private void BuildLayout()
    {
        // ----- Left Sidebar (Menu theo vai trò, BR-17) -----
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 220,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(0, 12, 0, 12)
        };

        var lblBrand = new Label
        {
            Text = "VENDING ADMIN",
            Dock = DockStyle.Top,
            Height = 44,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblRole = new Label
        {
            Text = _isAdmin ? "Vai trò: QUẢN TRỊ VIÊN" : "Vai trò: NHÂN VIÊN",
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = _isAdmin ? Color.FromArgb(96, 165, 250) : Color.FromArgb(74, 222, 128),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var navPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(10, 14, 10, 10)
        };

        AddNavItem(navPanel, "machines", "Máy & Khay");
        if (_isAdmin)
            AddNavItem(navPanel, "products", "Sản phẩm");
        AddNavItem(navPanel, "alerts", "Cảnh báo");
        AddNavItem(navPanel, "restock", _isAdmin ? "Tiếp hàng" : "Phiếu tiếp hàng");
        AddNavItem(navPanel, "orders", "Đơn hàng");
        if (_isAdmin)
            AddNavItem(navPanel, "reports", "Báo cáo doanh thu");

        var btnLogout = new Button
        {
            Text = "Đăng xuất",
            Dock = DockStyle.Bottom,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(248, 113, 113),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLogout.FlatAppearance.BorderSize = 0;
        btnLogout.Click += (_, _) => TriggerRelogin();

        sidebar.Controls.Add(navPanel);
        sidebar.Controls.Add(lblRole);
        sidebar.Controls.Add(lblBrand);
        sidebar.Controls.Add(btnLogout);

        // ----- Top Header -----
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = Color.White,
            Padding = new Padding(18, 0, 18, 0)
        };
        header.Paint += (_, e) =>
            e.Graphics.DrawLine(new Pen(Color.FromArgb(226, 232, 240)), 0, header.Height - 1, header.Width, header.Height - 1);

        _lblSectionTitle.Dock = DockStyle.Left;
        _lblSectionTitle.Width = 400;
        _lblSectionTitle.TextAlign = ContentAlignment.MiddleLeft;
        _lblSectionTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        _lblSectionTitle.ForeColor = Color.FromArgb(15, 23, 42);
        _lblSectionTitle.UseMnemonic = false;

        var lblUser = new Label
        {
            Text = $"{_user.FullName} (@{_user.Username})",
            Dock = DockStyle.Right,
            Width = 300,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };

        header.Controls.Add(_lblSectionTitle);
        header.Controls.Add(lblUser);

        // ----- Main Content Host -----
        _contentHost.Dock = DockStyle.Fill;

        Controls.Add(_contentHost);
        Controls.Add(header);
        Controls.Add(sidebar);
    }

    private void AddNavItem(FlowLayoutPanel panel, string key, string label)
    {
        var btn = new Button
        {
            Text = "  " + label,
            Tag = key,
            Width = 196,
            Height = 40,
            TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Segoe UI", 10f, FontStyle.Regular),
            Cursor = Cursors.Hand,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 4)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59);
        btn.Click += async (_, _) => await SwitchViewAsync(key, label);

        _navButtons.Add(btn);
        panel.Controls.Add(btn);
    }

    private async Task SwitchViewAsync(string key, string title)
    {
        _lblSectionTitle.Text = title;
        foreach (var b in _navButtons)
        {
            var active = (string?)b.Tag == key;
            b.BackColor = active ? Color.FromArgb(37, 99, 235) : Color.Transparent;
            b.Font = new Font("Segoe UI", 10f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        if (!_views.TryGetValue(key, out var view))
        {
            view = key switch
            {
                "machines" => new MachinesView(_api, _isAdmin, TriggerRelogin),
                "products" => new ProductsView(_api, TriggerRelogin),
                "alerts" => new AlertsView(_api, TriggerRelogin),
                "restock" => new RestockView(_api, _isAdmin, TriggerRelogin),
                "orders" => new OrdersView(_api, TriggerRelogin),
                "reports" => new ReportsView(_api, TriggerRelogin),
                _ => throw new InvalidOperationException($"Unknown view: {key}")
            };
            _views[key] = view;
        }

        foreach (Control c in _contentHost.Controls)
            c.Visible = false;

        if (!_contentHost.Controls.Contains(view))
            _contentHost.Controls.Add(view);

        view.Visible = true;
        view.BringToFront();

        if (view is IRefreshableView refreshable)
            await refreshable.RefreshDataAsync();
    }

    private void TriggerRelogin()
    {
        _api.SetToken(null);
        ReloginRequested = true;
        Close();
    }
}
