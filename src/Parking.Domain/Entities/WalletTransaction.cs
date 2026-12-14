using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Chứng từ lịch sử giao dịch ví (TopUp / ParkingDebit / Refund).</summary>
public class WalletTransaction
{
    public string TransactionId { get; private set; } = null!;
    public string CardId { get; private set; } = null!;
    public TransactionType Type { get; private set; }
    public TopUpChannel? TopUpChannel { get; private set; }
    public long Amount { get; private set; }
    public long BalanceAfter { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public string? BankReference { get; private set; }
    public string? SessionId { get; private set; }
    public string? Note { get; private set; }

    private WalletTransaction() { } // EF Core

    /// <param name="ch">Kênh nạp (chỉ có khi type == TopUp).</param>
    /// <param name="bal">Số dư ngay sau giao dịch.</param>
    /// <param name="bankRef">Mã tham chiếu ngân hàng (ref).</param>
    /// <param name="sessId">Mã lượt gửi (bắt buộc khi ParkingDebit).</param>
    public static WalletTransaction Create(string cardId, TransactionType type, TopUpChannel? ch,
        long amt, long bal, DateTime at, string? bankRef, string? sessId, string? note)
    {
        if (string.IsNullOrWhiteSpace(cardId)) throw new ParkingDomainException("Giao dịch ví thiếu mã thẻ.");
        if (amt <= 0) throw new ParkingDomainException("Số tiền giao dịch ví phải lớn hơn 0.");
        if (bal < 0) throw new ParkingDomainException("Số dư sau giao dịch không được âm.");
        if (type == TransactionType.TopUp && ch is null)
            throw new ParkingDomainException("Giao dịch nạp tiền bắt buộc có kênh nạp.");
        if (type != TransactionType.TopUp && ch is not null)
            throw new ParkingDomainException("Chỉ giao dịch nạp tiền mới có kênh nạp.");
        if (ch == Enums.TopUpChannel.BankTransfer && string.IsNullOrWhiteSpace(bankRef))
            throw new ParkingDomainException("Nạp chuyển khoản bắt buộc có mã tham chiếu ngân hàng.");
        if (type == TransactionType.ParkingDebit && string.IsNullOrWhiteSpace(sessId))
            throw new ParkingDomainException("Giao dịch trừ phí bắt buộc có mã lượt gửi.");

        return new WalletTransaction
        {
            TransactionId = $"TX_{Guid.NewGuid():N}",
            CardId = cardId,
            Type = type,
            TopUpChannel = ch,
            Amount = amt,
            BalanceAfter = bal,
            CreatedAt = at,
            BankReference = bankRef,
            SessionId = sessId,
            Note = note
        };
    }
}
