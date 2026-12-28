using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Data;

/// <summary>
/// Dữ liệu mẫu đầy đủ để hiểu nghiệp vụ. Mọi ngày tháng tính tương đối theo hôm nay.
/// Tên công ty, người, số điện thoại đều là giả lập.
/// </summary>
public class DemoData(AppDbContext db, BillingService billing)
{
    public const string DemoPassword = "Demo@2026";
    private readonly Random _rnd = new(2026);
    private static DateTime Today => DateTime.Today;
    private static DateTime MonthStart(int offset) => new DateTime(Today.Year, Today.Month, 1).AddMonths(offset);

    public async Task<bool> IsLoadedAsync() => await db.Settings.AnyAsync(s => s.Key == SettingKeys.DemoLoaded);

    public async Task<string> LoadAsync()
    {
        if (await IsLoadedAsync()) return "Dữ liệu mẫu đã được nạp trước đó.";
        using var _ = AuditInterceptor.Suppress();

        var buildings = await BuildingsAsync();
        var customers = await CustomersAsync();
        await ServicesAsync();
        var contracts = await ContractsAsync(buildings, customers);
        await BookingsAsync(buildings, customers);
        await UsagesAsync(buildings, customers, contracts);
        await InvoicesAsync();
        await TicketsAsync(buildings, customers, contracts);
        await UsersAsync(buildings);
        await ReportsAsync();

        db.Settings.Add(new SystemSetting { Key = SettingKeys.DemoLoaded, Value = DateTime.Now.ToString("s") });
        db.AuditLogs.Add(new AuditLog { At = DateTime.Now, UserName = "system", Action = "Seed", Entity = "Demo", Summary = "Nạp dữ liệu mẫu" });
        await db.SaveChangesAsync();
        return "Đã nạp dữ liệu mẫu.";
    }

    // ───────────── Tòa nhà & không gian ─────────────
    private async Task<List<Building>> BuildingsAsync()
    {
        var specs = new[]
        {
            ("CW-Q1", "CoWork Lê Lợi", "45 Lê Lợi, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh", 12, 1),
            ("CW-Q3", "CoWork Võ Văn Tần", "102 Võ Văn Tần, Phường 6, Quận 3, TP. Hồ Chí Minh", 8, 2),
            ("CW-HN", "CoWork Cầu Giấy", "88 Trần Duy Hưng, Cầu Giấy, Hà Nội", 15, 3),
        };
        var list = new List<Building>();
        foreach (var (code, name, address, floors, n) in specs)
        {
            if (await db.Buildings.Include(b => b.Spaces).FirstOrDefaultAsync(b => b.Code == code) is { } existing) { list.Add(existing); continue; }
            var b = new Building { Code = code, Name = name, Address = address, Floors = floors };
            b.Spaces.AddRange([
                new() { Code = "HD-02", Name = "Khu linh hoạt tầng 2", Type = SpaceType.HotDesk, Floor = 2, Capacity = 40, Units = 40, HourlyRate = 35000, DailyRate = 160000, MonthlyRate = 1900000 },
                new() { Code = "DD-03", Name = "Khu bàn cố định tầng 3", Type = SpaceType.DedicatedDesk, Floor = 3, Capacity = 24, Units = 24, DailyRate = 230000, MonthlyRate = 3200000 },
                new() { Code = $"PO-{n}01", Name = $"Văn phòng {n}01 (12 người)", Type = SpaceType.PrivateOffice, Floor = 4, Capacity = 12, MonthlyRate = 36000000 },
                new() { Code = $"PO-{n}02", Name = $"Văn phòng {n}02 (8 người)", Type = SpaceType.PrivateOffice, Floor = 4, Capacity = 8, MonthlyRate = 24000000 },
                new() { Code = $"PO-{n}03", Name = $"Văn phòng {n}03 (6 người)", Type = SpaceType.PrivateOffice, Floor = 5, Capacity = 6, MonthlyRate = 18000000 },
                new() { Code = $"PO-{n}04", Name = $"Văn phòng {n}04 (4 người)", Type = SpaceType.PrivateOffice, Floor = 5, Capacity = 4, DailyRate = 900000, MonthlyRate = 12000000 },
                new() { Code = $"MR-{n}01", Name = $"Phòng họp {n}01 (6 người)", Type = SpaceType.MeetingRoom, Floor = 6, Capacity = 6, HourlyRate = 200000, DailyRate = 1400000 },
                new() { Code = $"MR-{n}02", Name = $"Phòng họp {n}02 (12 người)", Type = SpaceType.MeetingRoom, Floor = 6, Capacity = 12, HourlyRate = 350000, DailyRate = 2400000 },
                new() { Code = $"EV-{n}01", Name = $"Hội trường sự kiện {n}01 (80 người)", Type = SpaceType.EventHall, Floor = 7, Capacity = 80, HourlyRate = 1500000, DailyRate = 10000000 },
                new() { Code = "VO-01", Name = "Gói văn phòng ảo", Type = SpaceType.VirtualOffice, Floor = 1, Capacity = 1, Units = 200, MonthlyRate = 900000 },
            ]);
            db.Buildings.Add(b);
            list.Add(b);
        }
        await db.SaveChangesAsync();
        return list;
    }

