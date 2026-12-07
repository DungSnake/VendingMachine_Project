using System.Globalization;
using DeviceSimulator.Models;

namespace DeviceSimulator.Controls;

/// <summary>
/// Thẻ hiển thị một khay sản phẩm trên lưới máy bán nước.
/// Hỗ trợ đầy đủ product = null (khay trống) và available = false (hết hàng / khóa / bảo trì).
/// </summary>
public sealed class TrayCardControl : Panel
{
    private static readonly CultureInfo ViCulture = new("vi-VN");

    private readonly TrayItem _tray;
    private readonly bool _canSelect;
    private readonly Color _normalBack;
    private readonly Color _hoverBack;

    public event Action<TrayItem>? TrayClicked;

    public TrayCardControl(TrayItem tray, string machineStatus, bool busy)
    {
        _tray = tray;
        _canSelect = tray.Available && tray.Product != null && !busy;

        _normalBack = _canSelect ? Color.White : Color.FromArgb(241, 245, 249);
        _hoverBack = Color.FromArgb(239, 246, 255);

        Width = 172;
        Height = 226;
        Margin = new Padding(8);
        Padding = new Padding(8);
        BackColor = _normalBack;
        BorderStyle = BorderStyle.FixedSingle;
        Cursor = _canSelect ? Cursors.Hand : Cursors.Default;

        BuildLayout(tray, machineStatus);

        if (_canSelect)
        {
            WireClickRecursive(this);
            WireHoverRecursive(this);
        }
    }

    private void BuildLayout(TrayItem tray, string machineStatus)
    {
        // Dòng trên: mã khay + tồn kho
        var topRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 24,
            BackColor = Color.Transparent
        };

        var lblCode = new Label
        {
            Text = tray.TrayCode,
            AutoSize = false,
            Width = 44,
            Height = 22,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = _canSelect ? Color.FromArgb(37, 99, 235) : Color.FromArgb(148, 163, 184),
            Location = new Point(0, 0)
        };

        var lblQty = new Label
        {
            Text = tray.Product == null ? "Trống" : $"Còn {tray.Quantity}",
            AutoSize = false,
            Width = 100,
            Height = 22,
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = tray.Quantity == 0 ? Color.FromArgb(220, 38, 38) : Color.FromArgb(71, 85, 105),
            Location = new Point(52, 0)
        };

        topRow.Controls.Add(lblCode);
        topRow.Controls.Add(lblQty);

        // Ảnh sản phẩm
        var pic = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 96,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 6, 0, 4)
        };

        if (tray.Product != null)
        {
            pic.Image = LoadProductImage(tray.Product.ImageUrl);
        }

        // Tên sản phẩm + dung tích
        var lblName = new Label
        {
            Dock = DockStyle.Top,
            Height = 38,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = _canSelect ? Color.FromArgb(15, 23, 42) : Color.FromArgb(100, 116, 139),
            Text = tray.Product == null
                ? "(Chưa gán sản phẩm)"
                : $"{tray.Product.Name}\n{tray.Product.VolumeMl} ml"
        };

        // Giá tiền
        var lblPrice = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = _canSelect ? Color.FromArgb(22, 163, 74) : Color.FromArgb(148, 163, 184),
            Text = tray.Product == null
                ? "—"
                : string.Format(ViCulture, "{0:N0} đ", tray.Product.Price)
        };

        // Nhãn trạng thái dưới cùng
        var statusText = GetStatusLabel(tray, machineStatus);
        var lblStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = _canSelect ? Color.FromArgb(37, 99, 235) : Color.FromArgb(185, 28, 28),
            BackColor = _canSelect ? Color.FromArgb(239, 246, 255) : Color.FromArgb(254, 226, 226),
            Text = statusText
        };

        // Thêm theo thứ tự ngược vì Dock=Top xếp từ dưới lên
        Controls.Add(lblStatus);
        Controls.Add(lblPrice);
        Controls.Add(lblName);
        Controls.Add(pic);
        Controls.Add(topRow);
    }

    private static string GetStatusLabel(TrayItem tray, string machineStatus)
    {
        if (machineStatus.Equals("MAINTENANCE", StringComparison.OrdinalIgnoreCase))
            return "MÁY BẢO TRÌ";
        if (tray.Product == null)
            return "KHAY TRỐNG";
        if (tray.Available)
            return "CHỌN MUA";
        if (tray.Quantity <= 0)
            return "HẾT HÀNG";
        return "TẠM KHÓA";
    }

    private static Image? LoadProductImage(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        var rel = imageUrl.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(AppContext.BaseDirectory, rel);
        if (!File.Exists(fullPath))
            return null;

        try
        {
            var bytes = File.ReadAllBytes(fullPath);
            using var ms = new MemoryStream(bytes);
            using var temp = Image.FromStream(ms);
            return new Bitmap(temp);
        }
        catch
        {
            return null;
        }
    }

    private void WireClickRecursive(Control root)
    {
        root.Click += (_, _) => TrayClicked?.Invoke(_tray);
        foreach (Control child in root.Controls)
            WireClickRecursive(child);
    }

    private void WireHoverRecursive(Control root)
    {
        root.MouseEnter += (_, _) => BackColor = _hoverBack;
        root.MouseLeave += (_, _) =>
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                BackColor = _normalBack;
        };
        foreach (Control child in root.Controls)
            WireHoverRecursive(child);
    }
}
