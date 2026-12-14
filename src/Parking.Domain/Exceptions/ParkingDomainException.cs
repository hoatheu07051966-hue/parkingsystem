namespace Parking.Domain.Exceptions;

/// <summary>Lớp cha của mọi lỗi nghiệp vụ; tầng WinForms bắt lớp này để hiện thông báo thân thiện.</summary>
public class ParkingDomainException : Exception
{
    public ParkingDomainException(string message) : base(message) { }
}

/// <summary>Bãi không ở trạng thái Operational hoặc phân khu đã đầy (BR03).</summary>
public class LotFullException : ParkingDomainException
{
    public LotFullException(string message) : base(message) { }
}

/// <summary>Thẻ không tồn tại, bị khóa hoặc đã báo mất (BR07).</summary>
public class InvalidCardException : ParkingDomainException
{
    public InvalidCardException(string message) : base(message) { }
}

/// <summary>Số dư ví không đủ để trừ (BR07).</summary>
public class InsufficientBalanceException : ParkingDomainException
{
    public string CardId { get; }
    public long Balance { get; }
    public long Required { get; }

    public InsufficientBalanceException(string cardId, long balance, long required)
        : base($"Thẻ {cardId} không đủ số dư: hiện có {balance:N0}đ, cần {required:N0}đ.")
    {
        CardId = cardId;
        Balance = balance;
        Required = required;
    }
}