    // ───────────── Khách hàng ─────────────
    private static readonly string[] Companies =
    [
        "Công ty TNHH Phần mềm Sao Mai", "Công ty CP Truyền thông Biển Xanh", "Công ty TNHH Thiết kế Lam Hồng", "Công ty CP Công nghệ Ánh Dương",
        "Công ty TNHH Tư vấn Minh Khang", "Công ty CP Giáo dục Trí Việt", "Công ty TNHH Logistics Thuận Phát", "Công ty CP Thương mại điện tử Chợ Số",
        "Văn phòng đại diện Nordic Tech", "Công ty TNHH Kiến trúc Mộc", "Công ty CP Fintech An Tâm", "Công ty TNHH Marketing Cánh Diều",
        "Công ty CP Du lịch Hành Trình", "Công ty TNHH Dược phẩm Thiên Thảo", "Công ty TNHH Game Studio Rồng Vàng", "Công ty CP Năng lượng Xanh Bền Vững",
        "Công ty Luật TNHH Công Minh", "Công ty CP Dữ liệu Mây Trắng", "Công ty TNHH Sự kiện Ngôi Sao", "Công ty TNHH Kế toán Tín Nghĩa",
    ];
    private static readonly string[] People =
    [
        "Nguyễn Văn An", "Trần Thị Bích", "Lê Hoàng Cường", "Phạm Minh Đức", "Võ Thị Hà",
        "Đặng Quốc Huy", "Bùi Thu Lan", "Hoàng Gia Long", "Ngô Thanh Mai", "Đỗ Khánh Nam",
    ];
    private static readonly string[] Contacts = ["Nguyễn Thu Hằng", "Trần Quốc Bảo", "Lê Mỹ Duyên", "Phạm Tuấn Kiệt", "Hồ Ngọc Ánh", "Vũ Thành Trung"];

    private async Task<List<Customer>> CustomersAsync()
    {
        var list = new List<Customer>();
        for (var i = 0; i < Companies.Length; i++)
            list.Add(new Customer
            {
                Type = CustomerType.Company, Name = Companies[i], TaxCode = $"03{_rnd.Next(10000000, 99999999)}",
                ContactName = Contacts[i % Contacts.Length], Phone = $"028{_rnd.Next(1000000, 9999999)}",
                Email = $"lienhe{i + 1}@example.com", Address = i % 3 == 2 ? "Hà Nội" : "TP. Hồ Chí Minh"
            });
        for (var i = 0; i < People.Length; i++)
            list.Add(new Customer { Type = CustomerType.Individual, Name = People[i], Phone = $"09{_rnd.Next(10000000, 99999999)}", Email = $"khach{i + 1}@example.com" });
        db.Customers.AddRange(list);
        await db.SaveChangesAsync();
        return list;
    }

