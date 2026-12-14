using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.WinForms.Bootstrap;

namespace Parking.WinForms.ManagementUI;

/// <summary>Cấu hình biểu phí và mức phạt (UC-09) — chỉ hiển thị với Quản lý bãi xe, gọi IPolicyService.</summary>
public sealed class UcPricingAndViolation : UserControl
{
    private readonly IServiceProvider _services;

    // Xem biểu phí
    private readonly ComboBox _cboViewType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _dtpViewFrom = new() { Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _dtpViewTo = new() { Format = DateTimePickerFormat.Short };
    private readonly DataGridView _gridRules = UiKit.Grid();

    // Form quy tắc giá
    private readonly TextBox _txtRuleId = new();
    private readonly TextBox _txtSlotName = new();
    private readonly ComboBox _cboRuleType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _dtpStart = TimePicker(6);
    private readonly DateTimePicker _dtpEnd = TimePicker(18);
    private readonly NumericUpDown _numPrice = new() { Minimum = 0, Maximum = 1_000_000, Increment = 500, ThousandsSeparator = true };
    private readonly DateTimePicker _dtpRuleFrom = new() { Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _dtpRuleTo = new() { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };

    // Mức phạt
    private readonly ComboBox _cboViewCode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _dtpViewAt = new() { Format = DateTimePickerFormat.Short };
    private readonly Label _lblViolation = new() { AutoSize = true, ForeColor = Theme.PrimaryDark };
    private readonly TextBox _txtVtId = new();
    private readonly ComboBox _cboVtCode = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _txtVtName = new();
    private readonly NumericUpDown _numFine = new() { Minimum = 0, Maximum = 10_000_000, Increment = 10_000, ThousandsSeparator = true };
    private readonly DateTimePicker _dtpVtFrom = new() { Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _dtpVtTo = new() { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };

    public UcPricingAndViolation(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        Load += async (_, _) => await LoadRulesAsync();
    }

    private static DateTimePicker TimePicker(int hour) => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "HH:mm",
        ShowUpDown = true,
        Value = DateTime.Today.AddHours(hour)
    };

    private static Choice<VehicleType>[] VehicleChoices() => new[]
    {
        new Choice<VehicleType>("Xe máy", VehicleType.Motorbike),
        new Choice<VehicleType>("Xe đạp", VehicleType.Bicycle),
        new Choice<VehicleType>("Xe đạp điện", VehicleType.ElectricBike)
    };

    private void InitializeComponent()
    {
        string[] codes = { ViolationType.LostCardCode, ViolationType.OvernightCode, ViolationType.PlateMismatchCode };

        _cboViewType.Items.AddRange(VehicleChoices());
        _cboViewType.SelectedIndex = 0;
        _cboRuleType.Items.AddRange(VehicleChoices());
        _cboRuleType.SelectedIndex = 0;
        _cboViewCode.Items.AddRange(codes);
        _cboViewCode.SelectedIndex = 1;
        _cboVtCode.Items.AddRange(codes);
        _dtpViewFrom.Value = new DateTime(DateTime.Today.Year, 1, 1);
        _dtpViewTo.Value = DateTime.Today.AddYears(1);
        _dtpRuleFrom.Value = DateTime.Today;
        _dtpVtFrom.Value = DateTime.Today;

        // ----- Cột trái: biểu phí -----
        var viewTable = UiKit.FormTable(120);
        UiKit.Row(viewTable, "Loại xe", _cboViewType);
        UiKit.Row(viewTable, "Hiệu lực từ", _dtpViewFrom);
        UiKit.Row(viewTable, "đến", _dtpViewTo);
        UiKit.Row(viewTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Xem biểu phí", async (_, _) => await LoadRulesAsync(), ButtonKind.Secondary)));

        var ruleTable = UiKit.FormTable(120);
        UiKit.Row(ruleTable, "Mã quy tắc", _txtRuleId);
        UiKit.Row(ruleTable, "Tên khung giờ", _txtSlotName);
        UiKit.Row(ruleTable, "Loại xe", _cboRuleType);
        UiKit.Row(ruleTable, "Bắt đầu [", _dtpStart);
        UiKit.Row(ruleTable, "Kết thúc )", _dtpEnd);
        UiKit.Row(ruleTable, "Đơn giá (VND)", _numPrice);
        UiKit.Row(ruleTable, "Hiệu lực từ", _dtpRuleFrom);
        UiKit.Row(ruleTable, "Hiệu lực đến", _dtpRuleTo);
        UiKit.Row(ruleTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Lưu quy tắc giá", async (_, _) => await SaveRuleAsync())));

        _gridRules.SelectionChanged += (_, _) => FillRuleForm();

        var leftPanel = new Panel { Dock = DockStyle.Fill };
        leftPanel.Controls.Add(_gridRules);
        ruleTable.Dock = DockStyle.Bottom;
        leftPanel.Controls.Add(ruleTable);
        viewTable.Dock = DockStyle.Top;
        leftPanel.Controls.Add(viewTable);

        // ----- Cột phải: mức phạt -----
        var vtViewTable = UiKit.FormTable(120);
        UiKit.Row(vtViewTable, "Mã vi phạm", _cboViewCode);
        UiKit.Row(vtViewTable, "Tại ngày", _dtpViewAt);
        UiKit.Row(vtViewTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Tra mức phạt hiệu lực", async (_, _) => await LoadViolationAsync(), ButtonKind.Secondary)));
        UiKit.Row(vtViewTable, string.Empty, _lblViolation);

        var vtTable = UiKit.FormTable(120);
        UiKit.Row(vtTable, "Mã dòng", _txtVtId);
        UiKit.Row(vtTable, "Mã nghiệp vụ", _cboVtCode);
        UiKit.Row(vtTable, "Tên hiển thị", _txtVtName);
        UiKit.Row(vtTable, "Mức phạt (VND)", _numFine);
        UiKit.Row(vtTable, "Hiệu lực từ", _dtpVtFrom);
        UiKit.Row(vtTable, "Hiệu lực đến", _dtpVtTo);
        UiKit.Row(vtTable, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Lưu mức phạt", async (_, _) => await SaveViolationAsync())));
        UiKit.Row(vtTable, string.Empty, new Label
        {
            Text = "Đổi mức phạt: tạo mã dòng mới với ngày hiệu lực mới và đặt ngày kết thúc cho phiên bản cũ.\n" +
                   "Hai phiên bản cùng mã nghiệp vụ không được chồng lấn hiệu lực (BR08).",
            AutoSize = true,
            ForeColor = Theme.Muted
        });

        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        columns.Controls.Add(UiKit.Group("Biểu phí theo khung giờ [StartTime, EndTime)", leftPanel), 0, 0);
        columns.Controls.Add(UiKit.Group("Danh mục mức phạt vi phạm", UiKit.Stack(vtViewTable, vtTable)), 1, 0);
        Controls.Add(columns);
    }

    private async Task LoadRulesAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            var type = ((Choice<VehicleType>)_cboViewType.SelectedItem!).Value;
            using var scope = _services.CreateScope();
            var policy = scope.ServiceProvider.GetRequiredService<IPolicyService>();
            var rules = await policy.GetPricingRulesInRangeAsync(type,
                DateOnly.FromDateTime(_dtpViewFrom.Value), DateOnly.FromDateTime(_dtpViewTo.Value));

            UiKit.Bind(_gridRules, rules.Select(r => new
                {
                    r.RuleId,
                    r.SlotName,
                    r.VehicleType,
                    Start = r.StartTime.ToString("HH:mm"),
                    End = r.EndTime.ToString("HH:mm"),
                    r.UnitPrice,
                    From = r.EffectiveFrom.ToString("dd/MM/yyyy"),
                    To = r.EffectiveTo?.ToString("dd/MM/yyyy") ?? "(vô thời hạn)"
                }),
                ("RuleId", "Mã"), ("SlotName", "Khung giờ"), ("VehicleType", "Loại xe"), ("Start", "Bắt đầu"),
                ("End", "Kết thúc"), ("UnitPrice", "Đơn giá"), ("From", "Hiệu lực từ"), ("To", "Hiệu lực đến"));
        });
    }

    private void FillRuleForm()
    {
        var row = _gridRules.CurrentRow;
        if (row is null || row.Index < 0 || _gridRules.Columns["RuleId"] is null)
            return;

        _txtRuleId.Text = row.Cells["RuleId"].Value?.ToString() ?? string.Empty;
        _txtSlotName.Text = row.Cells["SlotName"].Value?.ToString() ?? string.Empty;
        if (row.Cells["VehicleType"].Value is VehicleType vt)
            _cboRuleType.SelectedItem = _cboRuleType.Items.Cast<Choice<VehicleType>>().First(c => c.Value == vt);
        if (TimeOnly.TryParse(row.Cells["Start"].Value?.ToString(), out var start))
            _dtpStart.Value = DateTime.Today.Add(start.ToTimeSpan());
        if (TimeOnly.TryParse(row.Cells["End"].Value?.ToString(), out var end))
            _dtpEnd.Value = DateTime.Today.Add(end.ToTimeSpan());
        if (row.Cells["UnitPrice"].Value is long price)
            _numPrice.Value = Math.Min(price, (long)_numPrice.Maximum);
    }

    private async Task SaveRuleAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            var type = ((Choice<VehicleType>)_cboRuleType.SelectedItem!).Value;
            var start = new TimeOnly(_dtpStart.Value.Hour, _dtpStart.Value.Minute);
            var end = new TimeOnly(_dtpEnd.Value.Hour, _dtpEnd.Value.Minute);
            DateOnly? to = _dtpRuleTo.Checked ? DateOnly.FromDateTime(_dtpRuleTo.Value) : null;

            var rule = new PricingRule(_txtRuleId.Text, _txtSlotName.Text, type, start, end,
                (long)_numPrice.Value, DateOnly.FromDateTime(_dtpRuleFrom.Value), to);

            using var scope = _services.CreateScope();
            var policy = scope.ServiceProvider.GetRequiredService<IPolicyService>();
            await policy.SavePricingRuleAsync(rule);
            UiKit.Info(this, $"Đã lưu quy tắc {rule.RuleId}.");
        });
        await LoadRulesAsync();
    }

