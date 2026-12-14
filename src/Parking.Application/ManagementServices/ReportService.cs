using Parking.Application.ServiceContracts;
using Parking.Domain.Exceptions;
using Parking.Domain.Repositories;

namespace Parking.Application.ManagementServices;

/// <summary>Báo cáo doanh thu và vi phạm (UC-10) — chỉ Quản lý bãi xe.</summary>
public sealed class ReportService : IReportService
{
    private readonly ISessionRepository _sessionRepo;
    private readonly ICurrentUser _currentUser;

    public ReportService(ISessionRepository sessionRepo, ICurrentUser currentUser)
    {
        _sessionRepo = sessionRepo;
        _currentUser = currentUser;
    }

    public async Task<RevenueReportDto> GetRevenueSummaryAsync(ReportQuery q)
    {
        ArgumentNullException.ThrowIfNull(q);
        EnsureCanViewReports();
        var (from, toExclusive) = ToRange(q);
        string? lotId = NormalizeLot(q.LotId);

        var payments = await _sessionRepo.GetCompletedPaymentsAsync(from, toExclusive, lotId);
        var violations = await _sessionRepo.GetViolationRecordsAsync(from, toExclusive, lotId);

        long totalRevenue = payments.Sum(p => p.Amount);
        long totalFine = violations.Sum(v => v.FineApplied);
        long totalParkingFee = payments.Sum(p => p.Session?.ParkingFee ?? 0L);

        var byMethod = payments
            .GroupBy(p => p.MethodCode)
            .Select(g => new RevenueByMethodDto(g.Key, g.Count(), g.Sum(p => p.Amount)))
            .OrderByDescending(x => x.Amount)
            .ToList();

        return new RevenueReportDto(q.From, q.To, lotId, totalRevenue, totalParkingFee, totalFine,
            payments.Count, byMethod);
    }

    public async Task<ViolationReportDto> GetViolationReportAsync(ReportQuery q)
    {
        ArgumentNullException.ThrowIfNull(q);
        EnsureCanViewReports();
        var (from, toExclusive) = ToRange(q);
        string? lotId = NormalizeLot(q.LotId);

        var records = await _sessionRepo.GetViolationRecordsAsync(from, toExclusive, lotId);
        var types = (await _sessionRepo.GetAllViolationTypesAsync())
            .ToDictionary(t => t.ViolationTypeId, StringComparer.OrdinalIgnoreCase);

        string CodeOf(string typeId) => types.TryGetValue(typeId, out var t) ? t.Code : typeId;
        string NameOf(string typeId) => types.TryGetValue(typeId, out var t) ? t.Name : typeId;

        var byType = records
            .GroupBy(r => CodeOf(r.ViolationTypeId))
            .Select(g => new ViolationSummaryDto(g.Key, NameOf(g.First().ViolationTypeId), g.Count(), g.Sum(r => r.FineApplied)))
            .OrderByDescending(x => x.TotalFine)
            .ToList();

        var items = records
            .OrderByDescending(r => r.OccurredAt)
            .Select(r => new ViolationItemDto(r.RecordId, r.SessionId, CodeOf(r.ViolationTypeId),
                r.OccurredAt, r.FineApplied, r.Status, r.Note))
            .ToList();

        return new ViolationReportDto(q.From, q.To, records.Count, records.Sum(r => r.FineApplied), byType, items);
    }

    private static (DateTime From, DateTime ToExclusive) ToRange(ReportQuery q)
    {
        if (q.To < q.From)
            throw new ParkingDomainException("Ngày kết thúc báo cáo phải lớn hơn hoặc bằng ngày bắt đầu.");
        return (q.From.ToDateTime(TimeOnly.MinValue), q.To.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    private static string? NormalizeLot(string? lotId)
        => string.IsNullOrWhiteSpace(lotId) ? null : lotId.Trim();

    private void EnsureCanViewReports()
    {
        if (!_currentUser.CanViewReports())
            throw new ParkingDomainException("Bạn không có quyền xem báo cáo (chỉ Quản lý bãi xe).");
    }
}
