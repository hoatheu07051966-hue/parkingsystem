using System.Text.RegularExpressions;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Chủ thẻ định danh trong trường; lớp con tự kiểm tra mã định danh.</summary>
public abstract class CardHolder : Person
{
    public string IdentityCode { get; private set; } = null!;
    public DateOnly? DateOfBirth { get; private set; }
    public bool IsActive { get; private set; }

    protected CardHolder() { } // EF Core

    protected CardHolder(string id, string identityCode, string fullName, string phone, string email,
        DateOnly? dateOfBirth)
        : base(id, fullName, phone, email)
    {
        IdentityCode = identityCode?.Trim().ToUpperInvariant() ?? string.Empty;
        DateOfBirth = dateOfBirth;
        IsActive = true;
    }

    public abstract void ValidateIdentityCode();
}

/// <summary>Sinh viên — MSSV gồm 8 đến 10 chữ số (ví dụ 20215001).</summary>
public class Student : CardHolder
{
    private static readonly Regex MssvPattern = new(@"^\d{8,10}$", RegexOptions.Compiled);

    public string Faculty { get; private set; } = null!;

    private Student() { } // EF Core

    public Student(string id, string identityCode, string fullName, string phone, string email,
        string faculty, DateOnly? dateOfBirth = null)
        : base(id, identityCode, fullName, phone, email, dateOfBirth)
    {
        Faculty = faculty?.Trim() ?? string.Empty;
        ValidateIdentityCode();
    }

    public override void ValidateIdentityCode()
    {
        if (!MssvPattern.IsMatch(IdentityCode))
            throw new ParkingDomainException($"MSSV không hợp lệ (8–10 chữ số): {IdentityCode}");
    }
}

/// <summary>Cán bộ, giảng viên — MSCB dạng CB + 3 đến 6 chữ số (ví dụ CB00125); được ưu đãi phí.</summary>
public class UniversityStaff : CardHolder
{
    private static readonly Regex MscbPattern = new(@"^CB\d{3,6}$", RegexOptions.Compiled);

    public string Department { get; private set; } = null!;

    private UniversityStaff() { } // EF Core

    public UniversityStaff(string id, string identityCode, string fullName, string phone, string email,
        string department, DateOnly? dateOfBirth = null)
        : base(id, identityCode, fullName, phone, email, dateOfBirth)
    {
        Department = department?.Trim() ?? string.Empty;
        ValidateIdentityCode();
    }

    public override void ValidateIdentityCode()
    {
        if (!MscbPattern.IsMatch(IdentityCode))
            throw new ParkingDomainException($"Mã cán bộ không hợp lệ (CB + 3–6 chữ số): {IdentityCode}");
    }
}
