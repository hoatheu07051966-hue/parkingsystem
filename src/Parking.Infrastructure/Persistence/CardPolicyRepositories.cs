using Microsoft.EntityFrameworkCore;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Repositories;

namespace Parking.Infrastructure.Persistence;

// Repository phân hệ 2 (TV2): thẻ/ví và chính sách giá/vi phạm.

public sealed class SqliteCardRepository : ICardRepository
{
    private readonly AppDbContext _db;
    public SqliteCardRepository(AppDbContext db) => _db = db;

    public Task<ParkingCard?> GetByIdAsync(string cardId)
        => _db.ParkingCards
            .Include(c => ((MemberCard)c).Owner)
            .FirstOrDefaultAsync(c => c.CardId == cardId);

    public Task<ParkingCard?> GetByIdWithTransactionsAsync(string cardId)
        => _db.ParkingCards
            .Include(c => ((MemberCard)c).Owner)
            .Include(c => ((MemberCard)c).Transactions)
            .FirstOrDefaultAsync(c => c.CardId == cardId);

    public Task<bool> ExistsCardAsync(string cardId)
        => _db.ParkingCards.AnyAsync(c => c.CardId == cardId);

    public async Task AddCardAsync(ParkingCard card)
        => await _db.ParkingCards.AddAsync(card);

    public Task<CardHolder?> GetHolderByIdAsync(string holderId)
        => _db.CardHolders.FirstOrDefaultAsync(h => h.Id == holderId);

    public Task<bool> ExistsHolderAsync(string holderId, string identityCode, string phone, string email)
        => _db.CardHolders.AnyAsync(h =>
            h.Id == holderId || h.IdentityCode == identityCode || h.Phone == phone || h.Email == email);

    public async Task AddHolderAsync(CardHolder holder)
        => await _db.CardHolders.AddAsync(holder);

    public Task<bool> HasActiveSessionAsync(string cardId)
        => _db.ParkingSessions.AnyAsync(s => s.CardId == cardId && s.Status == SessionStatus.Active);

    public async Task<IReadOnlyList<WalletTransaction>> GetTransactionsAsync(string cardId)
        => await _db.WalletTransactions
            .Where(t => t.CardId == cardId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
}

/// <summary>Repository chính sách tự gọi SaveChangesAsync (PolicyService không giữ IUnitOfWork).</summary>
public sealed class SqlitePolicyRepository : IPolicyRepository
{
    private readonly AppDbContext _db;
    public SqlitePolicyRepository(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<PricingRule>> GetPricingRulesByTypeAsync(VehicleType type)
        => await _db.PricingRules.Where(r => r.VehicleType == type).ToListAsync();

    public async Task<IReadOnlyList<ViolationType>> GetViolationTypesByCodeAsync(string code)
        => await _db.ViolationTypes.Where(v => v.Code == code).ToListAsync();

    public async Task SavePricingRuleAsync(PricingRule rule)
    {
        var existing = await _db.PricingRules.FirstOrDefaultAsync(r => r.RuleId == rule.RuleId);
        if (existing is null)
            await _db.PricingRules.AddAsync(rule);
        else if (!ReferenceEquals(existing, rule))
            _db.Entry(existing).CurrentValues.SetValues(rule);
        await _db.SaveChangesAsync();
    }

    public async Task SaveViolationTypeAsync(ViolationType violationType)
    {
        var existing = await _db.ViolationTypes
            .FirstOrDefaultAsync(v => v.ViolationTypeId == violationType.ViolationTypeId);
        if (existing is null)
            await _db.ViolationTypes.AddAsync(violationType);
        else if (!ReferenceEquals(existing, violationType))
            _db.Entry(existing).CurrentValues.SetValues(violationType);
        await _db.SaveChangesAsync();
    }
}
