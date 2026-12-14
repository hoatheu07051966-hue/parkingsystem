using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.WinForms.Bootstrap;

namespace Parking.WinForms.ManagementUI;

/// <summary>Báo cáo doanh thu và vi phạm (UC-10) — chỉ hiển thị với Quản lý bãi xe, gọi IReportService.</summary>
public sealed class UcReport : UserControl
{
    private readonly IServiceProvider _services;
    private readonly ParkingUiOptions _options;

    private readonly DateTimePicker _dtpFrom = new() { Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _dtpTo = new() { Format = DateTimePickerFormat.Short };
    private readonly ComboBox _cboLot = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _lblSummary = new() { AutoSize = true, Font = new Font("Segoe UI", 10.5F, FontStyle.Bold), ForeColor = Theme.Success };
    private readonly DataGridView _gridSummary = UiKit.Grid();
    private readonly DataGridView _gridDetail = UiKit.Grid();

    public UcReport(IServiceProvider services, ParkingUiOptions options)
    {
        _services = services;
        _options = options;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        _dtpFrom.Value = new DateTime(DateTime.Today.Year, 1, 1);
        _dtpTo.Value = DateTime.Today;
        _cboLot.Items.Add(new Choice<string?>("Tất cả các bãi", null));
        foreach (var id in _options.LotIds)
            _cboLot.Items.Add(new Choice<string?>(id, id));
        _cboLot.SelectedIndex = 0;

        var filter = UiKit.FormTable(110);
        UiKit.Row(filter, "Từ ngày", _dtpFrom);
        UiKit.Row(filter, "Đến ngày", _dtpTo);
        UiKit.Row(filter, "Bãi xe", _cboLot);
        UiKit.Row(filter, string.Empty, UiKit.Buttons(
            UiKit.MakeButton("Báo cáo doanh thu", async (_, _) => await RevenueAsync()),
            UiKit.MakeButton("Báo cáo vi phạm", async (_, _) => await ViolationsAsync())));
        UiKit.Row(filter, string.Empty, _lblSummary);
        filter.Dock = DockStyle.Top;

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(UiKit.Group("Tổng hợp", _gridSummary));
        split.Panel2.Controls.Add(UiKit.Group("Chi tiết", _gridDetail));

        Controls.Add(split);
        Controls.Add(filter);
    }

    private ReportQuery BuildQuery()
        => new(DateOnly.FromDateTime(_dtpFrom.Value), DateOnly.FromDateTime(_dtpTo.Value),
            ((Choice<string?>)_cboLot.SelectedItem!).Value);

    private async Task RevenueAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var reports = scope.ServiceProvider.GetRequiredService<IReportService>();
            var r = await reports.GetRevenueSummaryAsync(BuildQuery());

            _lblSummary.Text =
                $"Tổng doanh thu: {UiKit.Money(r.TotalRevenue)}  |  Phí gửi: {UiKit.Money(r.TotalParkingFee)}  |  " +
                $"Tiền phạt: {UiKit.Money(r.TotalFine)}  |  Số hóa đơn: {r.PaymentCount}";

            UiKit.Bind(_gridSummary, r.ByMethod,
                (nameof(RevenueByMethodDto.MethodCode), "Phương thức"),
                (nameof(RevenueByMethodDto.Count), "Số hóa đơn"),
                (nameof(RevenueByMethodDto.Amount), "Số tiền"));
            _gridDetail.DataSource = null;
        });
    }

    private async Task ViolationsAsync()
    {
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var reports = scope.ServiceProvider.GetRequiredService<IReportService>();
            var r = await reports.GetViolationReportAsync(BuildQuery());

            _lblSummary.Text = $"Số biên bản: {r.TotalRecords}  |  Tổng tiền phạt: {UiKit.Money(r.TotalFine)}";

            UiKit.Bind(_gridSummary, r.ByType,
                (nameof(ViolationSummaryDto.Code), "Mã vi phạm"),
                (nameof(ViolationSummaryDto.Name), "Tên"),
                (nameof(ViolationSummaryDto.Count), "Số biên bản"),
                (nameof(ViolationSummaryDto.TotalFine), "Tổng phạt"));
            UiKit.Bind(_gridDetail, r.Items,
                (nameof(ViolationItemDto.RecordId), "Số BB"),
                (nameof(ViolationItemDto.SessionId), "Lượt gửi"),
                (nameof(ViolationItemDto.Code), "Mã vi phạm"),
                (nameof(ViolationItemDto.OccurredAt), "Thời điểm"),
                (nameof(ViolationItemDto.FineApplied), "Tiền phạt"),
                (nameof(ViolationItemDto.Status), "Trạng thái"),
                (nameof(ViolationItemDto.Note), "Ghi chú"));
        });
    }
}
