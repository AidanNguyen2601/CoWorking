using System.Security.Cryptography;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoWorking.Web.Data;

public static class Seed
{
    /// <summary>Migration đầu tiên — ứng với CSDL cũ tạo bằng EnsureCreated.</summary>
    private const string InitialMigration = "20261228040258_Initial";

    public static async Task RunAsync(IServiceProvider sp, IConfiguration config, ILogger logger)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        using var _ = AuditInterceptor.Suppress();

        await BaselineAsync(db, logger);
        // Row-Level Security dùng SCHEMABINDING nên phải gỡ trước khi migrate, tạo lại sau đó.
        if (await db.GetService<IRelationalDatabaseCreator>().ExistsAsync())
            await db.Database.ExecuteSqlRawAsync(ScopeSecurity.DropSql);
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync(DatasetRunner.EnsureReaderSql);
        await db.Database.ExecuteSqlRawAsync(ScopeSecurity.CreateSchemaSql);
        foreach (var sql in ScopeSecurity.CreateSql) await db.Database.ExecuteSqlRawAsync(sql);
        await EnsureGroupsAsync(db);
        await EnsureAdminAsync(db, config, logger);

        if (!await db.Widgets.AnyAsync(w => w.UserId == null))
        {
            db.Widgets.AddRange(WidgetService.NewDefaultWidgets(null));
            await db.SaveChangesAsync();
        }

        if (config.GetValue("SeedDemo", false))
        {
            var demo = sp.GetRequiredService<DemoData>();
            if (!await demo.IsLoadedAsync())
            {
                logger.LogInformation("Đang nạp dữ liệu mẫu...");
                await demo.LoadAsync();
                logger.LogInformation("Đã nạp dữ liệu mẫu. Tài khoản mẫu dùng mật khẩu {Password}.", DemoData.DemoPassword);
            }
        }
    }

    /// <summary>CSDL tạo bằng EnsureCreated chưa có bảng lịch sử migration: đánh dấu đã ở mốc Initial để không tạo lại bảng.</summary>
    private static async Task BaselineAsync(AppDbContext db, ILogger logger)
    {
        var creator = db.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync()) return;
        var rows = await db.Database.ExecuteSqlRawAsync($"""
            IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL AND OBJECT_ID(N'[Users]') IS NOT NULL
            BEGIN
                CREATE TABLE [__EFMigrationsHistory] ([MigrationId] nvarchar(150) NOT NULL, [ProductVersion] nvarchar(32) NOT NULL,
                    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId]));
                INSERT INTO [__EFMigrationsHistory] VALUES (N'{InitialMigration}', N'10.0.16');
            END
            """);
        if (rows > 0) logger.LogInformation("Đã chuyển CSDL cũ sang EF Migrations (mốc {Migration}).", InitialMigration);
    }

    /// <summary>Nhóm mặc định đã được migration tạo; ở đây bổ sung quyền mới cho nhóm quản trị khi phần mềm thêm tính năng.</summary>
    private static async Task EnsureGroupsAsync(AppDbContext db)
    {
        foreach (var (name, description, _, perms) in P.DefaultGroups)
        {
            var g = await db.Groups.Include(x => x.Permissions).FirstOrDefaultAsync(x => x.Name == name);
            if (g is null)
            {
                g = new PermissionGroup { Name = name, Description = description };
                g.Permissions.AddRange(perms.Select(p => new GroupPermission { Permission = p }));
                db.Groups.Add(g);
            }
            else if (name == P.DefaultGroups[0].Name)
            {
                foreach (var p in P.All.Except(g.Permissions.Select(x => x.Permission)))
                    g.Permissions.Add(new GroupPermission { Permission = p });
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task EnsureAdminAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (await db.Users.AnyAsync()) return;
        var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
            logger.LogWarning("Mật khẩu admin được sinh tự động: {Password} — hãy đổi ngay sau khi đăng nhập.", password);
        }
        var adminGroup = await db.Groups.FirstAsync(g => g.Name == P.DefaultGroups[0].Name);
        var admin = new AppUser { UserName = "admin", FullName = "Quản trị hệ thống" };
        admin.PasswordHash = new PasswordHasher<AppUser>().HashPassword(admin, password);
        admin.Groups.Add(new UserGroupMember { GroupId = adminGroup.Id });
        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }
}
