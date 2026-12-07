using System.Globalization;
using System.Net;
using AdminApp.Models;

namespace AdminApp.Views;

public static class UiHelpers
{
    public static readonly CultureInfo ViCulture = new("vi-VN");

    public static string FormatVnd(long amount) => string.Format(ViCulture, "{0:N0} đ", amount);

    public static string FormatTime(DateTimeOffset? dt) =>
        dt.HasValue ? dt.Value.ToString("dd/MM/yyyy HH:mm:ss") : "—";

    public static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            Font = new Font("Segoe UI", 9.5f)
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        grid.ColumnHeadersHeight = 34;
        grid.RowTemplate.Height = 30;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        return grid;
    }

    public static DataGridViewTextBoxColumn Col(string header, string prop, float fillWeight = 100) =>
        new() { HeaderText = header, DataPropertyName = prop, FillWeight = fillWeight };

    public static Button CreateButton(string text, Color backColor, int width = 120)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    /// <summary>
    /// Tô đỏ từng ô nhập liệu khớp với error.details từ Server (File 02, M1).
    /// </summary>
    public static void ApplyFieldErrors(
        ErrorProvider errorProvider,
        Dictionary<string, Control> fieldMap,
        ApiException ex,
        Label? summaryLabel = null)
    {
        ClearFieldErrors(errorProvider, fieldMap, summaryLabel);

        var unmatched = new List<string>();
        foreach (var d in ex.Details)
        {
            var key = d.Field.Trim();
            if (fieldMap.TryGetValue(key, out var ctrl))
            {
                errorProvider.SetError(ctrl, d.Message);
                ctrl.BackColor = Color.FromArgb(254, 226, 226);
            }
            else
            {
                unmatched.Add(string.IsNullOrEmpty(d.Field) ? d.Message : $"{d.Field}: {d.Message}");
            }
        }

        if (summaryLabel != null)
        {
            summaryLabel.Text = unmatched.Count > 0
                ? $"{ex.Message}\n{string.Join("\n", unmatched)}"
                : ex.Message;
            summaryLabel.Visible = true;
        }
    }

    public static void ClearFieldErrors(
        ErrorProvider errorProvider,
        Dictionary<string, Control> fieldMap,
        Label? summaryLabel = null)
    {
        errorProvider.Clear();
        foreach (var ctrl in fieldMap.Values)
            ctrl.BackColor = SystemColors.Window;
        if (summaryLabel != null)
        {
            summaryLabel.Text = "";
            summaryLabel.Visible = false;
        }
    }

    public static void HandleApiError(IWin32Window owner, Exception ex, Action? onUnauthorized = null)
    {
        if (ex is ApiException apiEx)
        {
            if (apiEx.StatusCode == HttpStatusCode.Unauthorized && onUnauthorized != null)
            {
                MessageBox.Show(owner, "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
                    "Hết phiên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                onUnauthorized();
                return;
            }
            MessageBox.Show(owner, $"[{apiEx.Code}] {apiEx.Message}",
                "Thông báo lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        MessageBox.Show(owner, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}

public interface IRefreshableView
{
    Task RefreshDataAsync();
}
