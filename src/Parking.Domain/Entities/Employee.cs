using System.Text.RegularExpressions;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Nhân viên trực cổng (Attendant) hoặc quản lý bãi xe (Manager).</summary>
public class Employee : Person
{
    public string Username { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public EmployeeRole Role { get; private set; }
    public bool IsActive { get; private set; }

    private Employee() { } // EF Core

    public Employee(string id, string fullName, string phone, string email,
        string username, string passwordHash, EmployeeRole role, bool isActive = true)
        : base(id, fullName, phone, email)
    {
        if (string.IsNullOrWhiteSpace(username)) throw new ParkingDomainException("Tên đăng nhập không được rỗng.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ParkingDomainException("Mật khẩu băm không được rỗng.");
        Username = username.Trim();
        PasswordHash = passwordHash;
        Role = role;
        IsActive = isActive;
    }

    // BR10: chỉ Quản lý (đang hoạt động) có quyền quản trị
    public bool CanManageCards() => IsActive && Role == EmployeeRole.Manager;
    public bool CanManagePricing() => IsActive && Role == EmployeeRole.Manager;
    public bool CanViewReports() => IsActive && Role == EmployeeRole.Manager;
}