    private async Task ServicesAsync()
    {
        var items = new (string Name, string Unit, decimal Price)[]
        {
            ("Gửi xe máy", "tháng", 150000), ("Gửi ô tô", "tháng", 1800000), ("In ấn A4", "trang", 1000), ("In màu A4", "trang", 3000),
            ("Cà phê pha máy", "ly", 25000), ("Tủ locker", "tháng", 200000), ("Nhận thư, bưu phẩm", "tháng", 300000),
            ("Lễ tân tiếp khách riêng", "giờ", 120000), ("Thiết bị trình chiếu sự kiện", "buổi", 1500000),
        };
        foreach (var (name, unit, price) in items)
            if (!await db.Services.AnyAsync(s => s.Name == name))
                db.Services.Add(new ServiceItem { Name = name, UnitName = unit, Price = price });
        await db.SaveChangesAsync();
    }

    // ───────────── Hợp đồng ─────────────
    private record ContractSpec(int Customer, int Building, (string Space, int Qty)[] Lines, int StartMonth, int StartDay, int Months, ContractStatus Status, int? TerminateMonthsAgo = null, int? EndsInDays = null);

    private async Task<List<Contract>> ContractsAsync(List<Building> buildings, List<Customer> customers)
    {
        // StartMonth: số tháng so với tháng hiện tại (âm = quá khứ).
        var specs = new ContractSpec[]
        {
            new(0, 0, [("PO-101", 1)], -10, 1, 12, ContractStatus.Active),
            new(1, 0, [("DD-03", 6)], -5, 1, 12, ContractStatus.Active),
            new(2, 0, [("PO-102", 1)], 0, 1, 12, ContractStatus.Active, EndsInDays: 12),
            new(3, 0, [("HD-02", 10)], -3, 15, 6, ContractStatus.Active),
            new(8, 0, [("VO-01", 1)], -8, 1, 12, ContractStatus.Active),
            new(10, 0, [("PO-103", 1), ("DD-03", 4)], -2, 1, 24, ContractStatus.Active),
            new(20, 0, [("DD-03", 1)], -4, 10, 6, ContractStatus.Active),
            new(4, 0, [("PO-104", 1)], -14, 1, 12, ContractStatus.Terminated, 3),
            new(11, 0, [("DD-03", 3)], 0, 1, 12, ContractStatus.Draft),
            new(5, 1, [("PO-201", 1)], -6, 1, 12, ContractStatus.Active),
            new(6, 1, [("PO-202", 1)], -1, 1, 12, ContractStatus.Active),
            new(7, 1, [("HD-02", 15), ("DD-03", 5)], -7, 1, 12, ContractStatus.Active),
            new(9, 1, [("PO-203", 1)], 0, 1, 12, ContractStatus.Active, EndsInDays: 24),
            new(21, 1, [("VO-01", 1)], -2, 1, 12, ContractStatus.Active),
            new(12, 1, [("PO-204", 1)], -1, 1, 12, ContractStatus.Cancelled),
            new(13, 2, [("PO-301", 1)], -9, 1, 12, ContractStatus.Active),
            new(14, 2, [("PO-302", 1), ("PO-303", 1)], -4, 1, 24, ContractStatus.Active),
            new(15, 2, [("DD-03", 8)], -6, 1, 12, ContractStatus.Active),
            new(16, 2, [("VO-01", 1)], -3, 1, 12, ContractStatus.Active),
            new(17, 2, [("HD-02", 12)], -2, 1, 6, ContractStatus.Active),
            new(22, 2, [("DD-03", 1)], -1, 5, 3, ContractStatus.Active),
            new(18, 2, [("PO-304", 1)], 1, 1, 12, ContractStatus.Draft),
            new(19, 2, [("DD-03", 2)], -12, 1, 12, ContractStatus.Active),
        };
        var list = new List<Contract>();
        foreach (var s in specs)
        {
            var b = buildings[s.Building];
            var start = s.EndsInDays is int ends
                ? Today.AddDays(ends).AddMonths(-s.Months).AddDays(1)
                : MonthStart(s.StartMonth).AddDays(s.StartDay - 1);
            var c = new Contract
            {
                Number = ContractService.NewNumber(), BuildingId = b.Id, CustomerId = customers[s.Customer].Id,
                StartDate = start, EndDate = start.AddMonths(s.Months).AddDays(-1), Status = s.Status,
                Note = s.Status == ContractStatus.Terminated ? "Khách chuyển văn phòng, thanh lý trước hạn" : null
            };
            foreach (var (code, qty) in s.Lines)
            {
                var space = b.Spaces.First(x => x.Code == code);
                c.Lines.Add(new ContractLine { SpaceId = space.Id, Quantity = qty, MonthlyPrice = space.MonthlyRate });
            }
            c.Deposit = c.MonthlyTotal * 2;
            if (s.TerminateMonthsAgo is int ago) c.EndDate = MonthStart(-ago).AddDays(-1);
            list.Add(c);
        }
        db.Contracts.AddRange(list);
        await db.SaveChangesAsync();
        return list;
    }

