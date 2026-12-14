using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.WinForms.Bootstrap;

namespace Parking.WinForms.ManagementUI;

/// <summary>
/// Quản lý thẻ & ví (UC-06, UC-07, UC-08). Nhân viên trực cổng chỉ thấy tab nạp ví + lịch sử;
/// Quản lý bãi xe thấy thêm đăng ký chủ thẻ, phát hành thẻ, khóa/mở khóa/báo mất.
/// </summary>
public sealed class UcCardManagement : UserControl
{
    private readonly IServiceProvider _services;
    private readonly ICurrentUser _currentUser;

    // Nạp ví
    private readonly TextBox _txtTopCard = new();
    private readonly NumericUpDown _numAmount = new() { Minimum = 0, Maximum = 10_000_000, Increment = 10_000, ThousandsSeparator = true, Value = 50_000 };
    private readonly ComboBox _cboChannel = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtBankRef = new();
    private readonly TextBox _txtTopNote = new();
    private readonly Label _lblBalance = new() { AutoSize = true, ForeColor = Theme.Success, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
    private readonly DataGridView _gridTx = UiKit.Grid();

    // Chủ thẻ
    private readonly TextBox _txtHolderId = new();
    private readonly ComboBox _cboHolderType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtIdentity = new();
    private readonly TextBox _txtFullName = new();
    private readonly TextBox _txtPhone = new();
    private readonly TextBox _txtEmail = new();
    private readonly TextBox _txtDepartment = new();
    private readonly DateTimePicker _dtpDob = new() { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };

    // Phát hành thẻ
    private readonly TextBox _txtNewCardId = new();
    private readonly TextBox _txtIssueHolderId = new();

    // Khóa / mở / báo mất
    private readonly TextBox _txtStateCard = new();
    private readonly TextBox _txtLostReason = new();

    public UcCardManagement(IServiceProvider services, ICurrentUser currentUser)
    {
        _services = services;
        _currentUser = currentUser;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildTopUpPage());

        // BR10 (lớp giao diện): chỉ Quản lý thấy các tab quản trị thẻ; Service vẫn kiểm quyền lần 2
        if (_currentUser.CanManageCards())
        {
            tabs.TabPages.Add(BuildHolderPage());
            tabs.TabPages.Add(BuildIssuePage());
            tabs.TabPages.Add(BuildStatePage());
        }
        Controls.Add(tabs);
    }

    // ============================ UC-06: Nạp ví ============================
    private TabPage BuildTopUpPage()
    {
        _cboChannel.Items.AddRange(new object[]
        {
            new Choice<TopUpChannel>("Tiền mặt", TopUpChannel.Cash),
            new Choice<TopUpChannel>("Chuyển khoản", TopUpChannel.BankTransfer)
        });
        _cboChannel.SelectedIndex = 0;

        var table = UiKit.FormTable();
        UiKit.Row(table, "Mã thẻ định danh", _txtTopCard);
        UiKit.Row(table, "Số tiền (VND)", _numAmount);
        UiKit.Row(table, "Kênh nạp", _cboChannel);
        UiKit.Row(table, "Mã tham chiếu NH", _txtBankRef);
        UiKit.Row(table, "Ghi chú", _txtTopNote);
        UiKit.Row(table, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Nạp tiền", async (_, _) => await TopUpAsync(), ButtonKind.Success),
            UiKit.MakeButton("Xem lịch sử ví", async (_, _) => await LoadHistoryAsync(), ButtonKind.Secondary)));
        UiKit.Row(table, string.Empty, _lblBalance);

