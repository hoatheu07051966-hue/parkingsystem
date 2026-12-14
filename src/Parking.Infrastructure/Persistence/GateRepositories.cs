using Microsoft.EntityFrameworkCore;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Repositories;

namespace Parking.Infrastructure.Persistence;

// Repository phân hệ 1 (TV1): lượt gửi, bãi xe, nhân viên.

public sealed class SqliteSessionRepository : ISessionRepository
{
    private readonly AppDbContext _db;
    public SqliteSessionRepository(AppDbContext db) => _db = db;

    public Task<bool> HasActiveSessionByCardAsync(string cardId)
        => _db.ParkingSessions.AnyAsync(s => s.CardId == cardId && s.Status == SessionStatus.Active);

    public Task<bool> HasActiveSessionByPlateAsync(string licensePlate)
        => _db.ParkingSessions.AnyAsync(s => s.LicensePlate == licensePlate && s.Status == SessionStatus.Active);

    public async Task AddAsync(ParkingSession session)
        => await _db.ParkingSessions.AddAsync(session);

    public Task<ParkingSession?> GetActiveByCardWithOwnerAsync(string cardId)
        => ActiveWithOwner().FirstOrDefaultAsync(s => s.CardId == cardId);

    public Task<ParkingSession?> GetActiveByIdWithOwnerAsync(string sessionId)
        => ActiveWithOwner().FirstOrDefaultAsync(s => s.SessionId == sessionId);

    /// <summary>Tìm theo biển số, mã thẻ hoặc tên chủ thẻ trong các lượt đang mở của một bãi.</summary>
    public async Task<IReadOnlyList<ParkingSession>> SearchActiveAsync(string? keyword, string lotId)
    {
        var sessions = await ActiveWithOwner()
            .Where(s => s.LotId == lotId)
            .OrderByDescending(s => s.CheckInTime)
            .ToListAsync();

        if (string.IsNullOrWhiteSpace(keyword))
            return sessions;

        string kw = keyword.Trim();
        // So biển số bỏ qua khoảng trắng / gạch / chấm: "29H1 678", "29h1-678" đều khớp "29H1-67890"
        string kwPlate = Compact(kw);
        return sessions
            .Where(s =>
                (kwPlate.Length > 0 && s.LicensePlate is not null && Compact(s.LicensePlate).Contains(kwPlate)) ||
                s.CardId.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                ((s.Card as MemberCard)?.Owner?.FullName.Contains(kw, StringComparison.CurrentCultureIgnoreCase) ?? false))
            .ToList();
    }

    private static string Compact(string text)
        => new string(text.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    public async Task AddPaymentAsync(Payment payment)
        => await _db.Payments.AddAsync(payment);

    public async Task<IReadOnlyList<Payment>> GetCompletedPaymentsAsync(DateTime fromInclusive, DateTime toExclusive, string? lotId)
    {
        var query = _db.Payments
            .Include(p => p.Session)
            .Where(p => p.Status == PaymentStatus.Completed && p.PaidAt >= fromInclusive && p.PaidAt < toExclusive);

        if (lotId is not null)
            query = query.Where(p => p.Session.LotId == lotId);

        return await query.OrderBy(p => p.PaidAt).ToListAsync();
    }

    public async Task<IReadOnlyList<ViolationRecord>> GetViolationRecordsAsync(DateTime fromInclusive, DateTime toExclusive, string? lotId)
    {
        var query = _db.ViolationRecords
            .Where(v => v.OccurredAt >= fromInclusive && v.OccurredAt < toExclusive);

        if (lotId is not null)
            query = query.Where(v => _db.ParkingSessions.Any(s => s.SessionId == v.SessionId && s.LotId == lotId));

        return await query.OrderBy(v => v.OccurredAt).ToListAsync();
    }

    public async Task<IReadOnlyList<ViolationType>> GetAllViolationTypesAsync()
        => await _db.ViolationTypes.ToListAsync();

    private IQueryable<ParkingSession> ActiveWithOwner()
        => _db.ParkingSessions
            .Include(s => s.Card)
                .ThenInclude(c => ((MemberCard)c).Owner)
            .Include(s => s.Violations)
            .Where(s => s.Status == SessionStatus.Active);
}

public sealed class SqliteLotRepository : ILotRepository
{
    private readonly AppDbContext _db;
    public SqliteLotRepository(AppDbContext db) => _db = db;

    public Task<ParkingLot?> GetByIdWithZonesAsync(string lotId)
        => _db.ParkingLots
            .Include(l => l.Zones)
            .FirstOrDefaultAsync(l => l.LotId == lotId);
}

public sealed class SqliteEmployeeRepository : IEmployeeRepository
{
    private readonly AppDbContext _db;
    public SqliteEmployeeRepository(AppDbContext db) => _db = db;

    public Task<Employee?> GetByUsernameAsync(string username)
        => _db.Employees.FirstOrDefaultAsync(e => e.Username == username);
}
