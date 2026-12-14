using System.Diagnostics;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Exceptions;
using Parking.Domain.Repositories;

namespace Parking.Application.ManagementServices;

/// <summary>
/// Quản lý thẻ, chủ thẻ và ví (Phân hệ 2 — TV2). Cài đặt cả giao diện hẹp IGateCardOperations (cho P1)
/// và ICardManagementService (cho P2) — ISP.
/// </summary>
public sealed class CardService : ICardManagementService
{
    private readonly ICardRepository _cardRepo;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IUnitOfWork _uow;

    public CardService(ICardRepository cardRepo, ICurrentUser currentUser, TimeProvider timeProvider, IUnitOfWork unitOfWork)
    {
        _cardRepo = cardRepo;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _uow = unitOfWork;
    }

    // ---------------- IGateCardOperations (dùng chung IUnitOfWork của GateService trong cùng scope) ----------------

    public async Task<ParkingCard> GetUsableCardAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidCardException("Vui lòng nhập mã thẻ.");

        var card = await _cardRepo.GetByIdAsync(id.Trim())
            ?? throw new InvalidCardException($"Thẻ {id} không tồn tại trong hệ thống.");
        card.EnsureUsable(); // BR07
        return card;
    }

    /// <summary>Lũy đẳng: không ném lỗi nếu thẻ đã Lost (do quản lý báo mất trước đó).</summary>
    public void MarkCardLost(ParkingCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        card.ReportLost();
    }

    // ---------------- UC-07 ----------------

    public async Task<CardHolder> RegisterHolderAsync(RegisterHolderDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        EnsureCanManageCards();

        CardHolder holder = dto.IsStaff
            ? new UniversityStaff(dto.HolderId, dto.IdentityCode, dto.FullName, dto.Phone, dto.Email,
                dto.DepartmentOrFaculty, dto.DateOfBirth)
            : new Student(dto.HolderId, dto.IdentityCode, dto.FullName, dto.Phone, dto.Email,
                dto.DepartmentOrFaculty, dto.DateOfBirth);

        if (await _cardRepo.ExistsHolderAsync(holder.Id, holder.IdentityCode, holder.Phone, holder.Email))
            throw new ParkingDomainException("Mã chủ thẻ, MSSV/MSCB, số điện thoại hoặc email đã tồn tại.");

        await _uow.BeginTransactionAsync();
        try
        {
            await _cardRepo.AddHolderAsync(holder);
            await _uow.CommitAsync();
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }
        return holder;
    }

    /// <summary>Hình 3.9: kiểm quyền → tìm chủ thẻ → kiểm trùng mã thẻ → tạo MemberCard trong giao dịch.</summary>
    public async Task<ParkingCard> IssueCardAsync(IssueCardDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        EnsureCanManageCards();
        if (string.IsNullOrWhiteSpace(dto.CardId))
            throw new ParkingDomainException("Vui lòng nhập mã thẻ.");

        string cardId = dto.CardId.Trim();
        CardHolder? holder = null;
        if (!string.IsNullOrWhiteSpace(dto.HolderId))
        {
            holder = await _cardRepo.GetHolderByIdAsync(dto.HolderId.Trim());
            if (holder is null || !holder.IsActive)
                throw new ParkingDomainException($"Không tìm thấy chủ thẻ đang hoạt động: {dto.HolderId}.");
        }

        if (await _cardRepo.ExistsCardAsync(cardId))
            throw new ParkingDomainException($"Mã thẻ {cardId} đã tồn tại.");

        ParkingCard card;
        await _uow.BeginTransactionAsync();
        try
        {
            card = holder is null ? new GuestCard(cardId) : new MemberCard(cardId, holder);
            await _cardRepo.AddCardAsync(card);
            await _uow.CommitAsync();
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }
        return card;
    }

    // ---------------- UC-06 / Hình 3.8 ----------------

    public async Task<WalletTransaction> TopUpAsync(TopUpRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        EnsureAuthenticated(); // Nhân viên trực cổng và Quản lý đều được nạp ví
        if (string.IsNullOrWhiteSpace(req.CardId))
            throw new ParkingDomainException("Vui lòng nhập mã thẻ.");

        WalletTransaction tx;
        await _uow.BeginTransactionAsync();
        try
        {
            var card = await _cardRepo.GetByIdWithTransactionsAsync(req.CardId.Trim());
            if (card is not MemberCard memberCard)
                throw card is null
                    ? new InvalidCardException($"Thẻ {req.CardId} không tồn tại.")
                    : new ParkingDomainException("Thẻ vãng lai không có ví, không thể nạp tiền.");

            tx = memberCard.TopUp(req.Amount, req.Channel, req.BankRef, req.Note, Now());
            await _uow.CommitAsync();
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }
        return tx;
    }

    // ---------------- UC-08 ----------------

    public Task LockCardAsync(string id)
        => ChangeCardStateAsync(id, card => card.Lock());

    public Task UnlockCardAsync(string id)
        => ChangeCardStateAsync(id, card => card.Unlock());

    /// <summary>Báo mất khi xe KHÔNG ở trong bãi; xe đang gửi phải xử lý tại cổng (UC-03).</summary>
    public async Task ReportLostOutsideGateAsync(string id, string reason)
    {
        EnsureCanManageCards();
        if (string.IsNullOrWhiteSpace(reason))
            throw new ParkingDomainException("Vui lòng nhập lý do báo mất thẻ.");
        if (string.IsNullOrWhiteSpace(id))
            throw new ParkingDomainException("Vui lòng nhập mã thẻ.");

        if (await _cardRepo.HasActiveSessionAsync(id.Trim()))
            throw new ParkingDomainException("Thẻ đang có xe trong bãi — hãy xử lý mất thẻ tại cổng (UC-03).");

        await ChangeCardStateAsync(id, card => card.ReportLost());
        Trace.WriteLine($"[{Now():yyyy-MM-dd HH:mm:ss}] {_currentUser.EmployeeId} báo mất thẻ {id}: {reason.Trim()}");
    }

    public async Task<IReadOnlyList<WalletTransaction>> GetTransactionsAsync(string id)
    {
        EnsureAuthenticated();
        if (string.IsNullOrWhiteSpace(id))
            throw new ParkingDomainException("Vui lòng nhập mã thẻ.");
        return await _cardRepo.GetTransactionsAsync(id.Trim());
    }

    // ---------------- Hỗ trợ ----------------

    private async Task ChangeCardStateAsync(string id, Action<ParkingCard> change)
    {
        EnsureCanManageCards();
        if (string.IsNullOrWhiteSpace(id))
            throw new ParkingDomainException("Vui lòng nhập mã thẻ.");

        await _uow.BeginTransactionAsync();
        try
        {
            var card = await _cardRepo.GetByIdAsync(id.Trim())
                ?? throw new InvalidCardException($"Thẻ {id} không tồn tại.");
            change(card);
            await _uow.CommitAsync();
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }
    }

    private void EnsureCanManageCards()
    {
        if (!_currentUser.CanManageCards())
            throw new ParkingDomainException("Bạn không có quyền quản trị thẻ (chỉ Quản lý bãi xe).");
    }

    private void EnsureAuthenticated()
    {
        if (!_currentUser.IsAuthenticated)
            throw new ParkingDomainException("Phiên làm việc chưa đăng nhập.");
    }

    private DateTime Now()
    {
        DateTime t = _timeProvider.GetLocalNow().DateTime;
        return new DateTime(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, t.Kind);
    }
}
