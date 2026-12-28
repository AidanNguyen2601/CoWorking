using System.Security.Cryptography;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Data;

public static class Seed
{
    public static async Task RunAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        await db.Database.EnsureCreatedAsync();

        if (!await db.Users.AnyAsync())
        {
            var password = config["Admin:Password"];
            if (string.IsNullOrWhiteSpace(password))
            {
                password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
                logger.LogWarning("Mật khẩu admin được sinh tự động: {Password} — hãy đổi ngay sau khi đăng nhập.", password);
            }
            var admin = new AppUser { UserName = "admin", FullName = "Quản trị hệ thống", Role = Roles.Admin };
            admin.PasswordHash = new PasswordHasher<AppUser>().HashPassword(admin, password);
            db.Users.Add(admin);
            await db.SaveChangesAsync();
        }

        if (config.GetValue("SeedDemo", false) && !await db.Buildings.AnyAsync())
        {
            var b = new Building { Code = "TN01", Name = "CoWork Center 1", Address = "Quận 1, TP. Hồ Chí Minh", Floors = 8 };
            b.Spaces.AddRange([
                new() { Code = "HD-02", Name = "Khu linh hoạt tầng 2", Type = SpaceType.HotDesk, Floor = 2, Capacity = 30, Units = 30, HourlyRate = 30000, DailyRate = 150000, MonthlyRate = 1800000 },
                new() { Code = "DD-03", Name = "Khu bàn cố định tầng 3", Type = SpaceType.DedicatedDesk, Floor = 3, Capacity = 20, Units = 20, DailyRate = 220000, MonthlyRate = 3000000 },
                new() { Code = "PO-401", Name = "Văn phòng 401 (6 người)", Type = SpaceType.PrivateOffice, Floor = 4, Capacity = 6, MonthlyRate = 18000000 },
                new() { Code = "MR-501", Name = "Phòng họp 10 người", Type = SpaceType.MeetingRoom, Floor = 5, Capacity = 10, HourlyRate = 250000, DailyRate = 1600000 }
            ]);
            db.Buildings.Add(b);
            db.Customers.Add(new Customer { Type = CustomerType.Company, Name = "Công ty Demo", Phone = "0900000000" });
            db.Services.AddRange(new ServiceItem { Name = "Gửi xe máy", UnitName = "tháng", Price = 150000 },
                new ServiceItem { Name = "In ấn A4", UnitName = "trang", Price = 1000 });
            await db.SaveChangesAsync();
        }
    }
}
