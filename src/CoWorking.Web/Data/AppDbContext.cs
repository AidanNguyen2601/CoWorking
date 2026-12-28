using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<PermissionGroup> Groups => Set<PermissionGroup>();
    public DbSet<GroupPermission> GroupPermissions => Set<GroupPermission>();
    public DbSet<UserGroupMember> UserGroups => Set<UserGroupMember>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<UserBuilding> UserBuildings => Set<UserBuilding>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Space> Spaces => Set<Space>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<ContractLine> ContractLines => Set<ContractLine>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<ServiceItem> Services => Set<ServiceItem>();
    public DbSet<ServiceUsage> ServiceUsages => Set<ServiceUsage>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ReportDataset> Datasets => Set<ReportDataset>();
    public DbSet<DynamicReport> DynamicReports => Set<DynamicReport>();
    public DbSet<DashboardWidget> Widgets => Set<DashboardWidget>();
    public DbSet<SystemSetting> Settings => Set<SystemSetting>();
    public DbSet<UserGridSetting> GridSettings => Set<UserGridSetting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>().HasIndex(x => x.UserName).IsUnique();
        b.Entity<PermissionGroup>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Building>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Space>().HasIndex(x => new { x.BuildingId, x.Code }).IsUnique();
        b.Entity<Contract>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Invoice>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Invoice>().HasIndex(x => x.Period);
        b.Entity<Booking>().HasIndex(x => new { x.SpaceId, x.Start });
        b.Entity<AuditLog>().HasIndex(x => x.At);
        b.Entity<DashboardWidget>().HasIndex(x => x.UserId);

        b.Entity<GroupPermission>().HasKey(x => new { x.GroupId, x.Permission });
        b.Entity<UserGroupMember>().HasKey(x => new { x.UserId, x.GroupId });
        b.Entity<UserPermission>().HasKey(x => new { x.UserId, x.Permission });
        b.Entity<UserBuilding>().HasKey(x => new { x.UserId, x.BuildingId });
        b.Entity<SystemSetting>().HasKey(x => x.Key);
        b.Entity<UserGridSetting>().HasKey(x => new { x.UserId, x.GridKey });

        // Không xóa dây chuyền (tránh mất chứng từ và lỗi multiple cascade paths của SQL Server).
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        b.Entity<ContractLine>().HasOne(x => x.Contract).WithMany(x => x.Lines).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Booking>().HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ServiceUsage>().HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        // Bảng phụ của người dùng/nhóm: xóa theo chủ.
        b.Entity<PermissionGroup>().HasMany(x => x.Permissions).WithOne().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PermissionGroup>().HasMany(x => x.Members).WithOne(x => x.Group).HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<AppUser>().HasMany(x => x.Groups).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<AppUser>().HasMany(x => x.Permissions).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<AppUser>().HasMany(x => x.Buildings).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<DashboardWidget>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserGridSetting>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<DashboardWidget>().HasOne<ReportDataset>().WithMany().HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Restrict);
    }
}