    // ───────────── Đặt chỗ ─────────────
    private async Task BookingsAsync(List<Building> buildings, List<Customer> customers)
    {
        var walkIns = customers.Where((c, i) => i is 11 or 12 or 18 or >= 23).ToList();
        var anyone = customers;
        var slots = new[] { (8, 10), (10, 12), (13, 15), (15, 17), (17, 19) };
        var now = DateTime.Now;
        var list = new List<Booking>();
        for (var d = Today.AddDays(-125); d <= Today.AddDays(14); d = d.AddDays(1))
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) continue;
            foreach (var b in buildings)
            {
                foreach (var room in b.Spaces.Where(s => s.Type == SpaceType.MeetingRoom))
                {
                    var n = _rnd.Next(0, room.Capacity > 6 ? 3 : 4);
                    foreach (var (h1, h2) in slots.OrderBy(_ => _rnd.Next()).Take(n))
                        list.Add(NewBooking(anyone[_rnd.Next(anyone.Count)], room, BookingUnit.Hour, d.AddHours(h1), d.AddHours(h2), 1, now));
                }
                var hall = b.Spaces.First(s => s.Type == SpaceType.EventHall);
                if (_rnd.Next(12) == 0)
                    list.Add(NewBooking(anyone[_rnd.Next(anyone.Count)], hall, BookingUnit.Day, d, d.AddDays(1), 1, now));
                var hot = b.Spaces.First(s => s.Type == SpaceType.HotDesk);
                for (var k = _rnd.Next(0, 5); k > 0; k--)
                    list.Add(NewBooking(walkIns[_rnd.Next(walkIns.Count)], hot, BookingUnit.Day, d, d.AddDays(1), _rnd.Next(1, 3), now));
                if (_rnd.Next(3) == 0)
                    list.Add(NewBooking(walkIns[_rnd.Next(walkIns.Count)], hot, BookingUnit.Hour, d.AddHours(9), d.AddHours(9 + _rnd.Next(2, 6)), 1, now));
            }
        }
        db.Bookings.AddRange(list);
        await db.SaveChangesAsync();
    }

    private Booking NewBooking(Customer c, Space s, BookingUnit unit, DateTime start, DateTime end, int qty, DateTime now)
    {
        var cancelled = _rnd.Next(100) < 6;
        var status = cancelled ? BookingStatus.Cancelled
            : end <= now ? BookingStatus.Completed
            : start <= now ? BookingStatus.CheckedIn
            : BookingStatus.Confirmed;
        return new Booking
        {
            CustomerId = c.Id, SpaceId = s.Id, Unit = unit, Start = start, End = end, Quantity = qty, Status = status,
            Amount = Rules.BookingAmount(unit == BookingUnit.Hour, start, end, s.HourlyRate, s.DailyRate, qty)
        };
    }

    // ───────────── Dịch vụ phát sinh ─────────────
    private async Task UsagesAsync(List<Building> buildings, List<Customer> customers, List<Contract> contracts)
    {
        var services = await db.Services.ToDictionaryAsync(s => s.Name);
        var tenants = contracts.Where(c => c.Status is ContractStatus.Active).ToList();
        for (var m = -4; m <= 0; m++)
        {
            var first = MonthStart(m);
            foreach (var c in tenants.Where(c => c.StartDate <= first.AddMonths(1) && c.EndDate >= first))
            {
                var isVirtual = c.Lines.All(l => l.Quantity == 1 && buildings.SelectMany(b => b.Spaces).First(s => s.Id == l.SpaceId).Type == SpaceType.VirtualOffice);
                if (isVirtual) { Use(c.CustomerId, c.BuildingId, services["Nhận thư, bưu phẩm"], first, 1); continue; }
                Use(c.CustomerId, c.BuildingId, services["Gửi xe máy"], first, _rnd.Next(2, 12));
                if (_rnd.Next(3) == 0) Use(c.CustomerId, c.BuildingId, services["Gửi ô tô"], first, _rnd.Next(1, 3));
                for (var k = _rnd.Next(1, 5); k > 0; k--)
                {
                    var day = first.AddDays(_rnd.Next(0, 27));
                    if (day > Today) continue;
                    Use(c.CustomerId, c.BuildingId, services[_rnd.Next(4) == 0 ? "In màu A4" : "In ấn A4"], day, _rnd.Next(20, 300));
                }
                if (_rnd.Next(2) == 0 && first.AddDays(12) <= Today) Use(c.CustomerId, c.BuildingId, services["Cà phê pha máy"], first.AddDays(12), _rnd.Next(10, 60));
            }
        }
        // Khách vãng lai dùng dịch vụ kèm đặt chỗ.
        for (var k = 0; k < 60; k++)
        {
            var day = Today.AddDays(-_rnd.Next(0, 120));
            var b = buildings[_rnd.Next(buildings.Count)];
            Use(customers[_rnd.Next(20, customers.Count)].Id, b.Id, services[_rnd.Next(3) == 0 ? "Lễ tân tiếp khách riêng" : "Cà phê pha máy"], day, _rnd.Next(1, 6));
        }
        await db.SaveChangesAsync();
    }

    private void Use(int customerId, int? buildingId, ServiceItem s, DateTime date, decimal qty) =>
        db.ServiceUsages.Add(new ServiceUsage { CustomerId = customerId, BuildingId = buildingId, ServiceItemId = s.Id, Date = date, Quantity = qty, Price = s.Price });

    // ───────────── Hóa đơn & thu tiền ─────────────
    private async Task InvoicesAsync()
    {
        var methods = Enum.GetValues<PaymentMethod>();
        for (var m = -4; m <= -1; m++)
        {
            var period = MonthStart(m);
            var issue = period.AddMonths(1);
            await billing.GenerateAsync(period.Year, period.Month, null, issue);
            var key = period.ToString("yyyy-MM");
            var invoices = await db.Invoices.Where(i => i.Period == key && i.Status == InvoiceStatus.Unpaid).ToListAsync();
            foreach (var inv in invoices)
            {
                var roll = _rnd.Next(100);
                // Kỳ càng gần hiện tại càng nhiều khoản chưa thu, để có công nợ và nợ quá hạn.
                var (paidPct, partialPct) = m switch { <= -3 => (100, 0), -2 => (82, 10), _ => (45, 20) };
                var method = methods[_rnd.Next(methods.Length) % methods.Length];
                var paidAt = issue.AddDays(_rnd.Next(1, 12)).AddHours(9 + _rnd.Next(8));
                if (paidAt > DateTime.Now) paidAt = DateTime.Now.AddHours(-1);
                if (roll < paidPct)
                    await billing.PayAsync(inv.Id, inv.Total, method, null, "ketoan", paidAt);
                else if (roll < paidPct + partialPct)
                    await billing.PayAsync(inv.Id, Math.Round(inv.Total * 0.5m, 0), method, "Thu đợt 1", "ketoan", paidAt);
            }
        }
    }

    // ───────────── Yêu cầu hỗ trợ ─────────────
    private async Task TicketsAsync(List<Building> buildings, List<Customer> customers, List<Contract> contracts)
    {
        var titles = new (string Title, TicketPriority P)[]
        {
            ("Máy lạnh văn phòng không mát", TicketPriority.High), ("Xin cấp thêm 2 thẻ ra vào", TicketPriority.Normal),
            ("Wifi tầng 5 chập chờn", TicketPriority.High), ("Đề nghị xuất hóa đơn VAT tháng trước", TicketPriority.Normal),
            ("Bóng đèn khu linh hoạt bị hỏng", TicketPriority.Low), ("Cần hỗ trợ tổ chức sự kiện 80 người", TicketPriority.Normal),
            ("Máy in tầng 2 kẹt giấy", TicketPriority.Low), ("Dọn dẹp phòng họp sau sự kiện", TicketPriority.Normal),
            ("Đăng ký thêm chỗ gửi ô tô", TicketPriority.Low), ("Nhận hộ bưu phẩm cồng kềnh", TicketPriority.Low),
            ("Đổi mật khẩu wifi khách", TicketPriority.Normal), ("Điều chỉnh hợp đồng thêm 2 bàn", TicketPriority.Normal),
            ("Cửa văn phòng bị kẹt khóa", TicketPriority.High), ("Xin bảng giá văn phòng 10 người", TicketPriority.Low),
            ("Âm thanh phòng họp bị rè", TicketPriority.Normal), ("Gia hạn hợp đồng thêm 12 tháng", TicketPriority.High),
            ("Phản ánh tiếng ồn khu linh hoạt", TicketPriority.Normal), ("Cấp lại bản in hóa đơn", TicketPriority.Low),
        };
        var tenants = contracts.Where(c => c.Status == ContractStatus.Active).ToList();
        for (var i = 0; i < titles.Length; i++)
        {
            var c = tenants[i % tenants.Count];
            var created = DateTime.Now.AddDays(-_rnd.Next(0, 60)).AddHours(-_rnd.Next(0, 8));
            var status = (DateTime.Now - created).TotalDays switch { > 20 => TicketStatus.Resolved, > 5 => i % 3 == 0 ? TicketStatus.InProgress : TicketStatus.Resolved, _ => i % 2 == 0 ? TicketStatus.Open : TicketStatus.InProgress };
            db.Tickets.Add(new Ticket
            {
                CustomerId = c.CustomerId, BuildingId = c.BuildingId, Title = titles[i].Title, Priority = titles[i].P, Status = status,
                CreatedAt = created, Description = "Khách báo qua lễ tân. Ghi nhận và chuyển bộ phận phụ trách."
            });
        }
        await db.SaveChangesAsync();
    }

    // ───────────── Người dùng mẫu: nhóm quyền + vùng dữ liệu + quyền riêng ─────────────
    private async Task UsersAsync(List<Building> b)
    {
        var groups = await db.Groups.ToDictionaryAsync(g => g.Name, g => g.Id);
        const string manager = "Quản lý chi nhánh";
        if (!groups.ContainsKey(manager))
        {
            var g = new PermissionGroup { Name = manager, Description = "Toàn quyền nghiệp vụ trong chi nhánh, không quản trị hệ thống" };
            g.Permissions.AddRange(P.All.Where(p => !p.StartsWith("Admin.") && p is not P.ReportsDesign and not P.DashboardDefault)
                .Select(p => new GroupPermission { Permission = p }));
            db.Groups.Add(g);
            await db.SaveChangesAsync();
            groups[manager] = g.Id;
        }
        var specs = new (string User, string Name, string Group, int[]? Buildings, (string Perm, bool Grant)[] Extra)[]
        {
            ("sales.hcm", "Trần Minh Khoa", "Kinh doanh", [b[0].Id, b[1].Id], []),
            ("letan.q1", "Lý Ngọc Hân", "Lễ tân", [b[0].Id], [(P.ReportsStandard, true)]),
            ("letan.hn", "Phan Thu Trang", "Lễ tân", [b[2].Id], []),
            ("ketoan", "Đinh Hải Yến", "Kế toán", null, [(P.InvoicesVoid, false)]),
            ("quanly.hn", "Vũ Đức Thắng", manager, [b[2].Id], []),
        };
        var hasher = new PasswordHasher<AppUser>();
        foreach (var s in specs)
        {
            if (await db.Users.AnyAsync(u => u.UserName == s.User) || !groups.TryGetValue(s.Group, out var gid)) continue;
            var u = new AppUser { UserName = s.User, FullName = s.Name, AllBuildings = s.Buildings is null, Email = $"{s.User}@example.com" };
            u.PasswordHash = hasher.HashPassword(u, DemoPassword);
            u.Groups.Add(new UserGroupMember { GroupId = gid });
            foreach (var id in s.Buildings ?? []) u.Buildings.Add(new UserBuilding { BuildingId = id });
            foreach (var (perm, grant) in s.Extra) u.Permissions.Add(new UserPermission { Permission = perm, IsGranted = grant });
            db.Users.Add(u);
        }
        await db.SaveChangesAsync();
    }

    // ───────────── Dataset & báo cáo động mẫu ─────────────
    private const string ScopeInvoice = "(@ScopeBuildingIds IS NULL OR i.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT(@ScopeBuildingIds, ',')))";
    private const string ScopeSpace = "(@ScopeBuildingIds IS NULL OR s.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT(@ScopeBuildingIds, ',')))";

    private async Task ReportsAsync()
    {
        var year = Today.Year;
        var sets = new (string Name, string Desc, string Sql, string? Params, ChartType Chart, string? Label, string? Values, string Category)[]
        {
            ("Doanh thu theo tòa nhà", "Phải thu, đã thu, còn nợ của từng tòa nhà trong năm.",
             $"""
             SELECT b.Code AS [Tòa nhà], b.Name AS [Tên tòa nhà],
                    SUM(i.Total) AS [Phải thu], SUM(i.PaidAmount) AS [Đã thu], SUM(i.Total - i.PaidAmount) AS [Còn nợ]
             FROM Invoices i
             JOIN Buildings b ON b.Id = i.BuildingId
             WHERE i.Status <> 3 -- 3 = Đã hủy
               AND i.Period LIKE CAST(@Year AS nvarchar(4)) + '-%'
               AND {ScopeInvoice}
             GROUP BY b.Code, b.Name
             ORDER BY b.Code
             """, $"Year|Năm|int|{year}", ChartType.Bar, "Tòa nhà", "Phải thu,Đã thu", "Doanh thu"),
            ("Top khách hàng theo doanh thu", "Những khách hàng mang lại doanh thu lớn nhất trong khoảng thời gian.",
             $"""
             SELECT TOP (@Top) c.Name AS [Khách hàng], COUNT(*) AS [Số hóa đơn], SUM(i.Total) AS [Doanh thu]
             FROM Invoices i
             JOIN Customers c ON c.Id = i.CustomerId
             WHERE i.Status <> 3
               AND i.IssueDate >= @FromDate AND i.IssueDate < DATEADD(day, 1, @ToDate)
               AND {ScopeInvoice}
             GROUP BY c.Name
             ORDER BY [Doanh thu] DESC
             """, "Top|Số khách hàng|int|10\nFromDate|Từ ngày|date|year_start\nToDate|Đến ngày|date|today", ChartType.HBar, "Khách hàng", "Doanh thu", "Doanh thu"),
            ("Công suất phòng họp theo khung giờ", "Khung giờ nào phòng họp được đặt nhiều nhất — dùng để định giá giờ cao điểm.",
             $"""
             SELECT DATEPART(hour, bk.Start) AS [Giờ bắt đầu], COUNT(*) AS [Số lượt],
                    CAST(SUM(DATEDIFF(minute, bk.Start, bk.[End])) / 60.0 AS decimal(10, 1)) AS [Số giờ]
             FROM Bookings bk
             JOIN Spaces s ON s.Id = bk.SpaceId
             WHERE s.Type = 3 -- 3 = Phòng họp
               AND bk.Status <> 3 -- 3 = Đã hủy
               AND bk.Start >= @FromDate AND bk.Start < DATEADD(day, 1, @ToDate)
               AND {ScopeSpace}
             GROUP BY DATEPART(hour, bk.Start)
             ORDER BY [Giờ bắt đầu]
             """, "FromDate|Từ ngày|date|today-90\nToDate|Đến ngày|date|today", ChartType.Bar, "Giờ bắt đầu", "Số lượt", "Vận hành"),
            ("Khách hàng chưa có hợp đồng hiệu lực", "Khách vãng lai, tiềm năng để chào hợp đồng thuê dài hạn.",
             """
             SELECT c.Name AS [Khách hàng],
                    CASE c.Type WHEN 1 THEN N'Doanh nghiệp' ELSE N'Cá nhân' END AS [Loại],
                    c.Phone AS [Điện thoại], c.Email AS [Email],
                    (SELECT COUNT(*) FROM Bookings b WHERE b.CustomerId = c.Id AND b.Status <> 3) AS [Số lượt đặt chỗ],
                    (SELECT MAX(b.Start) FROM Bookings b WHERE b.CustomerId = c.Id AND b.Status <> 3) AS [Lần đặt gần nhất]
             FROM Customers c
             WHERE NOT EXISTS (SELECT 1 FROM Contracts k WHERE k.CustomerId = c.Id AND k.Status = 1 AND k.EndDate >= @Today)
             ORDER BY [Số lượt đặt chỗ] DESC
             """, null, ChartType.None, null, null, "Kinh doanh"),
            ("Doanh thu dịch vụ theo tháng", "Doanh thu dịch vụ phát sinh 6 tháng gần nhất.",
             """
             SELECT FORMAT(u.Date, 'yyyy-MM') AS [Tháng], CAST(SUM(u.Quantity * u.Price) AS decimal(18, 0)) AS [Doanh thu dịch vụ]
             FROM ServiceUsages u
             WHERE u.Date >= DATEADD(month, -6, @Today)
               AND (@ScopeBuildingIds IS NULL OR u.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT(@ScopeBuildingIds, ',')))
             GROUP BY FORMAT(u.Date, 'yyyy-MM')
             ORDER BY [Tháng]
             """, null, ChartType.Line, "Tháng", "Doanh thu dịch vụ", "Doanh thu"),
            ("Tổng công nợ hiện tại", "Một con số: tổng tiền khách còn nợ — dùng làm widget chỉ số.",
             $"""
             SELECT SUM(i.Total - i.PaidAmount) AS [Tổng công nợ]
             FROM Invoices i
             WHERE i.Status IN (0, 1) AND {ScopeInvoice}
             """, null, ChartType.None, null, null, "Công nợ"),
        };
        foreach (var s in sets)
        {
            if (await db.Datasets.AnyAsync(d => d.Name == s.Name)) continue;
            var ds = new ReportDataset { Name = s.Name, Description = s.Desc, Sql = s.Sql, Parameters = s.Params, UpdatedAt = DateTime.Now, UpdatedBy = "system" };
            db.Datasets.Add(ds);
            await db.SaveChangesAsync();
            if (s.Name != "Tổng công nợ hiện tại")
                db.DynamicReports.Add(new DynamicReport
                {
                    Name = s.Name, Description = s.Desc, Category = s.Category, DatasetId = ds.Id,
                    Chart = s.Chart, LabelColumn = s.Label, ValueColumns = s.Values
                });
            if (s.Name is "Doanh thu dịch vụ theo tháng" or "Tổng công nợ hiện tại")
            {
                var order = await db.Widgets.Where(w => w.UserId == null).Select(w => (int?)w.Order).MaxAsync() ?? 0;
                db.Widgets.Add(new DashboardWidget
                {
                    UserId = null, Order = order + 1, Kind = WidgetKind.Dataset, DatasetId = ds.Id, Chart = s.Chart,
                    Width = s.Chart == ChartType.None ? 3 : 6, LabelColumn = s.Label, ValueColumns = s.Values
                });
            }
        }
        await db.SaveChangesAsync();
    }
}
