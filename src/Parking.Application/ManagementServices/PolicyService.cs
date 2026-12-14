using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Repositories;

namespace Parking.Application.ManagementServices;

/// <summary>
/// Cấu hình biểu phí / mức phạt (UC-09) và cung cấp chính sách cho Phân hệ 1 qua IPolicyProvider (ISP).
/// </summary>
public sealed class PolicyService : IPolicyService
{
    private readonly IPolicyRepository _policyRepo;
    private readonly ICurrentUser _currentUser;

    public PolicyService(IPolicyRepository policyRepo, ICurrentUser currentUser)
    {
        _policyRepo = policyRepo;
        _currentUser = currentUser;
    }

    // ---------------- IPolicyProvider (đọc, dùng cho cổng) ----------------

    /// <summary>Các quy tắc giá của loại xe có hiệu lực giao với đoạn ngày [d1, d2].</summary>
    public async Task<IReadOnlyList<PricingRule>> GetPricingRulesInRangeAsync(VehicleType t, DateOnly d1, DateOnly d2)
    {
        if (d2 < d1)
            throw new ParkingDomainException("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");

        var all = await _policyRepo.GetPricingRulesByTypeAsync(t);
        return all
            .Where(r => RangesOverlap(r.EffectiveFrom, r.EffectiveTo, d1, d2))
            .OrderBy(r => r.EffectiveFrom)
            .ThenBy(r => r.StartTime)
            .ToList();
    }

    /// <summary>BR08: luôn chọn phiên bản mức phạt có hiệu lực tại ngày <paramref name="at"/>.</summary>
    public async Task<ViolationType> GetViolationTypeByCodeAsync(string code, DateOnly at)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ParkingDomainException("Thiếu mã loại vi phạm.");

        var versions = await _policyRepo.GetViolationTypesByCodeAsync(code.Trim());
        return versions
                   .Where(v => v.IsEffectiveAt(at))
                   .OrderByDescending(v => v.EffectiveFrom)
                   .FirstOrDefault()
               ?? throw new ParkingDomainException($"Chưa cấu hình mức phạt \"{code}\" có hiệu lực ngày {at:dd/MM/yyyy}.");
    }

    // ---------------- IPolicyService (ghi, chỉ Quản lý) ----------------

    public async Task SavePricingRuleAsync(PricingRule r)
    {
        ArgumentNullException.ThrowIfNull(r);
        EnsureCanManagePricing();
        r.Validate();

        var sameType = await _policyRepo.GetPricingRulesByTypeAsync(r.VehicleType);
        var conflict = sameType.FirstOrDefault(o =>
            !string.Equals(o.RuleId, r.RuleId, StringComparison.OrdinalIgnoreCase) &&
            RangesOverlap(o.EffectiveFrom, o.EffectiveTo, r.EffectiveFrom, r.EffectiveTo) &&
            r.StartTime < o.EndTime && o.StartTime < r.EndTime);

        if (conflict is not null)
            throw new ParkingDomainException(
                $"Khung giờ {r.StartTime:HH\\:mm}–{r.EndTime:HH\\:mm} chồng lấn quy tắc {conflict.RuleId} " +
                $"({conflict.StartTime:HH\\:mm}–{conflict.EndTime:HH\\:mm}) trong cùng giai đoạn hiệu lực.");

        await _policyRepo.SavePricingRuleAsync(r);
    }

    public async Task SaveViolationTypeAsync(ViolationType v)
    {
        ArgumentNullException.ThrowIfNull(v);
        EnsureCanManagePricing();
        v.Validate();

        var sameCode = await _policyRepo.GetViolationTypesByCodeAsync(v.Code);
        var conflict = sameCode.FirstOrDefault(o =>
            !string.Equals(o.ViolationTypeId, v.ViolationTypeId, StringComparison.OrdinalIgnoreCase) &&
            RangesOverlap(o.EffectiveFrom, o.EffectiveTo, v.EffectiveFrom, v.EffectiveTo));

        if (conflict is not null)
            throw new ParkingDomainException(
                $"Mã vi phạm {v.Code} đã có phiên bản {conflict.ViolationTypeId} hiệu lực chồng lấn.");

        await _policyRepo.SaveViolationTypeAsync(v);
    }

    // ---------------- Hỗ trợ ----------------

    /// <summary>Hai đoạn ngày [a1, a2] và [b1, b2] (null = vô thời hạn) có giao nhau không.</summary>
    private static bool RangesOverlap(DateOnly a1, DateOnly? a2, DateOnly b1, DateOnly? b2)
    {
        var aEnd = a2 ?? DateOnly.MaxValue;
        var bEnd = b2 ?? DateOnly.MaxValue;
        return a1 <= bEnd && b1 <= aEnd;
    }

    private void EnsureCanManagePricing()
    {
        if (!_currentUser.CanManagePricing())
            throw new ParkingDomainException("Bạn không có quyền cấu hình biểu phí (chỉ Quản lý bãi xe).");
    }
}
