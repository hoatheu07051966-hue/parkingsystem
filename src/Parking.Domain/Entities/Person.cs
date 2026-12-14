using System.Text.RegularExpressions;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Lớp cơ sở thông tin liên hệ cho Employee và CardHolder (không ánh xạ bảng riêng).</summary>
public abstract class Person
{
    public string Id { get; protected set; } = null!;
    public string FullName { get; protected set; } = null!;
    public string Phone { get; protected set; } = null!;
    public string Email { get; protected set; } = null!;

    protected Person() { } // EF Core

    protected Person(string id, string fullName, string phone, string email)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ParkingDomainException("Mã định danh không được rỗng.");
        if (string.IsNullOrWhiteSpace(fullName)) throw new ParkingDomainException("Họ tên không được rỗng.");
        Id = id.Trim();
        FullName = fullName.Trim();
        UpdateContact(phone, email);
    }

    public void UpdateContact(string phone, string email)
    {
        if (string.IsNullOrWhiteSpace(phone)) throw new ParkingDomainException("Số điện thoại không được rỗng.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new ParkingDomainException("Email không hợp lệ.");
        Phone = phone.Trim();
        Email = email.Trim();
    }
}
