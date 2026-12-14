using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.Domain.Enums;
using Parking.Domain.Patterns;
using Parking.WinForms.Bootstrap;
using Parking.WinForms.ManagementUI;

namespace Parking.WinForms.GateUI;

/// <summary>
/// Màn hình chính: ẩn/hiện tab theo ICurrentUser, hiển thị bảng sức chứa (UC-05) và
/// đăng ký CapacityDisplayBoard vào ICapacityNotifier (Load) / hủy đăng ký (FormClosed).
/// </summary>
public sealed class FrmMain : Form
{
    private const string ColLot = "colLot";
    private const string ColType = "colType";
    private const string ColCapacity = "colCapacity";
    private const string ColOccupied = "colOccupied";
    private const string ColAvailable = "colAvailable";
    private const string ColRate = "colRate";
    private const string ColWarning = "colWarning";

    private readonly IServiceProvider _services;
    private readonly ICurrentUser _currentUser;
    private readonly ICapacityNotifier _capacityNotifier;
    private readonly OverloadAlertObserver _overloadAlert;
    private readonly ParkingUiOptions _options;
    private readonly CapacityDisplayBoard _capacityBoard;
    private readonly Dictionary<(string LotId, VehicleType Type), DataGridViewRow> _zoneRows = new();
    private readonly Dictionary<string, string> _lotNames = new(StringComparer.OrdinalIgnoreCase);

    private DataGridView _gridCapacity = null!;
    private Label _lblLastUpdate = null!;

    public FrmMain(IServiceProvider services)
    {
        _services = services;
        _currentUser = services.GetRequiredService<ICurrentUser>();
        _capacityNotifier = services.GetRequiredService<ICapacityNotifier>();
        _overloadAlert = services.GetRequiredService<OverloadAlertObserver>();
        _options = services.GetRequiredService<ParkingUiOptions>();
        _capacityBoard = new CapacityDisplayBoard(this, _overloadAlert);

        InitializeComponent();
        Load += FrmMain_Load;
        FormClosed += FrmMain_FormClosed;
    }

    private void InitializeComponent()
    {
        Text = $"Quản lý bãi đỗ xe — {_currentUser.FullName} ({RoleText(_currentUser.Role)})";
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1100, 700);
        Font = Theme.Base;
        BackColor = Theme.Background;

        // ----- Bảng sức chứa (UC-05) -----
        _gridCapacity = UiKit.Grid();
        _gridCapacity.Columns.Add(ColLot, "Bãi");
        _gridCapacity.Columns.Add(ColType, "Loại xe");
        _gridCapacity.Columns.Add(ColCapacity, "Sức chứa");
        _gridCapacity.Columns.Add(ColOccupied, "Đang đỗ");
        _gridCapacity.Columns.Add(ColAvailable, "Còn trống");
        _gridCapacity.Columns.Add(ColRate, "Tỷ lệ");
        _gridCapacity.Columns.Add(ColWarning, "Cảnh báo");
        _gridCapacity.Columns[ColWarning]!.FillWeight = 260;

