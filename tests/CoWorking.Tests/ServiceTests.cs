using CoWorking.Web.Data;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CoWorking.Tests;

/// <summary>
/// CSDL SQLite trong bộ nhớ cho test nghiệp vụ. RowVersion do SQL Server sinh, SQLite không có: đặt thành cột thường.
/// </summary>
public sealed class TestDb : AppDbContext
{
    private readonly SqliteConnection _conn;

    private TestDb(SqliteConnection conn) : base(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options) => _conn = conn;

    public static TestDb Create()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var db = new TestDb(conn);
        db.Database.EnsureCreated();
        return db;
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        foreach (var e in b.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
            b.Entity(e.ClrType).Property(nameof(Entity.RowVersion)).ValueGeneratedNever().IsConcurrencyToken(false).HasDefaultValue(Array.Empty<byte>());
    }

    public override void Dispose() { base.Dispose(); _conn.Dispose(); }
}

public class ServiceTests : IDisposable
{
    private readonly TestDb _db = TestDb.Create();
    private readonly IConfiguration _config = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Billing:VatRate"] = "0.1", ["Billing:DueDays"] = "7" }).Build();
    private readonly Building _b;
    private readonly Space _room, _desks, _office;
    private readonly Customer _c1, _c2;

    public ServiceTests()
    {
        _b = new Building { Code = "T1", Name = "Tòa thử", Address = "x" };
        _room = new Space { Building = _b, Code = "MR", Name = "Phòng họp", Type = SpaceType.MeetingRoom, Units = 1, HourlyRate = 200_000, DailyRate = 1_400_000 };
        _desks = new Space { Building = _b, Code = "HD", Name = "Hot desk", Type = SpaceType.HotDesk, Units = 3, HourlyRate = 30_000, DailyRate = 150_000, MonthlyRate = 1_800_000 };
        _office = new Space { Building = _b, Code = "PO", Name = "Văn phòng", Type = SpaceType.PrivateOffice, Units = 1, MonthlyRate = 3_000_000 };
        _c1 = new Customer { Name = "Khách 1", Phone = "1" };
        _c2 = new Customer { Name = "Khách 2", Phone = "2" };
        _db.AddRange(_room, _desks, _office, _c1, _c2);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private Task<string?> Book(Space s, Customer c, DateTime start, DateTime end, int qty = 1, BookingUnit unit = BookingUnit.Hour) =>
        new BookingService(_db).CreateAsync(new Booking { SpaceId = s.Id, CustomerId = c.Id, Start = start, End = end, Quantity = qty, Unit = unit });

    [Fact]
    public async Task Booking_BlocksOverlapOnSingleUnitRoom()
    {
        var d = DateTime.Today.AddDays(3);
        Assert.Null(await Book(_room, _c1, d.AddHours(9), d.AddHours(11)));
        Assert.NotNull(await Book(_room, _c2, d.AddHours(10), d.AddHours(12)));   // trùng
        Assert.Null(await Book(_room, _c2, d.AddHours(11), d.AddHours(12)));      // nối tiếp: được
        Assert.Equal(400_000m, _db.Bookings.Single(b => b.CustomerId == _c1.Id).Amount);
    }

    [Fact]
    public async Task Booking_CountsUnitsLeasedByContracts()
    {
        var today = DateTime.Today;
        _db.Contracts.Add(new Contract
        {
            Number = "K1", BuildingId = _b.Id, CustomerId = _c1.Id, Status = ContractStatus.Active,
            StartDate = today.AddDays(-10), EndDate = today.AddDays(60),
            Lines = [new ContractLine { SpaceId = _desks.Id, Quantity = 2, MonthlyPrice = 1_800_000 }]
        });
        await _db.SaveChangesAsync();
        var d = today.AddDays(1);
        Assert.Null(await Book(_desks, _c2, d, d.AddDays(1), 1, BookingUnit.Day));        // 2 thuê + 1 = 3 suất
        Assert.NotNull(await Book(_desks, _c2, d, d.AddDays(1), 1, BookingUnit.Day));     // hết suất
    }

    [Fact]
    public async Task Booking_RejectsInvalidInput()
    {
        var d = DateTime.Today.AddDays(2);
        Assert.NotNull(await Book(_room, _c1, d.AddHours(10), d.AddHours(9)));            // kết thúc trước bắt đầu
        Assert.NotNull(await Book(_office, _c1, d.AddHours(9), d.AddHours(10)));          // không bán theo giờ
        Assert.NotNull(await new BookingService(_db).CreateAsync(new Booking { SpaceId = _room.Id, CustomerId = 999, Start = d.AddHours(9), End = d.AddHours(10), Quantity = 1 }));
    }

    [Fact]
    public async Task Booking_CannotCancelInvoicedBooking()
    {
        var d = DateTime.Today.AddDays(-2);
        Assert.Null(await Book(_room, _c1, d.AddHours(9), d.AddHours(10)));
        var b = _db.Bookings.Single();
        b.InvoiceId = null;
        var inv = new Invoice { Number = "X", CustomerId = _c1.Id, Period = "2026-01", Total = 1 };
        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        b.InvoiceId = inv.Id;
        await _db.SaveChangesAsync();
        var (error, _) = await new BookingService(_db).SetStatusAsync(b.Id, BookingStatus.Cancelled);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task Contract_ActivationBlocksOverselling()
    {
        var svc = new ContractService(_db, new BookingService(_db));
        var start = DateTime.Today.AddMonths(1);
        Contract New(string n) => new()
        {
            Number = n, BuildingId = _b.Id, CustomerId = _c1.Id, StartDate = start, EndDate = start.AddMonths(12).AddDays(-1),
            Lines = [new ContractLine { SpaceId = _office.Id, Quantity = 1, MonthlyPrice = 3_000_000 }]
        };
        var k1 = New("K1"); var k2 = New("K2");
        _db.Contracts.AddRange(k1, k2);
        await _db.SaveChangesAsync();
        Assert.Null(await svc.ActivateAsync(k1.Id));
        Assert.NotNull(await svc.ActivateAsync(k2.Id));
        Assert.NotNull(await svc.ActivateAsync(k1.Id)); // không kích hoạt lại hợp đồng đã hiệu lực
    }

    [Fact]
    public async Task Billing_ProratesRent_AddsVat_AndNeverDoubleCharges()
    {
        // Hợp đồng bắt đầu 16/04/2026: tháng 4 có 30 ngày → 15 ngày = 1.500.000; VAT 10%.
        _db.Contracts.Add(new Contract
        {
            Number = "K1", BuildingId = _b.Id, CustomerId = _c1.Id, Status = ContractStatus.Active,
            StartDate = new DateTime(2026, 4, 16), EndDate = new DateTime(2027, 4, 15),
            Lines = [new ContractLine { SpaceId = _office.Id, Quantity = 1, MonthlyPrice = 3_000_000 }]
        });
        await _db.SaveChangesAsync();
        var billing = new BillingService(_db, _config);

        Assert.Equal(1, await billing.GenerateAsync(2026, 4, null, new DateTime(2026, 5, 1)));
        var inv = _db.Invoices.Include(i => i.Lines).Single();
        Assert.Equal(1_500_000m, inv.SubTotal);
        Assert.Equal(150_000m, inv.Vat);
        Assert.Equal(1_650_000m, inv.Total);
        Assert.Equal(new DateTime(2026, 5, 8), inv.DueDate);
        Assert.Equal(_b.Id, inv.BuildingId);

        Assert.Equal(0, await billing.GenerateAsync(2026, 4));   // lập lại cùng kỳ: không tính trùng
        Assert.Equal(1, await billing.GenerateAsync(2026, 5));   // tháng sau: đủ tháng
        Assert.Equal(3_300_000m, _db.Invoices.Single(i => i.Period == "2026-05").Total);
    }

    [Fact]
    public async Task Billing_IncludesBookingsAndServicesOnce_AndVoidReleasesThem()
    {
        var d = new DateTime(2026, 3, 10);
        _db.Bookings.Add(new Booking { SpaceId = _room.Id, CustomerId = _c2.Id, Start = d.AddHours(9), End = d.AddHours(11), Quantity = 1, Amount = 400_000 });
        var svcItem = new ServiceItem { Name = "In", UnitName = "trang", Price = 1_000 };
        _db.Services.Add(svcItem);
        await _db.SaveChangesAsync();
        _db.ServiceUsages.Add(new ServiceUsage { CustomerId = _c2.Id, BuildingId = _b.Id, ServiceItemId = svcItem.Id, Date = d, Quantity = 100, Price = 1_000 });
        await _db.SaveChangesAsync();
        var billing = new BillingService(_db, _config);

        Assert.Equal(1, await billing.GenerateAsync(2026, 3));
        var inv = _db.Invoices.Single();
        Assert.Equal(500_000m, inv.SubTotal);
        Assert.Equal(0, await billing.GenerateAsync(2026, 4));   // đã lên hóa đơn: kỳ sau không tính lại

        Assert.Null(await billing.VoidAsync(inv.Id));
        Assert.All(_db.Bookings.AsNoTracking(), b => Assert.Null(b.InvoiceId));
        Assert.Equal(1, await billing.GenerateAsync(2026, 3));   // hủy rồi lập lại được
    }

    [Fact]
    public async Task Billing_RespectsBuildingScope()
    {
        var other = new Building { Code = "T2", Name = "Tòa 2", Address = "y" };
        var otherRoom = new Space { Building = other, Code = "MR2", Name = "Phòng 2", Units = 1, HourlyRate = 100_000 };
        _db.AddRange(other, otherRoom);
        await _db.SaveChangesAsync();
        var d = new DateTime(2026, 3, 10);
        _db.Bookings.AddRange(
            new Booking { SpaceId = _room.Id, CustomerId = _c1.Id, Start = d.AddHours(9), End = d.AddHours(10), Quantity = 1, Amount = 200_000 },
            new Booking { SpaceId = otherRoom.Id, CustomerId = _c1.Id, Start = d.AddHours(9), End = d.AddHours(10), Quantity = 1, Amount = 100_000 });
        await _db.SaveChangesAsync();

        Assert.Equal(1, await new BillingService(_db, _config).GenerateAsync(2026, 3, [other.Id]));
        Assert.Equal(other.Id, _db.Invoices.Single().BuildingId);
        Assert.Equal(1, await new BillingService(_db, _config).GenerateAsync(2026, 3)); // phần còn lại của tòa 1
    }

    [Fact]
    public async Task Payments_PartialThenFull_RejectOverpayAndVoidAfterPayment()
    {
        var inv = new Invoice { Number = "HD1", CustomerId = _c1.Id, Period = "2026-03", Total = 1_000_000 };
        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        var billing = new BillingService(_db, _config);

        Assert.NotNull(await billing.PayAsync(inv.Id, 0, PaymentMethod.Cash, null, "kt"));
        Assert.Null(await billing.PayAsync(inv.Id, 400_000, PaymentMethod.BankTransfer, "đợt 1", "kt"));
        Assert.Equal(InvoiceStatus.Partial, _db.Invoices.AsNoTracking().Single().Status);
        Assert.NotNull(await billing.PayAsync(inv.Id, 600_001, PaymentMethod.Cash, null, "kt")); // vượt số còn nợ
        Assert.Null(await billing.PayAsync(inv.Id, 600_000, PaymentMethod.Cash, null, "kt"));
        var paid = _db.Invoices.AsNoTracking().Single();
        Assert.Equal((InvoiceStatus.Paid, 1_000_000m), (paid.Status, paid.PaidAmount));
        Assert.NotNull(await billing.VoidAsync(inv.Id)); // đã thu: không hủy được
        Assert.NotNull(await billing.PayAsync(inv.Id, 1, PaymentMethod.Cash, new string('x', 201), "kt")); // ghi chú quá dài
    }
}
