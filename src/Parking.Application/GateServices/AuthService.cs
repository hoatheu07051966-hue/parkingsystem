using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Repositories;
using Parking.Domain.Security;

namespace Parking.Application.GateServices;

/// <summary>Xác thực đăng nhập (tiền điều kiện, không phải Use Case nghiệp vụ).</summary>
public sealed class AuthService : IAuthService
{
    private readonly IEmployeeRepository _employeeRepo;
    private readonly CurrentUserContext _currentUserContext;

    public AuthService(IEmployeeRepository employeeRepo, CurrentUserContext currentUserContext)
    {
        _employeeRepo = employeeRepo;
        _currentUserContext = currentUserContext;
    }

    public async Task<Employee> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            throw new ParkingDomainException("Vui lòng nhập tên đăng nhập và mật khẩu.");

        var emp = await _employeeRepo.GetByUsernameAsync(username.Trim());
        if (emp is null || !PasswordHasher.Verify(password, emp.PasswordHash))
            throw new ParkingDomainException("Sai tên đăng nhập hoặc mật khẩu.");
        if (!emp.IsActive)
            throw new ParkingDomainException("Tài khoản đã bị vô hiệu hóa.");

        _currentUserContext.SetUser(emp);
        return emp;
    }
}

/// <summary>Lưu nhân viên đang đăng nhập; AuthService gọi SetUser, các service khác chỉ đọc qua ICurrentUser.</summary>
public sealed class CurrentUserContext : ICurrentUser
{
    private Employee? _currentEmployee;

    public bool IsAuthenticated => _currentEmployee is not null;

    public string EmployeeId => _currentEmployee?.Id
        ?? throw new InvalidOperationException("Chưa có nhân viên đăng nhập.");

    public string FullName => _currentEmployee?.FullName ?? string.Empty;

    public EmployeeRole Role => _currentEmployee?.Role
        ?? throw new InvalidOperationException("Chưa có nhân viên đăng nhập.");

    public void SetUser(Employee emp)
        => _currentEmployee = emp ?? throw new ArgumentNullException(nameof(emp));

    public bool CanManageCards() => _currentEmployee?.CanManageCards() ?? false;
    public bool CanManagePricing() => _currentEmployee?.CanManagePricing() ?? false;
    public bool CanViewReports() => _currentEmployee?.CanViewReports() ?? false;
}
