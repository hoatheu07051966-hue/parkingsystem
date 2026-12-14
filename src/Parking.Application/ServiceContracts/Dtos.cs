using Parking.Domain.Enums;

namespace Parking.Application.ServiceContracts;

// ---------------- Phân hệ 1: Cổng ----------------

public sealed record CheckInRequest(
    string CardId,
    string LotId,
    VehicleType VehicleType,
    string? LicensePlate,
    string CheckInImageUrl);

public sealed record CheckOutRequest(
    string CardId,
    string LotId,
    string? LicensePlate,
    string PaymentMethodCode,
    string? PaymentRef = null,
    string? CheckOutImageUrl = null,
    string? Note = null,
    bool ConfirmPlateMismatch = false,
    string? MismatchReason = null);

public sealed record LostCardRequest(
    string SessionId,
    string LotId,
    string PaymentMethodCode,
    string Reason,
    string? PaymentRef = null,
    string? CheckOutImageUrl = null);

public sealed record CheckOutPreviewDto(
    string SessionId,
    string CardId,
    string LotId,
    VehicleType VehicleType,
    string? LicensePlate,
    DateTime CheckInTime,
    DateTime PreviewTime,
    string CheckInImageUrl,
    int Nights,
    long ParkingFee,
    long EstimatedFine,
    long TotalDue,
    CardStatus CardStatus,
    bool SupportsAutoDebit,
    long? WalletBalance,
    string? OwnerName);

public sealed record ZoneStatusDto(
    string ZoneId,
    VehicleType VehicleType,
    int Capacity,
    int OccupiedCount)
{
    public int AvailableSlots => Capacity - OccupiedCount;
}

public sealed record ParkingLotStatusDto(
    string LotId,
    string Name,
    string Location,
    LotStatus Status,
    IReadOnlyList<ZoneStatusDto> Zones);

public sealed record PaymentMethodDto(string Code, string DisplayName, bool AllowedForLostCard);

public sealed record ActiveSessionDto(
    string SessionId,
    string CardId,
    string? LicensePlate,
    VehicleType VehicleType,
    DateTime CheckInTime,
    string CheckInImageUrl,
    string? OwnerName);

// ---------------- Phân hệ 2: Thẻ, chính sách, báo cáo ----------------

public sealed record TopUpRequest(
    string CardId,
    long Amount,
    TopUpChannel Channel,
    string? BankRef = null,
    string? Note = null);

public sealed record RegisterHolderDto(
    string HolderId,
    bool IsStaff,
    string IdentityCode,
    string FullName,
    string Phone,
    string Email,
    string DepartmentOrFaculty,
    DateOnly? DateOfBirth = null);

/// <summary>HolderId = null → phát hành GuestCard (thẻ vãng lai); có HolderId → MemberCard.</summary>
public sealed record IssueCardDto(string CardId, string? HolderId);

public sealed record ReportQuery(DateOnly From, DateOnly To, string? LotId = null);

public sealed record RevenueByMethodDto(string MethodCode, int Count, long Amount);

public sealed record RevenueReportDto(
    DateOnly From,
    DateOnly To,
    string? LotId,
    long TotalRevenue,
    long TotalParkingFee,
    long TotalFine,
    int PaymentCount,
    IReadOnlyList<RevenueByMethodDto> ByMethod);

public sealed record ViolationSummaryDto(string Code, string Name, int Count, long TotalFine);

public sealed record ViolationItemDto(
    int RecordId,
    string SessionId,
    string Code,
    DateTime OccurredAt,
    long FineApplied,
    ViolationStatus Status,
    string? Note);

public sealed record ViolationReportDto(
    DateOnly From,
    DateOnly To,
    int TotalRecords,
    long TotalFine,
    IReadOnlyList<ViolationSummaryDto> ByType,
    IReadOnlyList<ViolationItemDto> Items);
