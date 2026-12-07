using AdminApp.Models;
using AdminApp.Services;

namespace AdminApp.Views;

public sealed class ProductsView : UserControl, IRefreshableView
{
    private readonly IApiClient _api;
    private readonly Action _onUnauthorized;
    private readonly DataGridView _grid;
    private readonly Button _btnAdd;
    private readonly Button _btnEdit;
    private readonly Button _btnToggle;
    private readonly Button _btnRefresh;

    private List<Product> _products = new();

    public ProductsView(IApiClient api, Action onUnauthorized)
    {
        _api = api;
        _onUnauthorized = onUnauthorized;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight
        };

        _btnAdd = UiHelpers.CreateButton("+ Thêm sản phẩm", Color.FromArgb(37, 99, 235), 140);
        _btnEdit = UiHelpers.CreateButton("Sửa", Color.FromArgb(14, 116, 144), 90);
        _btnToggle = UiHelpers.CreateButton("Ngừng / Mở bán", Color.FromArgb(217, 119, 6), 135);
        _btnRefresh = UiHelpers.CreateButton("Làm mới", Color.FromArgb(71, 85, 105), 100);

        _btnAdd.Click += async (_, _) => await OpenDialogAsync(null);
        _btnEdit.Click += async (_, _) =>
        {
            var sel = SelectedProduct();
            if (sel != null) await OpenDialogAsync(sel);
        };
        _btnToggle.Click += async (_, _) => await ToggleActiveAsync();
        _btnRefresh.Click += async (_, _) => await RefreshDataAsync();

        toolbar.Controls.AddRange(new Control[] { _btnAdd, _btnEdit, _btnToggle, _btnRefresh });

        _grid = UiHelpers.CreateGrid();
        _grid.Columns.AddRange(
            UiHelpers.Col("ID", nameof(ProductRow.Id), 45),
            UiHelpers.Col("Tên sản phẩm", nameof(ProductRow.Name), 180),
            UiHelpers.Col("Dung tích (ml)", nameof(ProductRow.VolumeMl), 90),
            UiHelpers.Col("Giá bán", nameof(ProductRow.PriceText), 100),
            UiHelpers.Col("Ảnh", nameof(ProductRow.ImageUrl), 160),
            UiHelpers.Col("Trạng thái", nameof(ProductRow.StatusText), 100)
        );
        _grid.CellDoubleClick += async (_, _) =>
        {
            var sel = SelectedProduct();
            if (sel != null) await OpenDialogAsync(sel);
        };

        Controls.Add(_grid);
        Controls.Add(toolbar);
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            _products = await _api.GetProductsAsync();
            _grid.DataSource = _products.Select(p => new ProductRow(p)).ToList();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private Product? SelectedProduct() =>
        _grid.CurrentRow?.DataBoundItem is ProductRow row
            ? _products.FirstOrDefault(p => p.Id == row.Id)
            : null;

    private async Task OpenDialogAsync(Product? existing)
    {
        using var dlg = new ProductDialog(_api, existing);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await RefreshDataAsync();
    }

