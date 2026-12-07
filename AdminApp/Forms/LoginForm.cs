using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Forms;

public sealed class LoginForm : Form
{
    private readonly IApiClient _api;
    private readonly TextBox _txtUser = new();
    private readonly TextBox _txtPass = new();
    private readonly Button _btnLogin = new();
    private readonly Label _lblError = new();

    public LoginResponse? LoginResult { get; private set; }

    public LoginForm(IApiClient api, string baseUrl)
    {
        _api = api;

        Text = "Đăng nhập — Quản lý Máy Bán Nước";
        Size = new Size(420, 310);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        var lblTitle = new Label
        {
            Text = "HỆ THỐNG QUẢN LÝ MÁY BÁN NƯỚC",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            AutoSize = false,
            Width = 370,
            Height = 32,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(16, 18)
        };

        var lblUrl = new Label
        {
            Text = $"Server: {baseUrl}",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = false,
            Width = 370,
            Height = 20,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(16, 48)
        };

        var lblUser = new Label { Text = "Tên đăng nhập:", Location = new Point(32, 82), AutoSize = true };
        _txtUser.Location = new Point(32, 104);
        _txtUser.Width = 340;
        _txtUser.Text = "admin";

        var lblPass = new Label { Text = "Mật khẩu:", Location = new Point(32, 138), AutoSize = true };
        _txtPass.Location = new Point(32, 160);
        _txtPass.Width = 340;
        _txtPass.UseSystemPasswordChar = true;

        _lblError.ForeColor = Color.FromArgb(220, 38, 38);
        _lblError.Location = new Point(32, 192);
        _lblError.Size = new Size(340, 22);
        _lblError.Font = new Font("Segoe UI", 8.5f);

        _btnLogin.Text = "Đăng nhập";
        _btnLogin.Location = new Point(32, 220);
        _btnLogin.Size = new Size(340, 36);
        _btnLogin.FlatStyle = FlatStyle.Flat;
        _btnLogin.FlatAppearance.BorderSize = 0;
        _btnLogin.BackColor = Color.FromArgb(37, 99, 235);
        _btnLogin.ForeColor = Color.White;
        _btnLogin.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _btnLogin.Cursor = Cursors.Hand;
        _btnLogin.Click += async (_, _) => await DoLoginAsync();

        AcceptButton = _btnLogin;

        Controls.AddRange(new Control[] { lblTitle, lblUrl, lblUser, _txtUser, lblPass, _txtPass, _lblError, _btnLogin });
    }

    private async Task DoLoginAsync()
    {
        var user = _txtUser.Text.Trim();
        var pass = _txtPass.Text;
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
        {
            _lblError.Text = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.";
            return;
        }

        _btnLogin.Enabled = false;
        _lblError.Text = "";
        try
        {
            var resp = await _api.LoginAsync(user, pass);
            _api.SetToken(resp.Token);
            LoginResult = resp;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (ApiException ex)
        {
            _lblError.Text = ex.Message;
        }
        catch (Exception ex)
        {
            _lblError.Text = ex.Message;
        }
        finally
        {
            _btnLogin.Enabled = true;
        }
    }
}
