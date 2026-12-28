using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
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

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>().HasIndex(x => x.UserName).IsUnique();
        b.Entity<Building>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Space>().HasIndex(x => new { x.BuildingId, x.Code }).IsUnique();
        b.Entity<Contract>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Invoice>().HasIndex(x => x.Number).IsUnique();

        // Không xóa dây chuyền (tránh mất chứng từ và lỗi multiple cascade paths của SQL Server).
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        b.Entity<ContractLine>().HasOne(x => x.Contract).WithMany(x => x.Lines).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Booking>().HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ServiceUsage>().HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