        var page = new TabPage("Nạp ví & lịch sử") { Padding = new Padding(6) };
        page.Controls.Add(_gridTx);       // Fill
        table.Dock = DockStyle.Top;
        page.Controls.Add(table);
        return page;
    }

    private async Task TopUpAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            var channel = ((Choice<TopUpChannel>)_cboChannel.SelectedItem!).Value;
            using var scope = _services.CreateScope();
            var cards = scope.ServiceProvider.GetRequiredService<ICardManagementService>();
            var tx = await cards.TopUpAsync(new TopUpRequest(
                _txtTopCard.Text, (long)_numAmount.Value, channel, NullIfEmpty(_txtBankRef.Text), NullIfEmpty(_txtTopNote.Text)));

            _lblBalance.Text = $"Nạp thành công {UiKit.Money(tx.Amount)} — số dư mới: {UiKit.Money(tx.BalanceAfter)}";
            _txtBankRef.Clear();
            _txtTopNote.Clear();
            await LoadHistoryCoreAsync(cards, tx.CardId);
        });
    }

    private async Task LoadHistoryAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var cards = scope.ServiceProvider.GetRequiredService<ICardManagementService>();
            await LoadHistoryCoreAsync(cards, _txtTopCard.Text);
        });
    }

    private async Task LoadHistoryCoreAsync(ICardManagementService cards, string cardId)
    {
        var list = await cards.GetTransactionsAsync(cardId);
        if (list.Count > 0)
            _lblBalance.Text = $"Số dư hiện tại: {UiKit.Money(list[0].BalanceAfter)} ({list.Count} giao dịch)";
        else
            _lblBalance.Text = "Thẻ chưa có giao dịch ví.";

        UiKit.Bind(_gridTx, list.Select(t => new
            {
                t.TransactionId,
                t.CreatedAt,
                Type = TypeText(t.Type),
                Channel = t.TopUpChannel is null ? string.Empty : ChannelText(t.TopUpChannel.Value),
                t.Amount,
                t.BalanceAfter,
                t.BankReference,
                t.SessionId,
                t.Note
            }),
            ("TransactionId", "Mã chứng từ"), ("CreatedAt", "Thời gian"), ("Type", "Loại"),
            ("Channel", "Kênh nạp"), ("Amount", "Số tiền"), ("BalanceAfter", "Số dư sau"),
            ("BankReference", "Mã NH"), ("SessionId", "Lượt gửi"), ("Note", "Ghi chú"));
    }

    // ============================ UC-07: Đăng ký chủ thẻ ============================
    private TabPage BuildHolderPage()
    {
        _cboHolderType.Items.AddRange(new object[]
        {
            new Choice<bool>("Sinh viên (MSSV 8–10 chữ số)", false),
            new Choice<bool>("Cán bộ / giảng viên (MSCB dạng CB00125)", true)
        });
        _cboHolderType.SelectedIndex = 0;

        var table = UiKit.FormTable();
        UiKit.Row(table, "Mã chủ thẻ", _txtHolderId);
        UiKit.Row(table, "Loại chủ thẻ", _cboHolderType);
        UiKit.Row(table, "MSSV / MSCB", _txtIdentity);
        UiKit.Row(table, "Họ và tên", _txtFullName);
        UiKit.Row(table, "Điện thoại", _txtPhone);
        UiKit.Row(table, "Email", _txtEmail);
        UiKit.Row(table, "Khoa / Phòng ban", _txtDepartment);
        UiKit.Row(table, "Ngày sinh", _dtpDob);
        UiKit.Row(table, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Đăng ký chủ thẻ", async (_, _) => await RegisterHolderAsync())));

        var page = new TabPage("Đăng ký chủ thẻ") { Padding = new Padding(6), AutoScroll = true };
        table.Dock = DockStyle.Top;
        page.Controls.Add(table);
        return page;
    }

    private async Task RegisterHolderAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            bool isStaff = ((Choice<bool>)_cboHolderType.SelectedItem!).Value;
            DateOnly? dob = _dtpDob.Checked ? DateOnly.FromDateTime(_dtpDob.Value) : null;

            using var scope = _services.CreateScope();
            var cards = scope.ServiceProvider.GetRequiredService<ICardManagementService>();
            CardHolder holder = await cards.RegisterHolderAsync(new RegisterHolderDto(
                _txtHolderId.Text, isStaff, _txtIdentity.Text, _txtFullName.Text,
                _txtPhone.Text, _txtEmail.Text, _txtDepartment.Text, dob));

            UiKit.Info(this, $"Đã đăng ký chủ thẻ {holder.Id} — {holder.FullName}. Có thể phát hành thẻ ở tab kế tiếp.");
            _txtIssueHolderId.Text = holder.Id;
        });
    }

    // ============================ UC-07: Phát hành thẻ ============================
    private TabPage BuildIssuePage()
    {
        var table = UiKit.FormTable();
        UiKit.Row(table, "Mã thẻ RFID mới", _txtNewCardId);
        UiKit.Row(table, "Mã chủ thẻ", _txtIssueHolderId);
        UiKit.Row(table, string.Empty, new Label
        {
            Text = "Để trống mã chủ thẻ để phát hành thẻ vãng lai (GuestCard).",
            AutoSize = true,
            ForeColor = Theme.Muted
        });
        UiKit.Row(table, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Phát hành thẻ", async (_, _) => await IssueCardAsync())));

        var page = new TabPage("Phát hành thẻ") { Padding = new Padding(6) };
        table.Dock = DockStyle.Top;
        page.Controls.Add(table);
        return page;
    }

    private async Task IssueCardAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var cards = scope.ServiceProvider.GetRequiredService<ICardManagementService>();
            var card = await cards.IssueCardAsync(new IssueCardDto(_txtNewCardId.Text, NullIfEmpty(_txtIssueHolderId.Text)));

            string kind = card is MemberCard m ? $"thẻ định danh của {m.Owner.FullName}" : "thẻ vãng lai";
            UiKit.Info(this, $"Phát hành thành công {card.CardId} ({kind}).");
            _txtNewCardId.Clear();
        });
    }

    // ============================ UC-08: Khóa / mở khóa / báo mất ============================
    private TabPage BuildStatePage()
    {
        var table = UiKit.FormTable();
        UiKit.Row(table, "Mã thẻ", _txtStateCard);
        UiKit.Row(table, "Lý do báo mất", _txtLostReason);
        UiKit.Row(table, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Khóa thẻ", async (_, _) => await ChangeStateAsync("lock"), ButtonKind.Danger),
            UiKit.MakeButton("Mở khóa", async (_, _) => await ChangeStateAsync("unlock"), ButtonKind.Secondary),
            UiKit.MakeButton("Báo mất (ngoài bãi)", async (_, _) => await ChangeStateAsync("lost"), ButtonKind.Danger)));
        UiKit.Row(table, string.Empty, new Label
        {
            Text = "Báo mất sẽ khóa vĩnh viễn thẻ. Nếu xe còn trong bãi, hãy xử lý tại cổng (UC-03).",
            AutoSize = true,
            ForeColor = Theme.Muted
        });

        var page = new TabPage("Khóa / mở / báo mất") { Padding = new Padding(6) };
        table.Dock = DockStyle.Top;
        page.Controls.Add(table);
        return page;
    }

    private async Task ChangeStateAsync(string action)
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            string cardId = _txtStateCard.Text;
            if (action == "lost")
            {
                var confirm = MessageBox.Show(this, $"Khóa vĩnh viễn thẻ {cardId}? Thao tác không thể hoàn tác.",
                    "Xác nhận báo mất", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes) return;
            }

            using var scope = _services.CreateScope();
            var cards = scope.ServiceProvider.GetRequiredService<ICardManagementService>();
            switch (action)
            {
                case "lock":
                    await cards.LockCardAsync(cardId);
                    UiKit.Info(this, $"Đã khóa thẻ {cardId}.");
                    break;
                case "unlock":
                    await cards.UnlockCardAsync(cardId);
                    UiKit.Info(this, $"Đã mở khóa thẻ {cardId}.");
                    break;
                default:
                    await cards.ReportLostOutsideGateAsync(cardId, _txtLostReason.Text);
                    UiKit.Info(this, $"Đã báo mất thẻ {cardId}.");
                    _txtLostReason.Clear();
                    break;
            }
        });
    }

    // ============================ Hỗ trợ ============================
    private static string TypeText(TransactionType t) => t switch
    {
        TransactionType.TopUp => "Nạp tiền",
        TransactionType.ParkingDebit => "Trừ phí gửi xe",
        TransactionType.Refund => "Hoàn tiền",
        _ => t.ToString()
    };

    private static string ChannelText(TopUpChannel c)
        => c == TopUpChannel.Cash ? "Tiền mặt" : "Chuyển khoản";

    private static string? NullIfEmpty(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
