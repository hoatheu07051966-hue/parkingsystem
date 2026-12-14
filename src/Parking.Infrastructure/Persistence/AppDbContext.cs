using Microsoft.EntityFrameworkCore;
using Parking.Domain.Entities;

namespace Parking.Infrastructure.Persistence;

/// <summary>EF Core 8 + SQLite: 11 bảng, TPH, 2 partial unique index (HasFilter) và ràng buộc CHECK.</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ParkingLot> ParkingLots => Set<ParkingLot>();
    public DbSet<ParkingZone> ParkingZones => Set<ParkingZone>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<CardHolder> CardHolders => Set<CardHolder>();
    public DbSet<ParkingCard> ParkingCards => Set<ParkingCard>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<ViolationType> ViolationTypes => Set<ViolationType>();
    public DbSet<ParkingSession> ParkingSessions => Set<ParkingSession>();
    public DbSet<ViolationRecord> ViolationRecords => Set<ViolationRecord>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Các lớp cơ sở trừu tượng không có bảng riêng; thuộc tính kế thừa ánh xạ vào bảng của lớp con
        modelBuilder.Ignore<Person>();
        modelBuilder.Ignore<EffectivePolicy>();
        modelBuilder.Ignore<Vehicle>();

        // 1. ParkingLots
        modelBuilder.Entity<ParkingLot>(entity =>
        {
            entity.ToTable("ParkingLots", t =>
                t.HasCheckConstraint("CK_ParkingLots_Status", "Status IN ('Operational', 'Paused', 'Closed')"));
            entity.HasKey(l => l.LotId);
            entity.Property(l => l.LotId).HasMaxLength(50);
            entity.Property(l => l.Name).IsRequired();
            entity.Property(l => l.Location).IsRequired();
            entity.HasIndex(l => l.Name).IsUnique();
            entity.Property(l => l.Status).HasConversion<string>();
            entity.Property<DateTime>("CreatedAt").HasDefaultValueSql("datetime('now', 'localtime')");
            entity.HasMany(l => l.Zones)
                  .WithOne()
                  .HasForeignKey(z => z.LotId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(l => l.Zones).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // 2. ParkingZones
        modelBuilder.Entity<ParkingZone>(entity =>
        {
            entity.ToTable("ParkingZones", t =>
            {
                t.HasCheckConstraint("CK_ParkingZones_Type", "VehicleType IN ('Bicycle', 'Motorbike', 'ElectricBike')");
                t.HasCheckConstraint("CK_ParkingZones_Capacity", "Capacity > 0");
                t.HasCheckConstraint("CK_ParkingZones_Occupied", "OccupiedCount >= 0 AND OccupiedCount <= Capacity");
            });
            entity.HasKey(z => z.ZoneId);
            entity.Property(z => z.ZoneId).HasMaxLength(50);
            entity.Property(z => z.LotId).HasMaxLength(50);
            entity.Property(z => z.AllowedType).HasColumnName("VehicleType").HasConversion<string>();
            entity.HasAlternateKey(z => new { z.LotId, z.ZoneId });
            entity.HasIndex(z => new { z.LotId, z.AllowedType }).IsUnique();
        });

        // 3. Employees
        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("Employees", t =>
                t.HasCheckConstraint("CK_Employees_Role", "Role IN ('Attendant', 'Manager')"));
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("EmployeeId").HasMaxLength(50);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Phone).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Role).HasConversion<string>();
            entity.Property<DateTime>("CreatedAt").HasDefaultValueSql("datetime('now', 'localtime')");
        });

        // 4. CardHolders (TPH: Student / UniversityStaff)
        modelBuilder.Entity<CardHolder>(entity =>
        {
            entity.ToTable("CardHolders", t =>
                t.HasCheckConstraint("CK_CardHolders_Type", "HolderType IN ('Student', 'UniversityStaff')"));
            entity.HasKey(h => h.Id);
            entity.Property(h => h.Id).HasColumnName("HolderId").HasMaxLength(50);
            entity.HasIndex(h => h.IdentityCode).IsUnique();
            entity.HasIndex(h => h.Phone).IsUnique();
            entity.HasIndex(h => h.Email).IsUnique();
            entity.HasDiscriminator<string>("HolderType")
                  .HasValue<Student>("Student")
                  .HasValue<UniversityStaff>("UniversityStaff");
            entity.Property<DateTime>("CreatedAt").HasDefaultValueSql("datetime('now', 'localtime')");
        });
        modelBuilder.Entity<Student>().Property(s => s.Faculty).HasColumnName("DepartmentOrFaculty");
        modelBuilder.Entity<UniversityStaff>().Property(s => s.Department).HasColumnName("DepartmentOrFaculty");

        // 5. ParkingCards (TPH: GuestCard / MemberCard)
        modelBuilder.Entity<ParkingCard>(entity =>
        {
            entity.ToTable("ParkingCards", t =>
            {
                t.HasCheckConstraint("CK_ParkingCards_Type", "CardType IN ('Guest', 'Member')");
                t.HasCheckConstraint("CK_ParkingCards_Status", "Status IN ('Active', 'Locked', 'Lost')");
                t.HasCheckConstraint("CK_ParkingCards_Consistency",
                    "(CardType = 'Guest' AND HolderId IS NULL AND COALESCE(Balance, 0) = 0) OR " +
                    "(CardType = 'Member' AND HolderId IS NOT NULL AND Balance IS NOT NULL AND Balance >= 0)");
            });
            entity.HasKey(c => c.CardId);
            entity.Property(c => c.CardId).HasMaxLength(50);
            entity.Property(c => c.Status).HasConversion<string>();
            entity.HasDiscriminator<string>("CardType")
                  .HasValue<GuestCard>("Guest")
                  .HasValue<MemberCard>("Member");
            entity.Property<DateTime>("CreatedAt").HasDefaultValueSql("datetime('now', 'localtime')");
        });

        modelBuilder.Entity<MemberCard>(entity =>
        {
            entity.Property(c => c.Balance).HasColumnName("Balance");
            entity.HasOne(c => c.Owner)
                  .WithMany()
                  .HasForeignKey("HolderId")
                  .IsRequired()
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(c => c.Transactions)
                  .WithOne()
                  .HasForeignKey(t => t.CardId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(c => c.Transactions).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // 6. PricingRules
        modelBuilder.Entity<PricingRule>(entity =>
        {
            entity.ToTable("PricingRules", t =>
            {
                t.HasCheckConstraint("CK_PricingRules_Type", "VehicleType IN ('Bicycle', 'Motorbike', 'ElectricBike')");
                t.HasCheckConstraint("CK_PricingRules_Price", "UnitPrice >= 0");
                t.HasCheckConstraint("CK_PricingRules_Time", "EndTime > StartTime");
                t.HasCheckConstraint("CK_PricingRules_Date", "EffectiveTo IS NULL OR EffectiveTo >= EffectiveFrom");
            });
            entity.HasKey(r => r.RuleId);
            entity.Property(r => r.RuleId).HasMaxLength(50);
            entity.Property(r => r.VehicleType).HasConversion<string>();
            entity.Property<DateTime>("CreatedAt").HasDefaultValueSql("datetime('now', 'localtime')");
        });

        // 7. ViolationTypes
        modelBuilder.Entity<ViolationType>(entity =>
        {
            entity.ToTable("ViolationTypes", t =>
            {
                t.HasCheckConstraint("CK_ViolationTypes_Fine", "FineAmount >= 0");
                t.HasCheckConstraint("CK_ViolationTypes_Date", "EffectiveTo IS NULL OR EffectiveTo >= EffectiveFrom");
            });
            entity.HasKey(v => v.ViolationTypeId);
            entity.Property(v => v.ViolationTypeId).HasMaxLength(50);
        });

        // 8. ParkingSessions (FK tổ hợp + 2 partial unique index qua HasFilter)
        modelBuilder.Entity<ParkingSession>(entity =>
        {
            entity.ToTable("ParkingSessions", t =>
            {
                t.HasCheckConstraint("CK_Sessions_Type", "VehicleType IN ('Bicycle', 'Motorbike', 'ElectricBike')");
                t.HasCheckConstraint("CK_Sessions_Fee", "ParkingFee >= 0 AND TotalFine >= 0");
                t.HasCheckConstraint("CK_Sessions_Status", "Status IN ('Active', 'Completed', 'LostCardCompleted')");
                t.HasCheckConstraint("CK_Sessions_Time", "CheckOutTime IS NULL OR CheckOutTime >= CheckInTime");
                t.HasCheckConstraint("CK_Sessions_Plate",
                    "VehicleType <> 'Motorbike' OR (LicensePlate IS NOT NULL AND TRIM(LicensePlate) <> '')");
                t.HasCheckConstraint("CK_Sessions_State",
                    "(Status = 'Active' AND CheckOutTime IS NULL AND StaffOutId IS NULL) OR " +
                    "(Status <> 'Active' AND CheckOutTime IS NOT NULL AND StaffOutId IS NOT NULL)");
            });
            entity.HasKey(s => s.SessionId);
            entity.Property(s => s.SessionId).HasMaxLength(50);
            entity.Property(s => s.VehicleType).HasConversion<string>();
            entity.Property(s => s.Status).HasConversion<string>();
            entity.Ignore(s => s.Vehicle);

            entity.HasOne<ParkingZone>()
                  .WithMany()
                  .HasForeignKey(s => new { s.LotId, s.ZoneId })
                  .HasPrincipalKey(z => new { z.LotId, z.ZoneId })
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Card)
                  .WithMany()
                  .HasForeignKey(s => s.CardId)
                  .IsRequired()
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.StaffIn)
                  .WithMany()
                  .HasForeignKey(s => s.StaffInId)
                  .IsRequired()
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.StaffOut)
                  .WithMany()
                  .HasForeignKey(s => s.StaffOutId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(s => s.Violations)
                  .WithOne()
                  .HasForeignKey(v => v.SessionId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(s => s.Violations).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasIndex(s => s.CardId)
                  .IsUnique()
                  .HasDatabaseName("UX_ParkingSessions_ActiveCard")
                  .HasFilter("Status = 'Active'");

            entity.HasIndex(s => s.LicensePlate)
                  .IsUnique()
                  .HasDatabaseName("UX_ParkingSessions_ActivePlate")
                  .HasFilter("Status = 'Active' AND LicensePlate IS NOT NULL");

            entity.HasIndex(s => new { s.LotId, s.CheckInTime })
                  .HasDatabaseName("IX_ParkingSessions_Lot_CheckIn");
        });

        // 9. ViolationRecords
        modelBuilder.Entity<ViolationRecord>(entity =>
        {
            entity.ToTable("ViolationRecords", t =>
            {
                t.HasCheckConstraint("CK_ViolationRecords_Fine", "FineApplied >= 0");
                t.HasCheckConstraint("CK_ViolationRecords_Status", "Status IN ('Unpaid', 'Resolved')");
            });
            entity.HasKey(v => v.RecordId);
            entity.Property(v => v.RecordId).ValueGeneratedOnAdd();
            entity.Property(v => v.Status).HasConversion<string>();
            entity.HasOne<ViolationType>()
                  .WithMany()
                  .HasForeignKey(v => v.ViolationTypeId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(v => new { v.SessionId, v.ViolationTypeId, v.OccurredAt }).IsUnique();
        });

        // 10. Payments (sở hữu FK SessionId -> ParkingSession, quan hệ 1 – 0..1)
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", t =>
            {
                t.HasCheckConstraint("CK_Payments_Method", "LENGTH(TRIM(Method)) > 0");
                t.HasCheckConstraint("CK_Payments_Amount", "Amount >= 0");
                t.HasCheckConstraint("CK_Payments_Status", "Status IN ('Pending', 'Completed', 'Failed')");
            });
            entity.HasKey(p => p.PaymentId);
            entity.Property(p => p.PaymentId).HasMaxLength(50);
            entity.Property(p => p.MethodCode).HasColumnName("Method");
            entity.Property(p => p.Status).HasConversion<string>();
            entity.HasOne(p => p.Session)
                  .WithOne()
                  .HasForeignKey<Payment>(p => p.SessionId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(p => p.SessionId).IsUnique();
        });

        // 11. WalletTransactions
        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.ToTable("WalletTransactions", t =>
            {
                t.HasCheckConstraint("CK_WalletTx_Type", "Type IN ('TopUp', 'ParkingDebit', 'Refund')");
                t.HasCheckConstraint("CK_WalletTx_Amount", "Amount > 0 AND BalanceAfter >= 0");
                t.HasCheckConstraint("CK_WalletTx_Channel",
                    "(Type <> 'TopUp' AND TopUpChannel IS NULL) OR (Type = 'TopUp' AND TopUpChannel IN ('Cash', 'BankTransfer'))");
                t.HasCheckConstraint("CK_WalletTx_TopUpRef",
                    "Type <> 'TopUp' OR TopUpChannel <> 'BankTransfer' OR (BankReference IS NOT NULL AND TRIM(BankReference) <> '')");
                t.HasCheckConstraint("CK_WalletTx_DebitSess", "Type <> 'ParkingDebit' OR SessionId IS NOT NULL");
            });
            entity.HasKey(t => t.TransactionId);
            entity.Property(t => t.TransactionId).HasMaxLength(50);
            entity.Property(t => t.Type).HasConversion<string>();
            entity.Property(t => t.TopUpChannel).HasConversion<string>();
            entity.HasOne<ParkingSession>()
                  .WithMany()
                  .HasForeignKey(t => t.SessionId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
