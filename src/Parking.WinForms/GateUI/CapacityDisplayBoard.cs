using Parking.Domain.Patterns;

namespace Parking.WinForms.GateUI;

/// <summary>
/// Observer phía giao diện (GateUI::CapacityDisplayBoard): cập nhật số chỗ trống và cảnh báo
/// tại đúng dòng của phân khu (args.LotId, args.VehicleType) trên FrmMain.
/// OverloadAlertObserver được Subscribe ở Program.cs trước, nên LastWarning đã cập nhật xong khi bảng chạy.
/// </summary>
public sealed class CapacityDisplayBoard : ICapacityObserver
{
    private readonly FrmMain _frmMain;
    private readonly OverloadAlertObserver _overloadAlert;

    public CapacityDisplayBoard(FrmMain frmMain, OverloadAlertObserver overloadAlert)
    {
        _frmMain = frmMain;
        _overloadAlert = overloadAlert;
    }

    public void OnCapacityChanged(CapacityChangedEventArgs args)
    {
        _frmMain.UpdateZoneSlots(args.LotId, args.VehicleType, args.AvailableSlots, args.Capacity);
        _frmMain.SetZoneWarning(args.LotId, args.VehicleType, _overloadAlert.LastWarning);
    }
}