    private async Task ToggleActiveAsync()
    {
        var p = SelectedProduct();
        if (p == null) return;

        var next = !p.IsActive;
        var label = next ? "mở bán lại" : "ngừng bán";
        if (MessageBox.Show(this, $"Bạn có chắc muốn {label} sản phẩm \"{p.Name}\"?",
                "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            await _api.SetProductActiveAsync(p.Id, next);
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            UiHelpers.HandleApiError(this, ex, _onUnauthorized);
        }
    }

    private sealed class ProductRow
    {
        public int Id { get; }
        public string Name { get; }
        public int VolumeMl { get; }
        public string PriceText { get; }
        public string ImageUrl { get; }
        public string StatusText { get; }

        public ProductRow(Product p)
        {
            Id = p.Id;
            Name = p.Name;
            VolumeMl = p.VolumeMl;
            PriceText = UiHelpers.FormatVnd(p.Price);
            ImageUrl = p.ImageUrl ?? "";
            StatusText = p.IsActive ? "Đang bán" : "Ngừng bán";
        }
    }

    private sealed class ProductDialog : Form
    {
        private readonly IApiClient _api;
        private readonly Product? _existing;
        private readonly ErrorProvider _errorProvider = new();
        private readonly TextBox _txtName = new();
        private readonly TextBox _txtVolume = new();
        private readonly TextBox _txtPrice = new();
        private readonly TextBox _txtImage = new();
        private readonly Label _lblError = new();
        private readonly Dictionary<string, Control> _fields;

        public ProductDialog(IApiClient api, Product? existing)
        {
            _api = api;
            _existing = existing;
            _errorProvider.ContainerControl = this;

            Text = existing == null ? "Thêm sản phẩm" : $"Sửa sản phẩm #{existing.Id}";
            Size = new Size(440, 320);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 180,
                ColumnCount = 2,
                RowCount = 4,
                Padding = new Padding(16, 14, 26, 4)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _txtName.Dock = DockStyle.Fill;
            _txtVolume.Dock = DockStyle.Fill;
            _txtPrice.Dock = DockStyle.Fill;
            _txtImage.Dock = DockStyle.Fill;

            if (existing != null)
            {
                _txtName.Text = existing.Name;
                _txtVolume.Text = existing.VolumeMl.ToString();
                _txtPrice.Text = existing.Price.ToString();
                _txtImage.Text = existing.ImageUrl ?? "";
            }
            else
            {
                _txtVolume.Text = "500";
                _txtPrice.Text = "10000";
                _txtImage.Text = "/images/nuoc-suoi.png";
            }

            tbl.Controls.Add(new Label { Text = "Tên sản phẩm:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
            tbl.Controls.Add(_txtName, 1, 0);
            tbl.Controls.Add(new Label { Text = "Dung tích (ml):", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
            tbl.Controls.Add(_txtVolume, 1, 1);
            tbl.Controls.Add(new Label { Text = "Giá (VNĐ):", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 2);
            tbl.Controls.Add(_txtPrice, 1, 2);
            tbl.Controls.Add(new Label { Text = "Đường dẫn ảnh:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 3);
            tbl.Controls.Add(_txtImage, 1, 3);

            _fields = new(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = _txtName,
                ["volumeMl"] = _txtVolume,
                ["price"] = _txtPrice,
                ["imageUrl"] = _txtImage
            };

            _lblError.Dock = DockStyle.Top;
            _lblError.Height = 42;
            _lblError.Padding = new Padding(16, 2, 16, 2);
            _lblError.ForeColor = Color.FromArgb(220, 38, 38);
            _lblError.Visible = false;

            var btnPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(12, 6, 16, 6)
            };
            var btnCancel = UiHelpers.CreateButton("Hủy", Color.FromArgb(100, 116, 139), 90);
            var btnSave = UiHelpers.CreateButton("Lưu", Color.FromArgb(37, 99, 235), 95);
            btnCancel.Click += (_, _) => Close();
            btnSave.Click += async (_, _) => await SaveAsync(btnSave);
            btnPanel.Controls.AddRange(new Control[] { btnCancel, btnSave });

            Controls.Add(_lblError);
            Controls.Add(tbl);
            Controls.Add(btnPanel);
        }

        private async Task SaveAsync(Button btnSave)
        {
            UiHelpers.ClearFieldErrors(_errorProvider, _fields, _lblError);

            int.TryParse(_txtVolume.Text.Trim(), out var vol);
            int.TryParse(_txtPrice.Text.Trim(), out var price);

            var req = new ProductRequest
            {
                Name = _txtName.Text.Trim(),
                VolumeMl = vol,
                Price = price,
                ImageUrl = string.IsNullOrWhiteSpace(_txtImage.Text) ? null : _txtImage.Text.Trim()
            };

            btnSave.Enabled = false;
            try
            {
                if (_existing == null)
                    await _api.CreateProductAsync(req);
                else
                    await _api.UpdateProductAsync(_existing.Id, req);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (ApiException ex)
            {
                UiHelpers.ApplyFieldErrors(_errorProvider, _fields, ex, _lblError);
            }
            catch (Exception ex)
            {
                _lblError.Text = ex.Message;
                _lblError.Visible = true;
            }
            finally
            {
                btnSave.Enabled = true;
            }
        }
    }
}
