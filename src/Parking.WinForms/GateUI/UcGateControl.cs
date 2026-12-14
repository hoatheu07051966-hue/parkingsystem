using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.WinForms.Bootstrap;

namespace Parking.WinForms.GateUI;

/// <summary>
/// Điều khiển cổng (UC-01, UC-02, UC-03, UC-04): vào bãi, xem trước/xuất bãi, tra cứu lượt đang mở và xử lý mất thẻ.
/// Mỗi thao tác bấm nút tạo một IServiceScope riêng rồi giải phóng khi kết thúc hàm.
/// </summary>
public sealed class UcGateControl : UserControl
{
    private readonly IServiceProvider _services;
    private readonly ParkingUiOptions _options;

    // Chung
    private readonly ComboBox _cboLot = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly TextBox _txtLog = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
        BackColor = SystemColors.Window
    };

    // Vào bãi
    private readonly TextBox _txtInCard = new();
    private readonly ComboBox _cboInType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtInPlate = new();
    private readonly TextBox _txtInImage = new();

    // Ra bãi
    private readonly TextBox _txtOutCard = new();
    private readonly TextBox _txtOutPlate = new();
    private readonly TextBox _txtOutImage = new();
    private readonly ComboBox _cboOutPay = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtOutRef = new();
    private readonly CheckBox _chkMismatch = new() { Text = "Xác nhận ngoại lệ sai lệch biển số", AutoSize = true };
    private readonly TextBox _txtMismatchReason = new() { Enabled = false };
    private readonly TextBox _txtOutNote = new();
    private readonly Label _lblPreview = new() { AutoSize = true, ForeColor = Theme.PrimaryDark, MaximumSize = new Size(420, 0) };

    // Mất thẻ
    private readonly TextBox _txtKeyword = new();
    private readonly DataGridView _gridSessions = UiKit.Grid();
    private readonly TextBox _txtLostReason = new();
    private readonly ComboBox _cboLostPay = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtLostRef = new();

    public UcGateControl(IServiceProvider services, ParkingUiOptions options)
    {
        _services = services;
        _options = options;
        InitializeComponent();
        Load += async (_, _) => await LoadPaymentMethodsAsync();
    }

    private void InitializeComponent()
    {
        // ----- Thanh trên: chọn bãi trực -----
        foreach (var id in _options.LotIds) _cboLot.Items.Add(id);
        _cboLot.SelectedItem = _options.LotIds.Contains(_options.DefaultGateLotId)
            ? _options.DefaultGateLotId
            : _options.LotIds.FirstOrDefault();
        var topBar = UiKit.Buttons(new Label { Text = "Bãi đang trực:", AutoSize = true, Font = Theme.Bold, Margin = new Padding(6, 9, 6, 3) }, _cboLot);
        topBar.Padding = new Padding(4, 2, 4, 6);
        topBar.Dock = DockStyle.Top;

        // ----- Vào bãi -----
        _cboInType.Items.AddRange(new object[]
        {
            new Choice<VehicleType>("Xe máy (kể cả xe máy điện)", VehicleType.Motorbike),
            new Choice<VehicleType>("Xe đạp", VehicleType.Bicycle),
            new Choice<VehicleType>("Xe đạp điện", VehicleType.ElectricBike)
        });
        _cboInType.SelectedIndex = 0;

        var inTable = UiKit.FormTable(120);
        UiKit.Row(inTable, "Mã thẻ", _txtInCard);
        UiKit.Row(inTable, "Loại xe", _cboInType);
        UiKit.Row(inTable, "Biển số", _txtInPlate);
        UiKit.Row(inTable, "Ảnh lúc vào", UiKit.WithButton(_txtInImage,
            UiKit.MakeButton("Chọn ảnh…", (_, _) => BrowseImage(_txtInImage), ButtonKind.Secondary)));
        UiKit.Row(inTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Cho xe vào", async (_, _) => await CheckInAsync(), ButtonKind.Success)));

        // ----- Ra bãi -----
        _chkMismatch.CheckedChanged += (_, _) => _txtMismatchReason.Enabled = _chkMismatch.Checked;
        var outTable = UiKit.FormTable(120);
        UiKit.Row(outTable, "Mã thẻ", _txtOutCard);
        UiKit.Row(outTable, "Biển số lúc ra", _txtOutPlate);
        UiKit.Row(outTable, "Ảnh lúc ra", UiKit.WithButton(_txtOutImage,
            UiKit.MakeButton("Chọn ảnh…", (_, _) => BrowseImage(_txtOutImage), ButtonKind.Secondary)));
        UiKit.Row(outTable, "Thanh toán", _cboOutPay);
        UiKit.Row(outTable, "Mã tham chiếu", _txtOutRef);
        UiKit.Row(outTable, string.Empty, _chkMismatch);
        UiKit.Row(outTable, "Lý do ngoại lệ", _txtMismatchReason);
        UiKit.Row(outTable, "Ghi chú", _txtOutNote);
        UiKit.Row(outTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Xem trước phí", async (_, _) => await PreviewAsync(), ButtonKind.Secondary),
            UiKit.MakeButton("Xuất xe & thu tiền", async (_, _) => await CheckOutAsync(), ButtonKind.Success)));
        UiKit.Row(outTable, string.Empty, _lblPreview);

        // ----- Mất thẻ tại cổng -----
        var searchTable = UiKit.FormTable(120);
        UiKit.Row(searchTable, "Từ khóa", _txtKeyword);
        UiKit.Row(searchTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Tìm lượt đang mở", async (_, _) => await SearchAsync(), ButtonKind.Secondary)));

        var lostTable = UiKit.FormTable(120);
        UiKit.Row(lostTable, "Lý do / xác minh", _txtLostReason);
        UiKit.Row(lostTable, "Thanh toán", _cboLostPay);
        UiKit.Row(lostTable, "Mã tham chiếu", _txtLostRef);
        UiKit.Row(lostTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Xử lý mất thẻ & xuất xe", async (_, _) => await LostCardAsync(), ButtonKind.Danger)));

        // Xếp dọc có thanh cuộn: lưới kết quả luôn cao tối thiểu 150px kể cả khi cửa sổ nhỏ
        _gridSessions.Height = 150;
        var lostPanel = UiKit.Stack(searchTable, _gridSessions, lostTable);

        // ----- Bố cục 3 cột + nhật ký -----
        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        columns.Controls.Add(UiKit.Group("UC-01 · Tiếp nhận xe vào", UiKit.Stack(inTable)), 0, 0);
        columns.Controls.Add(UiKit.Group("UC-02 · Xuất xe và thanh toán", UiKit.Stack(outTable)), 1, 0);
        columns.Controls.Add(UiKit.Group("UC-03 · Xử lý mất thẻ tại cổng", lostPanel), 2, 0);

        var logGroup = UiKit.Group("Nhật ký thao tác", _txtLog);
        logGroup.Dock = DockStyle.Bottom;
        logGroup.Height = 110;

        Controls.Add(columns);
        Controls.Add(logGroup);
        Controls.Add(topBar);
    }

    private string SelectedLotId => _cboLot.SelectedItem as string
        ?? throw new ParkingDomainException("Vui lòng chọn bãi đang trực.");

    private async Task LoadPaymentMethodsAsync()
    {
        await UiKit.SafeRunAsync(this, () =>
        {
            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var methods = gate.GetPaymentMethods();

            _cboOutPay.DataSource = methods.ToList();
            _cboOutPay.DisplayMember = nameof(PaymentMethodDto.DisplayName);
            _cboOutPay.ValueMember = nameof(PaymentMethodDto.Code);

            // BR06: chỉ hiện phương thức cho phép khi mất thẻ (nạp động, không kiểm kiểu cụ thể)
            _cboLostPay.DataSource = methods.Where(m => m.AllowedForLostCard).ToList();
            _cboLostPay.DisplayMember = nameof(PaymentMethodDto.DisplayName);
            _cboLostPay.ValueMember = nameof(PaymentMethodDto.Code);
            return Task.CompletedTask;
        });
    }

    // ============================ UC-01 ============================
    private async Task CheckInAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            var type = ((Choice<VehicleType>)_cboInType.SelectedItem!).Value;
            string image = string.IsNullOrWhiteSpace(_txtInImage.Text)
                ? $"camera/lane-in/{DateTime.Now:yyyyMMdd_HHmmss}.jpg" // ảnh giả lập từ camera làn vào
                : _txtInImage.Text.Trim();

            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var session = await gate.CheckInAsync(new CheckInRequest(
                _txtInCard.Text, SelectedLotId, type, _txtInPlate.Text, image));

            Log($"VÀO  | {session.SessionId} | thẻ {session.CardId} | {FrmMain.VehicleText(session.VehicleType)} " +
                $"{session.LicensePlate ?? "(không biển)"} | {session.CheckInTime:dd/MM HH:mm}");
            _txtInCard.Clear();
            _txtInPlate.Clear();
            _txtInImage.Clear();
            _txtInCard.Focus();
        });
    }

    // ============================ UC-02 ============================
    private async Task PreviewAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var p = await gate.PreviewCheckOutAsync(_txtOutCard.Text);

            string wallet = p.WalletBalance is null ? "thẻ vãng lai" : $"số dư ví {UiKit.Money(p.WalletBalance.Value)}";
            string warn = p.CardStatus == CardStatus.Lost ? "\n⚠ Thẻ đã báo mất → dùng khung UC-03." : string.Empty;
            _lblPreview.Text =
                $"Lượt {p.SessionId} — bãi {p.LotId} — {FrmMain.VehicleText(p.VehicleType)} {p.LicensePlate ?? "(không biển)"}\n" +
                $"Chủ thẻ: {p.OwnerName ?? "—"} ({wallet})\n" +
                $"Vào {p.CheckInTime:dd/MM/yyyy HH:mm} → {p.PreviewTime:dd/MM/yyyy HH:mm} ({p.Nights} đêm)\n" +
                $"Phí gửi {UiKit.Money(p.ParkingFee)} + phạt dự kiến {UiKit.Money(p.EstimatedFine)} = {UiKit.Money(p.TotalDue)}" +
                warn;
        });
    }

    private async Task CheckOutAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            string method = _cboOutPay.SelectedValue as string
                ?? throw new ParkingDomainException("Vui lòng chọn phương thức thanh toán.");

            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var payment = await gate.CheckOutAsync(new CheckOutRequest(
                CardId: _txtOutCard.Text,
                LotId: SelectedLotId,
                LicensePlate: _txtOutPlate.Text,
                PaymentMethodCode: method,
                PaymentRef: NullIfEmpty(_txtOutRef.Text),
                CheckOutImageUrl: NullIfEmpty(_txtOutImage.Text) ?? $"camera/lane-out/{DateTime.Now:yyyyMMdd_HHmmss}.jpg",
                Note: NullIfEmpty(_txtOutNote.Text),
                ConfirmPlateMismatch: _chkMismatch.Checked,
                MismatchReason: NullIfEmpty(_txtMismatchReason.Text)));

            Log($"RA   | {payment.SessionId} | {payment.MethodCode} | thu {UiKit.Money(payment.Amount)} | {payment.PaidAt:dd/MM HH:mm}");
            UiKit.Info(this, $"Đã thu {UiKit.Money(payment.Amount)} ({payment.MethodCode}). Mở cổng ra.");
            _txtOutCard.Clear();
            _txtOutPlate.Clear();
            _txtOutImage.Clear();
            _txtOutRef.Clear();
            _txtOutNote.Clear();
            _chkMismatch.Checked = false;
            _txtMismatchReason.Clear();
            _lblPreview.Text = string.Empty;
        });
    }

    // ============================ UC-03 ============================
    private async Task SearchAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var sessions = await gate.SearchActiveSessionsAsync(_txtKeyword.Text, SelectedLotId);

            UiKit.Bind(_gridSessions, sessions,
                (nameof(ActiveSessionDto.SessionId), "Mã lượt"),
                (nameof(ActiveSessionDto.CardId), "Mã thẻ"),
                (nameof(ActiveSessionDto.LicensePlate), "Biển số"),
                (nameof(ActiveSessionDto.VehicleType), "Loại xe"),
                (nameof(ActiveSessionDto.CheckInTime), "Giờ vào"),
                (nameof(ActiveSessionDto.CheckInImageUrl), "Ảnh vào"),
                (nameof(ActiveSessionDto.OwnerName), "Chủ thẻ"));
            Log($"TÌM  | \"{_txtKeyword.Text}\" tại {SelectedLotId}: {sessions.Count} lượt đang mở");
        });
    }

    private async Task LostCardAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            if (_gridSessions.CurrentRow?.DataBoundItem is not ActiveSessionDto selected)
                throw new ParkingDomainException("Vui lòng tìm và chọn lượt gửi cần xử lý mất thẻ.");
            string method = _cboLostPay.SelectedValue as string
                ?? throw new ParkingDomainException("Vui lòng chọn phương thức thanh toán.");

            var confirm = MessageBox.Show(this,
                $"Xác nhận khóa vĩnh viễn thẻ {selected.CardId} và lập biên bản mất thẻ cho lượt {selected.SessionId}?",
                "Xác nhận mất thẻ", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            using var scope = _services.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<IGateService>();
            var payment = await gate.CheckOutLostCardAsync(new LostCardRequest(
                SessionId: selected.SessionId,
                LotId: SelectedLotId,
                PaymentMethodCode: method,
                Reason: _txtLostReason.Text,
                PaymentRef: NullIfEmpty(_txtLostRef.Text),
                CheckOutImageUrl: $"camera/lane-out/{DateTime.Now:yyyyMMdd_HHmmss}.jpg"));

            Log($"MẤT THẺ | {payment.SessionId} | thẻ {selected.CardId} đã khóa | thu {UiKit.Money(payment.Amount)} ({payment.MethodCode})");
            UiKit.Info(this, $"Đã lập biên bản mất thẻ và thu {UiKit.Money(payment.Amount)}. Mở cổng ra.");
            _txtLostReason.Clear();
            _txtLostRef.Clear();
            _gridSessions.DataSource = null;
        });
    }

    // ============================ Hỗ trợ ============================
    private void BrowseImage(TextBox target)
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Chọn ảnh chụp phương tiện",
            Filter = "Ảnh (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|Tất cả (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            target.Text = dlg.FileName;
    }

    private void Log(string line)
    {
        // Xuống dòng TRƯỚC mỗi mục (trừ mục đầu) để ô nhật ký không cuộn tới một dòng trống
        if (_txtLog.TextLength > 0) _txtLog.AppendText(Environment.NewLine);
        _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}");
    }

    private static string? NullIfEmpty(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