        _gridCapacity.Columns[ColRate]!.DefaultCellStyle.Font = Theme.Bold;
        _gridCapacity.Columns[ColRate]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        foreach (var col in new[] { ColCapacity, ColOccupied, ColAvailable })
            _gridCapacity.Columns[col]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        _lblLastUpdate = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(8, 10, 3, 3) };
        var btnRefresh = UiKit.MakeButton("⟳  Làm mới", async (_, _) => await LoadCapacityAsync(), ButtonKind.Secondary);
        var capacityHeader = UiKit.Buttons(btnRefresh, _lblLastUpdate);
        capacityHeader.Dock = DockStyle.Top;

        var capacityPanel = new Panel { Dock = DockStyle.Fill };
        capacityPanel.Controls.Add(_gridCapacity);
        capacityPanel.Controls.Add(capacityHeader);
        var capacityGroup = UiKit.Group("Trạng thái chỗ trống các bãi (cập nhật tức thời qua Observer)", capacityPanel);

        // ----- Các tab nghiệp vụ, ẩn/hiện theo quyền (BR10, lớp giao diện) -----
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(MakePage("Cổng vào / ra", new UcGateControl(_services, _options)));
        tabs.TabPages.Add(MakePage(_currentUser.CanManageCards() ? "Thẻ & Ví" : "Nạp ví",
            new UcCardManagement(_services, _currentUser)));
        if (_currentUser.CanManagePricing())
            tabs.TabPages.Add(MakePage("Biểu phí & Vi phạm", new UcPricingAndViolation(_services)));
        if (_currentUser.CanViewReports())
            tabs.TabPages.Add(MakePage("Báo cáo", new UcReport(_services, _options)));

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            FixedPanel = FixedPanel.Panel2
        };
        split.Panel1.Controls.Add(tabs);
        split.Panel2.Controls.Add(capacityGroup);

        split.Padding = new Padding(10, 6, 10, 6);
        split.SplitterWidth = 6;

        var status = new StatusStrip { BackColor = Theme.Surface, SizingGrip = false };
        status.Items.Add(new ToolStripStatusLabel($"Đăng nhập: {_currentUser.FullName} — {RoleText(_currentUser.Role)}")
            { ForeColor = Theme.Muted });

        Controls.Add(split);
        Controls.Add(BuildHeader());
        Controls.Add(status);
        UiKit.ApplyTheme(this);

        Shown += (_, _) =>
        {
            // đặt sau khi form có kích thước thật
            // Bảng sức chứa chiếm ~28% chiều cao (170–260px) để màn hình laptop vẫn đủ chỗ cho khung nghiệp vụ
            int capacityHeight = Math.Clamp((int)(split.Height * 0.28), 170, 260);
            int desired = Math.Max(150, split.Height - capacityHeight);
            if (desired > split.Panel1MinSize && desired < split.Height - split.Panel2MinSize)
                split.SplitterDistance = desired;
        };
    }

    private static readonly Font HeaderTitleFont = new("Segoe UI", 15F, FontStyle.Bold);
    private static readonly Font HeaderSubFont = new("Segoe UI", 9.5F);

    /// <summary>Thanh tiêu đề: tên hệ thống bên trái, người dùng + nhãn vai trò bên phải.</summary>
    private Panel BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.PrimaryDark };
        string user = _currentUser.FullName;
        string role = RoleText(_currentUser.Role);
        bool isManager = _currentUser.Role == EmployeeRole.Manager;

        header.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var logo = new SolidBrush(Theme.Primary))
                g.FillRectangle(logo, 18, 14, 36, 36);
            TextRenderer.DrawText(g, "P", HeaderTitleFont, new Rectangle(18, 14, 36, 36), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "HỆ THỐNG QUẢN LÝ BÃI GIỮ XE", HeaderTitleFont, new Point(66, 5), Color.White, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "Đại học Bách khoa Hà Nội", HeaderSubFont, new Point(68, 40), Theme.PrimaryLight, TextFormatFlags.NoPrefix);

            // Nhãn vai trò bo tròn + tên người dùng, căn phải
            var badgeSize = TextRenderer.MeasureText(role, Theme.Bold);
            var badge = new Rectangle(header.Width - badgeSize.Width - 40, 19, badgeSize.Width + 22, 26);
            using (var fill = new SolidBrush(isManager ? Theme.Warning : Theme.Success))
                g.FillRectangle(fill, badge);
            TextRenderer.DrawText(g, role, Theme.Bold, badge, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            var userSize = TextRenderer.MeasureText(user, Theme.Base);
            TextRenderer.DrawText(g, user, Theme.Base, new Point(badge.Left - userSize.Width - 12, 23), Color.White, TextFormatFlags.NoPrefix);
        };
        header.Resize += (_, _) => header.Invalidate();
        return header;
    }

    private static TabPage MakePage(string title, Control content)
    {
        var page = new TabPage(title) { Padding = new Padding(6) };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);
        return page;
    }

    private async void FrmMain_Load(object? sender, EventArgs e)
    {
        _capacityNotifier.Subscribe(_capacityBoard);
        await LoadCapacityAsync();
    }

    private void FrmMain_FormClosed(object? sender, FormClosedEventArgs e)
        => _capacityNotifier.Unsubscribe(_capacityBoard);

    /// <summary>Nạp trạng thái ban đầu qua IGateService.GetLotStatusAsync(lotId) cho từng bãi.</summary>
    private async Task LoadCapacityAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            foreach (var lotId in _options.LotIds)
            {
                using var scope = _services.CreateScope();
                var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
                var lot = await gate.GetLotStatusAsync(lotId);
                _lotNames[lot.LotId] = lot.Name;

                foreach (var z in lot.Zones)
                {
                    var args = new CapacityChangedEventArgs(lot.LotId, z.VehicleType, z.Capacity, z.OccupiedCount);
                    // Đồng bộ trạng thái ban đầu: tính cảnh báo rồi vẽ dòng (không phát Notify vì chưa có biến động)
                    _overloadAlert.OnCapacityChanged(args);
                    _capacityBoard.OnCapacityChanged(args);
                }
            }
        });
    }

    // ================== Được CapacityDisplayBoard gọi (Observer) ==================

    /// <summary>Cập nhật số chỗ trống tại dòng của phân khu (lotId, vehicleType).</summary>
    public void UpdateZoneSlots(string lotId, VehicleType vehicleType, int availableSlots, int capacity)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => UpdateZoneSlots(lotId, vehicleType, availableSlots, capacity)));
            return;
        }

        var row = GetOrCreateRow(lotId, vehicleType);
        int occupied = capacity - availableSlots;
        double rate = capacity > 0 ? (double)occupied / capacity : 0.0;

        row.Cells[ColCapacity].Value = capacity;
        row.Cells[ColOccupied].Value = occupied;
        row.Cells[ColAvailable].Value = availableSlots;
        row.Cells[ColRate].Value = rate.ToString("P0");
        // Màu tỷ lệ lấp đầy: xanh < 70%, cam < 90%, đỏ >= 90%
        row.Cells[ColRate].Style.ForeColor = rate >= 0.9 ? Theme.Danger : rate >= 0.7 ? Theme.Warning : Theme.Success;
        _lblLastUpdate.Text = $"Cập nhật lúc {DateTime.Now:HH:mm:ss}";
    }

    /// <summary>Hiện/ẩn cảnh báo quá tải tại đúng dòng của phân khu (không dùng một nhãn chung).</summary>
    public void SetZoneWarning(string lotId, VehicleType vehicleType, string? warning)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetZoneWarning(lotId, vehicleType, warning)));
            return;
        }

        var row = GetOrCreateRow(lotId, vehicleType);
        row.Cells[ColWarning].Value = warning ?? string.Empty;
        row.DefaultCellStyle.BackColor = warning is null ? Color.Empty : Color.FromArgb(254, 226, 226);
        row.DefaultCellStyle.ForeColor = warning is null ? Color.Empty : Color.FromArgb(153, 27, 27);
    }

    private DataGridViewRow GetOrCreateRow(string lotId, VehicleType vehicleType)
    {
        var key = (lotId, vehicleType);
        if (_zoneRows.TryGetValue(key, out var existing))
            return existing;

        string lotText = _lotNames.TryGetValue(lotId, out var name) ? $"{lotId} — {name}" : lotId;
        int index = _gridCapacity.Rows.Add();
        var row = _gridCapacity.Rows[index];
        row.Cells[ColLot].Value = lotText;
        row.Cells[ColType].Value = VehicleText(vehicleType);
        _zoneRows[key] = row;
        return row;
    }

    public static string VehicleText(VehicleType t) => t switch
    {
        VehicleType.Bicycle => "Xe đạp",
        VehicleType.Motorbike => "Xe máy",
        VehicleType.ElectricBike => "Xe đạp điện",
        _ => t.ToString()
    };

    private static string RoleText(EmployeeRole role)
        => role == EmployeeRole.Manager ? "Quản lý bãi xe" : "Nhân viên trực cổng";
}
