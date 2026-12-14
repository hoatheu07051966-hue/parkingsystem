using Parking.Domain.Entities;
using Parking.Domain.Enums;

namespace Parking.Application.ServiceContracts;

/// <summary>Cổng vào/ra — Presentation chỉ gọi qua giao diện này (DIP).</summary>
public interface IGateService
{
    Task<ParkingSession> CheckInAsync(CheckInRequest req);
    Task<CheckOutPreviewDto> PreviewCheckOutAsync(string cardId);
    Task<Payment> CheckOutAsync(CheckOutRequest req);
    Task<Payment> CheckOutLostCardAsync(LostCardRequest req);
    Task<ParkingLotStatusDto> GetLotStatusAsync(string lotId);
    Task<IReadOnlyList<ActiveSessionDto>> SearchActiveSessionsAsync(string? kw, string lotId);
    IReadOnlyList<PaymentMethodDto> GetPaymentMethods();
}

public interface IAuthService
{
    Task<Employee> LoginAsync(string username, string password);
}

/// <summary>Phiên đăng nhập hiện tại (chỉ đọc) — kiểm quyền ở tầng Service (BR10).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string EmployeeId { get; }
    string FullName { get; }
    EmployeeRole Role { get; }
    bool CanManageCards();
    bool CanManagePricing();
    bool CanViewReports();
}

/// <summary>ISP: giao diện hẹp Phân hệ 2 cung cấp cho Phân hệ 1.</summary>
public interface IGateCardOperations
{
    Task<ParkingCard> GetUsableCardAsync(string id);
    void MarkCardLost(ParkingCard card);
}

public interface ICardManagementService : IGateCardOperations
{
    Task<CardHolder> RegisterHolderAsync(RegisterHolderDto dto);
    Task<ParkingCard> IssueCardAsync(IssueCardDto dto);
    Task<WalletTransaction> TopUpAsync(TopUpRequest req);
    Task LockCardAsync(string id);
    Task UnlockCardAsync(string id);
    Task ReportLostOutsideGateAsync(string id, string reason);
    Task<IReadOnlyList<WalletTransaction>> GetTransactionsAsync(string id);
}

/// <summary>ISP: 2 hàm đọc chính sách cho Phân hệ 1.</summary>
public interface IPolicyProvider
{
    Task<IReadOnlyList<PricingRule>> GetPricingRulesInRangeAsync(VehicleType t, DateOnly d1, DateOnly d2);
    Task<ViolationType> GetViolationTypeByCodeAsync(string code, DateOnly at);
}

public interface IPolicyService : IPolicyProvider
{
    Task SavePricingRuleAsync(PricingRule r);
    Task SaveViolationTypeAsync(ViolationType v);
}

public interface IReportService
{
    Task<RevenueReportDto> GetRevenueSummaryAsync(ReportQuery q);
    Task<ViolationReportDto> GetViolationReportAsync(ReportQuery q);
}
