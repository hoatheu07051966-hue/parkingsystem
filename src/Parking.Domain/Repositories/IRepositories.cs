using Parking.Domain.Entities;
using Parking.Domain.Enums;

namespace Parking.Domain.Repositories;

// Ranh giới: Repository chỉ trả entity hoặc kiểu cơ bản; DTO do tầng Application tạo.

/// <summary>Giao dịch ACID; RollbackAsync phải dọn ChangeTracker để tránh trạng thái bẩn.</summary>
public interface IUnitOfWork
{
    Task BeginTransactionAsync();
    Task CommitAsync();
    Task RollbackAsync();
}

public interface ISessionRepository
{
    Task<bool> HasActiveSessionByCardAsync(string cardId);
    Task<bool> HasActiveSessionByPlateAsync(string licensePlate);
    Task AddAsync(ParkingSession session);
    Task<ParkingSession?> GetActiveByCardWithOwnerAsync(string cardId);
    Task<ParkingSession?> GetActiveByIdWithOwnerAsync(string sessionId);
    Task<IReadOnlyList<ParkingSession>> SearchActiveAsync(string? keyword, string lotId);
    Task AddPaymentAsync(Payment payment);

    // Phục vụ báo cáo (UC-10)
    Task<IReadOnlyList<Payment>> GetCompletedPaymentsAsync(DateTime fromInclusive, DateTime toExclusive, string? lotId);
    Task<IReadOnlyList<ViolationRecord>> GetViolationRecordsAsync(DateTime fromInclusive, DateTime toExclusive, string? lotId);
    Task<IReadOnlyList<ViolationType>> GetAllViolationTypesAsync();
}

public interface ICardRepository
{
    Task<ParkingCard?> GetByIdAsync(string cardId);
    Task<ParkingCard?> GetByIdWithTransactionsAsync(string cardId);
    Task<bool> ExistsCardAsync(string cardId);
    Task AddCardAsync(ParkingCard card);
    Task<CardHolder?> GetHolderByIdAsync(string holderId);
    Task<bool> ExistsHolderAsync(string holderId, string identityCode, string phone, string email);
    Task AddHolderAsync(CardHolder holder);
    Task<bool> HasActiveSessionAsync(string cardId);
    Task<IReadOnlyList<WalletTransaction>> GetTransactionsAsync(string cardId);
}

public interface ILotRepository
{
    Task<ParkingLot?> GetByIdWithZonesAsync(string lotId);
}

/// <summary>Repository chính sách tự lưu (PolicyService không giữ IUnitOfWork theo Hình 04).</summary>
public interface IPolicyRepository
{
    Task<IReadOnlyList<PricingRule>> GetPricingRulesByTypeAsync(VehicleType type);
    Task<IReadOnlyList<ViolationType>> GetViolationTypesByCodeAsync(string code);
    Task SavePricingRuleAsync(PricingRule rule);
    Task SaveViolationTypeAsync(ViolationType violationType);
}

public interface IEmployeeRepository
{
    Task<Employee?> GetByUsernameAsync(string username);
}
