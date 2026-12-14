using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Patterns;
using Parking.Domain.Repositories;

namespace Parking.Application.GateServices;

/// <summary>
/// Điều phối vận hành cổng (Phân hệ 1 — TV1): vào bãi (Hình 3.5), xuất bãi (Hình 3.6), mất thẻ tại cổng (Hình 3.7).
/// Mọi thao tác ghi chạy trong IUnitOfWork; Notify(...) chỉ gọi NGOÀI try/catch sau CommitAsync().
/// </summary>
public sealed class GateService : IGateService
{
    private readonly ISessionRepository _sessionRepo;
    private readonly ILotRepository _lotRepo;
    private readonly IGateCardOperations _cardOps;
    private readonly IPolicyProvider _policyProv;
    private readonly IPricingStrategy _pricing;
    private readonly IPaymentMethodResolver _payResolver;
    private readonly ICapacityNotifier _notifier;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IUnitOfWork _uow;

    public GateService(
        ISessionRepository sessionRepo,
        ILotRepository lotRepo,
        IGateCardOperations cardOps,
        IPolicyProvider policyProvider,
        IPricingStrategy pricingStrategy,
        IPaymentMethodResolver paymentResolver,
        ICapacityNotifier capacityNotifier,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        IUnitOfWork unitOfWork)
    {
        _sessionRepo = sessionRepo;
        _lotRepo = lotRepo;
        _cardOps = cardOps;
        _policyProv = policyProvider;
        _pricing = pricingStrategy;
        _payResolver = paymentResolver;
        _notifier = capacityNotifier;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _uow = unitOfWork;
    }

    // ============================ UC-01 / Hình 3.5 ============================
    public async Task<ParkingSession> CheckInAsync(CheckInRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        EnsureAuthenticated();
        RequireText(req.CardId, "Vui lòng nhập mã thẻ.");
        RequireText(req.LotId, "Vui lòng chọn bãi xe.");

        // Bước 3: Simple Factory tạo và Validate phương tiện (BR01)
        Vehicle vehicle = VehicleFactory.Create(req.VehicleType, req.LicensePlate);

        ParkingSession session;
        CapacityChangedEventArgs capacityEvent;

        await _uow.BeginTransactionAsync();
        try
        {
            DateTime now = Now();

            ParkingCard card = await _cardOps.GetUsableCardAsync(req.CardId.Trim());

            // BR02: mỗi thẻ / mỗi biển số chỉ có tối đa 1 lượt Active
            if (await _sessionRepo.HasActiveSessionByCardAsync(card.CardId))
                throw new ParkingDomainException($"Thẻ {card.CardId} đang được dùng cho một lượt gửi chưa xuất bãi.");

            if (vehicle.LicensePlate is not null &&
                await _sessionRepo.HasActiveSessionByPlateAsync(vehicle.LicensePlate))
                throw new ParkingDomainException($"Xe biển số {vehicle.LicensePlate} đang ở trong bãi.");

            var lot = await _lotRepo.GetByIdWithZonesAsync(req.LotId.Trim())
                ?? throw new ParkingDomainException($"Không tìm thấy bãi xe {req.LotId}.");

            ParkingZone zone = lot.AdmitVehicle(vehicle.Type); // BR03

            session = ParkingSession.Start(NewSessionId(now), zone, card, vehicle,
                req.CheckInImageUrl, _currentUser.EmployeeId, now);
            await _sessionRepo.AddAsync(session);

            await _uow.CommitAsync();
            capacityEvent = new CapacityChangedEventArgs(lot.LotId, zone.AllowedType, zone.Capacity, zone.OccupiedCount);
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }

        _notifier.Notify(capacityEvent);
        return session;
    }

