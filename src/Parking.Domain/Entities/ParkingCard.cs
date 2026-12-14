using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Thẻ gửi xe RFID — kiểm soát trạng thái Active / Locked / Lost.</summary>
public abstract class ParkingCard
{
    public string CardId { get; private set; } = null!;
    public CardStatus Status { get; protected set; }
    public abstract bool SupportsAutoDebit { get; }

    protected ParkingCard() { } // EF Core

    protected ParkingCard(string cardId)
    {
        if (string.IsNullOrWhiteSpace(cardId))
            throw new ParkingDomainException("Mã thẻ không được rỗng.");
        if (cardId.Trim().Length > 50)
            throw new ParkingDomainException("Mã thẻ tối đa 50 ký tự.");
        CardId = cardId.Trim();
        Status = CardStatus.Active;
    }

    /// <summary>BR07: thẻ Locked/Lost bị từ chối mọi thao tác quẹt vào, nạp ví, trừ ví.</summary>
    public void EnsureUsable()
    {
        if (Status == CardStatus.Locked)
            throw new InvalidCardException($"Thẻ {CardId} đang bị khóa.");
        if (Status == CardStatus.Lost)
            throw new InvalidCardException($"Thẻ {CardId} đã báo mất.");
    }

    public void Lock()
    {
        if (Status == CardStatus.Lost)
            throw new InvalidCardException($"Thẻ {CardId} đã báo mất, không thể khóa.");
        Status = CardStatus.Locked;
    }

    public void Unlock()
    {
        if (Status == CardStatus.Lost)
            throw new InvalidCardException($"Thẻ {CardId} đã báo mất (khóa vĩnh viễn), không thể mở khóa.");
        Status = CardStatus.Active;
    }

    /// <summary>Lũy đẳng: thẻ đã Lost thì giữ nguyên, không ném lỗi.</summary>
    public void ReportLost()
    {
        if (Status == CardStatus.Lost)
            return;
        Status = CardStatus.Lost;
    }
}

/// <summary>Thẻ vãng lai không định danh, không có ví.</summary>
public class GuestCard : ParkingCard
{
    public override bool SupportsAutoDebit => false;

    private GuestCard() { } // EF Core

    public GuestCard(string cardId) : base(cardId) { }
}

/// <summary>Thẻ định danh gắn chủ thẻ và ví trả trước (Balance luôn &gt;= 0).</summary>
public class MemberCard : ParkingCard
{
    private readonly List<WalletTransaction> _transactions = new();

    public long Balance { get; private set; }
    public CardHolder Owner { get; private set; } = null!;
    public IReadOnlyList<WalletTransaction> Transactions => _transactions.AsReadOnly();
    public override bool SupportsAutoDebit => true;

    private MemberCard() { } // EF Core

    public MemberCard(string cardId, CardHolder owner) : base(cardId)
    {
        Owner = owner ?? throw new ParkingDomainException("Thẻ định danh bắt buộc có chủ thẻ.");
        Balance = 0L;
    }

    /// <summary>BR07: nạp tiền mặt hoặc chuyển khoản (chuyển khoản bắt buộc có mã tham chiếu).</summary>
    public WalletTransaction TopUp(long amt, TopUpChannel ch, string? bankRef, string? note, DateTime at)
    {
        EnsureUsable();
        if (amt <= 0)
            throw new ParkingDomainException("Số tiền nạp phải lớn hơn 0.");
        if (ch == TopUpChannel.BankTransfer && string.IsNullOrWhiteSpace(bankRef))
            throw new ParkingDomainException("Nạp tiền chuyển khoản bắt buộc có mã tham chiếu ngân hàng.");

        Balance += amt;
        string? normalizedRef = string.IsNullOrWhiteSpace(bankRef) ? null : bankRef.Trim();
        var tx = WalletTransaction.Create(CardId, TransactionType.TopUp, ch, amt, Balance, at,
            normalizedRef, null, note);
        _transactions.Add(tx);
        return tx;
    }

    public WalletTransaction Deduct(long amt, string sessionId, DateTime at)
    {
        EnsureUsable();
        if (amt <= 0)
            throw new ParkingDomainException("Số tiền trừ ví phải lớn hơn 0.");
        if (Balance < amt)
            throw new InsufficientBalanceException(CardId, Balance, amt);

        Balance -= amt;
        var tx = WalletTransaction.Create(CardId, TransactionType.ParkingDebit, null, amt, Balance, at,
            null, sessionId, "Trừ phí gửi xe");
        _transactions.Add(tx);
        return tx;
    }
}
