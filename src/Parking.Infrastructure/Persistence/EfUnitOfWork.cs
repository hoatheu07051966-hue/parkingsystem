using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Parking.Domain.Exceptions;
using Parking.Domain.Repositories;

namespace Parking.Infrastructure.Persistence;

/// <summary>Giao dịch ACID trên một DbContext (mỗi thao tác WinForms dùng một IServiceScope riêng).</summary>
public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _db;
    private IDbContextTransaction? _transaction;

    public EfUnitOfWork(AppDbContext db) => _db = db;

    public async Task BeginTransactionAsync()
    {
        if (_transaction is not null)
            return; // đã có giao dịch đang mở trong cùng scope
        _transaction = await _db.Database.BeginTransactionAsync();
    }

    public async Task CommitAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            Trace.WriteLine($"[EfUnitOfWork] {ex.InnerException?.Message ?? ex.Message}");
            throw new ParkingDomainException(
                "Không thể lưu dữ liệu do vi phạm ràng buộc (trùng mã, thẻ hoặc biển số đang có lượt gửi...). Vui lòng kiểm tra lại.");
        }

        if (_transaction is not null)
        {
            await _transaction.CommitAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    /// <summary>Hoàn tác CSDL và xóa trạng thái bẩn trong bộ nhớ (tránh cộng phạt qua đêm 2 lần).</summary>
    public async Task RollbackAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }
        _db.ChangeTracker.Clear();
    }
}