    // ============================ Xem trước phí (không ghi CSDL) ============================
    public async Task<CheckOutPreviewDto> PreviewCheckOutAsync(string cardId)
    {
        EnsureAuthenticated();
        RequireText(cardId, "Vui lòng nhập mã thẻ.");

        var session = await _sessionRepo.GetActiveByCardWithOwnerAsync(cardId.Trim())
            ?? throw new ParkingDomainException("Không tìm thấy lượt gửi đang hoạt động cho thẻ này.");

        DateTime now = Now();
        DateOnly outDate = DateOnly.FromDateTime(now);

        int nights = (now.Date - session.CheckInTime.Date).Days;
        long estimatedFine = 0L;
        if (nights > 0)
        {
            var overnightRule = await _policyProv.GetViolationTypeByCodeAsync(ViolationType.OvernightCode, outDate);
            estimatedFine = overnightRule.FineAmount * nights;
        }

        var rules = await _policyProv.GetPricingRulesInRangeAsync(
            session.VehicleType, DateOnly.FromDateTime(session.CheckInTime), outDate);
        long parkingFee = _pricing.CalculateFee(session, now, rules);

        var member = session.Card as MemberCard;
        return new CheckOutPreviewDto(
            session.SessionId,
            session.CardId,
            session.LotId,
            session.VehicleType,
            session.LicensePlate,
            session.CheckInTime,
            now,
            session.CheckInImageUrl,
            nights,
            parkingFee,
            estimatedFine,
            parkingFee + estimatedFine,
            session.Card.Status,
            session.Card.SupportsAutoDebit,
            member?.Balance,
            member?.Owner?.FullName);
    }

    // ============================ UC-02 / Hình 3.6 ============================
    public async Task<Payment> CheckOutAsync(CheckOutRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        EnsureAuthenticated();
        RequireText(req.CardId, "Vui lòng nhập mã thẻ.");
        RequireText(req.LotId, "Vui lòng chọn bãi xe.");
        RequireText(req.PaymentMethodCode, "Vui lòng chọn phương thức thanh toán.");

        Payment payment;
        CapacityChangedEventArgs capacityEvent;

        await _uow.BeginTransactionAsync();
        try
        {
            DateTime now = Now();
            DateOnly outDate = DateOnly.FromDateTime(now);

            var session = await _sessionRepo.GetActiveByCardWithOwnerAsync(req.CardId.Trim())
                ?? throw new ParkingDomainException("Không tìm thấy lượt gửi đang hoạt động cho thẻ này.");

            // BR06: thẻ đã báo mất phải chuyển sang UC-03
            if (session.Card.Status == CardStatus.Lost)
                throw new InvalidCardException("Thẻ đã báo mất; vui lòng chuyển sang quy trình xử lý mất thẻ tại cổng (UC-03).");

            await ValidateExitLotAndPlateAsync(session, req, now, outDate); // BR05

            int nights = (now.Date - session.CheckInTime.Date).Days;
            if (nights > 0)
            {
                var overnightRule = await _policyProv.GetViolationTypeByCodeAsync(ViolationType.OvernightCode, outDate);
                session.AddOvernightViolation(overnightRule, nights, now);
            }

            var rules = await _policyProv.GetPricingRulesInRangeAsync(
                session.VehicleType, DateOnly.FromDateTime(session.CheckInTime), outDate);

            long parkingFee = _pricing.CalculateFee(session, now, rules);
            long totalDue = parkingFee + session.TotalFine;

            IPaymentMethod payMethod = _payResolver.Resolve(req.PaymentMethodCode);
            payment = payMethod.Pay(session, totalDue, now, req.PaymentRef);

            session.Complete(now, _currentUser.EmployeeId, parkingFee, req.CheckOutImageUrl, req.Note);
            await _sessionRepo.AddPaymentAsync(payment);

            var lot = await _lotRepo.GetByIdWithZonesAsync(req.LotId.Trim())
                ?? throw new ParkingDomainException($"Không tìm thấy bãi xe {req.LotId}.");
            var zone = lot.ReleaseVehicle(session.VehicleType);

            await _uow.CommitAsync();
            capacityEvent = new CapacityChangedEventArgs(lot.LotId, zone.AllowedType, zone.Capacity, zone.OccupiedCount);
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }

        // Phát thông báo ngoài khối try/catch sau khi giao dịch đã lưu thành công
        _notifier.Notify(capacityEvent);
        return payment;
    }