    private async Task LoadViolationAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            string code = (string)_cboViewCode.SelectedItem!;
            using var scope = _services.CreateScope();
            var policy = scope.ServiceProvider.GetRequiredService<IPolicyService>();
            var v = await policy.GetViolationTypeByCodeAsync(code, DateOnly.FromDateTime(_dtpViewAt.Value));

            _lblViolation.Text = $"{v.ViolationTypeId} — {v.Name}: {UiKit.Money(v.FineAmount)} " +
                                 $"(từ {v.EffectiveFrom:dd/MM/yyyy} đến {(v.EffectiveTo is null ? "vô thời hạn" : v.EffectiveTo.Value.ToString("dd/MM/yyyy"))})";
            _txtVtId.Text = v.ViolationTypeId;
            _cboVtCode.Text = v.Code;
            _txtVtName.Text = v.Name;
            _numFine.Value = Math.Min(v.FineAmount, (long)_numFine.Maximum);
            _dtpVtFrom.Value = v.EffectiveFrom.ToDateTime(TimeOnly.MinValue);
            _dtpVtTo.Checked = v.EffectiveTo is not null;
            if (v.EffectiveTo is not null)
                _dtpVtTo.Value = v.EffectiveTo.Value.ToDateTime(TimeOnly.MinValue);
        });
    }

    private async Task SaveViolationAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            DateOnly? to = _dtpVtTo.Checked ? DateOnly.FromDateTime(_dtpVtTo.Value) : null;
            var v = new ViolationType(_txtVtId.Text, _cboVtCode.Text, _txtVtName.Text, (long)_numFine.Value,
                DateOnly.FromDateTime(_dtpVtFrom.Value), to);

            using var scope = _services.CreateScope();
            var policy = scope.ServiceProvider.GetRequiredService<IPolicyService>();
            await policy.SaveViolationTypeAsync(v);
            UiKit.Info(this, $"Đã lưu mức phạt {v.ViolationTypeId} ({v.Code}).");
        });
    }
}