    // ============================ UC-03 / Hình 3.7 ============================
    public async Task<Payment> CheckOutLostCardAsync(LostCardRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        EnsureAuthenticated();
        RequireText(req.SessionId, "Vui lòng chọn lượt gửi cần xử lý mất thẻ.");
        RequireText(req.LotId, "Vui lòng chọn bãi xe.");
        RequireText(req.PaymentMethodCode, "Vui lòng chọn phương thức thanh toán.");
        RequireText(req.Reason, "Vui lòng nhập lý do / thông tin xác minh chủ xe.");

        Payment payment;
        CapacityChangedEventArgs capacityEvent;

        await _uow.BeginTransactionAsync();
        try
        {
            DateTime now = Now();
            DateOnly outDate = DateOnly.FromDateTime(now);

            var session = await _sessionRepo.GetActiveByIdWithOwnerAsync(req.SessionId.Trim())
                ?? throw new ParkingDomainException("Không tìm thấy lượt gửi đang hoạt động.");

            IPaymentMethod payMethod = _payResolver.Resolve(req.PaymentMethodCode);

            // BR06: đúng bãi gửi và phương thức cho phép khi mất thẻ (không kiểm kiểu cụ thể)
            if (!string.Equals(session.LotId, req.LotId.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ParkingDomainException($"Xe gửi tại bãi {session.LotId}, không thể xử lý tại bãi {req.LotId}.");
            if (!payMethod.AllowedForLostCard)
                throw new ParkingDomainException($"Phương thức \"{payMethod.DisplayName}\" không áp dụng khi mất thẻ. Vui lòng chọn tiền mặt hoặc chuyển khoản.");

            _cardOps.MarkCardLost(session.Card); // lũy đẳng, cùng IUnitOfWork

            var lostCardRule = await _policyProv.GetViolationTypeByCodeAsync(ViolationType.LostCardCode, outDate);
            session.AddViolation(lostCardRule, now, req.Reason);

            int nights = (now.Date - session.CheckInTime.Date).Days;
            if (nights > 0)
            {
                var overnightRule = await _policyProv.GetViolationTypeByCodeAsync(ViolationType.OvernightCode, outDate);
                session.AddOvernightViolation(overnightRule, nights, now);
            }

            var rules = await _policyProv.GetPricingRulesInRangeAsync(
                session.VehicleType, DateOnly.FromDateTime(session.CheckInTime), outDate);
            long parkingFee = _pricing.CalculateFee(session, now, rules);

            payment = payMethod.Pay(session, parkingFee + session.TotalFine, now, req.PaymentRef);

            session.CompleteLostCard(now, _currentUser.EmployeeId, parkingFee, req.CheckOutImageUrl, req.Reason);
            await _sessionRepo.AddPaymentAsync(payment);

            var lot = await _lotRepo.GetByIdWithZonesAsync(req.LotId.Trim())
                ?? throw new ParkingDomainException($"Không tìm thấy bãi xe {req.LotId}.");
            var zone = lot.ReleaseVehicle(session.VehicleType);

            await _uow.CommitAsync();
            capacityEvent = new CapacityChangedEventArgs(lot.LotId, zone.AllowedType, zone.Capacity, zone.OccupiedCount);
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }

        _notifier.Notify(capacityEvent);
        return payment;
    }

    // ============================ UC-05 ============================
    public async Task<ParkingLotStatusDto> GetLotStatusAsync(string lotId)
    {
        RequireText(lotId, "Vui lòng chọn bãi xe.");
        var lot = await _lotRepo.GetByIdWithZonesAsync(lotId.Trim())
            ?? throw new ParkingDomainException($"Không tìm thấy bãi xe {lotId}.");

        var zones = lot.Zones
            .OrderBy(z => z.AllowedType)
            .Select(z => new ZoneStatusDto(z.ZoneId, z.AllowedType, z.Capacity, z.OccupiedCount))
            .ToList();

        return new ParkingLotStatusDto(lot.LotId, lot.Name, lot.Location, lot.Status, zones);
    }

    public async Task<IReadOnlyList<ActiveSessionDto>> SearchActiveSessionsAsync(string? kw, string lotId)
    {
        EnsureAuthenticated();
        RequireText(lotId, "Vui lòng chọn bãi xe.");

        var sessions = await _sessionRepo.SearchActiveAsync(kw?.Trim(), lotId.Trim());
        return sessions
            .Select(s => new ActiveSessionDto(
                s.SessionId,
                s.CardId,
                s.LicensePlate,
                s.VehicleType,
                s.CheckInTime,
                s.CheckInImageUrl,
                (s.Card as MemberCard)?.Owner?.FullName))
            .ToList();
    }

    public IReadOnlyList<PaymentMethodDto> GetPaymentMethods()
        => _payResolver.GetAll()
            .Select(m => new PaymentMethodDto(m.MethodCode, m.DisplayName, m.AllowedForLostCard))
            .ToList();

    // ============================ Hàm hỗ trợ ============================

    /// <summary>BR05: đúng bãi, thời gian hợp lệ, biển số khớp (lệch thì chỉ cho qua khi có xác nhận + lý do).</summary>
    private async Task ValidateExitLotAndPlateAsync(ParkingSession session, CheckOutRequest req, DateTime now, DateOnly outDate)
    {
        if (!string.Equals(session.LotId, req.LotId.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new ParkingDomainException($"Xe gửi tại bãi {session.LotId}, không thể xuất tại bãi {req.LotId}.");

        if (now < session.CheckInTime)
            throw new ParkingDomainException("Thời gian ra không được nhỏ hơn thời gian vào.");

        if (session.LicensePlate is null)
            return; // xe đạp / xe đạp điện không đăng ký biển số lúc vào

        string? exitPlate = Vehicle.NormalizePlate(req.LicensePlate); // cùng quy tắc chuẩn hóa lúc vào
        if (string.Equals(exitPlate, session.LicensePlate, StringComparison.OrdinalIgnoreCase))
            return;

        if (!req.ConfirmPlateMismatch)
            throw new ParkingDomainException(
                $"Biển số lúc ra ({exitPlate ?? "trống"}) không khớp lúc vào ({session.LicensePlate}). " +
                "Hãy xác minh chủ xe rồi bật xác nhận ngoại lệ kèm lý do.");

        if (string.IsNullOrWhiteSpace(req.MismatchReason))
            throw new ParkingDomainException("Xác nhận sai lệch biển số bắt buộc nhập lý do.");

        var mismatchRule = await _policyProv.GetViolationTypeByCodeAsync(ViolationType.PlateMismatchCode, outDate);
        session.AddViolation(mismatchRule, now,
            $"Vào: {session.LicensePlate}, ra: {exitPlate ?? "trống"}. Lý do: {req.MismatchReason.Trim()}");
    }

    private DateTime Now()
    {
        DateTime t = _timeProvider.GetLocalNow().DateTime;
        return new DateTime(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, t.Kind); // bỏ phần lẻ giây
    }

    private static string NewSessionId(DateTime now)
        => $"S_{now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..8]}";

    private void EnsureAuthenticated()
    {
        if (!_currentUser.IsAuthenticated)
            throw new ParkingDomainException("Phiên làm việc chưa đăng nhập.");
    }

    private static void RequireText(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ParkingDomainException(message);
    }
}
