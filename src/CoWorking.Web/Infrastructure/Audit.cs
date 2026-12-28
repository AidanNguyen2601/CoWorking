using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CoWorking.Web.Infrastructure;

/// <summary>Tự ghi nhật ký thêm/sửa/xóa cho mọi thực thể khi SaveChanges.</summary>
public class AuditInterceptor(IHttpContextAccessor http) : SaveChangesInterceptor
{
    private static readonly AsyncLocal<bool> Suppressed = new();
    private static readonly HashSet<string> Masked = [nameof(AppUser.PasswordHash), nameof(AppUser.SecurityStamp)];
    private static readonly HashSet<string> NoiseOnly = [nameof(AppUser.FailedLogins), nameof(AppUser.LockoutEnd), nameof(AppUser.LastLoginAt)];
    /// <summary>Không ghi riêng: dòng hóa đơn đi theo hóa đơn; nhật ký không tự ghi chính nó.</summary>
    private static readonly HashSet<Type> Skipped = [typeof(AuditLog), typeof(InvoiceLine), typeof(UserGridSetting)];
    private readonly ConditionalWeakTable<DbContext, List<(EntityEntry Entry, AuditLog Log)>> _pending = new();

    /// <summary>Tắt nhật ký tạm thời (nạp dữ liệu mẫu, khởi tạo).</summary>
    public static IDisposable Suppress()
    {
        Suppressed.Value = true;
        return new Restore();
    }
    private sealed class Restore : IDisposable { public void Dispose() => Suppressed.Value = false; }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (Flush(eventData.Context) is { } db) db.SaveChanges();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
    {
        if (Flush(eventData.Context) is { } db) await db.SaveChangesAsync(ct);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is { } c) _pending.Remove(c);
    }

    private void Collect(DbContext? context)
    {
        if (Suppressed.Value || context is not AppDbContext) return;
        var user = http.HttpContext?.User;
        int? userId = int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        var userName = user?.Identity?.Name ?? "system";
        var ip = http.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var list = new List<(EntityEntry, AuditLog)>();

        foreach (var e in context.ChangeTracker.Entries())
        {
            if (Skipped.Contains(e.Entity.GetType()) || e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            var props = e.Properties.Where(p => (!p.Metadata.IsPrimaryKey() || e.State != EntityState.Added) && p.Metadata.ClrType != typeof(byte[])).ToList();
            List<object> changes = e.State switch
            {
                EntityState.Added => props.Where(p => p.CurrentValue is not null)
                    .Select(p => (object)new { f = p.Metadata.Name, n = Show(p.Metadata.Name, p.CurrentValue) }).ToList(),
                EntityState.Deleted => props.Select(p => (object)new { f = p.Metadata.Name, o = Show(p.Metadata.Name, p.OriginalValue) }).ToList(),
                _ => props.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                    .Select(p => (object)new { f = p.Metadata.Name, o = Show(p.Metadata.Name, p.OriginalValue), n = Show(p.Metadata.Name, p.CurrentValue) }).ToList()
            };
            if (e.State == EntityState.Modified)
            {
                var names = props.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).Select(p => p.Metadata.Name).ToList();
                if (names.Count == 0 || names.All(NoiseOnly.Contains)) continue;
            }
            list.Add((e, new AuditLog
            {
                At = DateTime.Now, UserId = userId, UserName = userName, Ip = ip,
                Action = e.State switch { EntityState.Added => "Create", EntityState.Deleted => "Delete", _ => "Update" },
                Entity = e.Metadata.ClrType.Name,
                Summary = Describe(e),
                Changes = JsonSerializer.Serialize(changes)
            }));
        }
        if (list.Count > 0) _pending.AddOrUpdate(context, list);
    }

    private AppDbContext? Flush(DbContext? context)
    {
        if (context is not AppDbContext db || !_pending.TryGetValue(context, out var list)) return null;
        _pending.Remove(context);
        foreach (var (entry, log) in list)
        {
            log.EntityId = string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties.Select(p => entry.Property(p.Name).CurrentValue));
            db.AuditLogs.Add(log);
        }
        return db;
    }

    private static string? Show(string name, object? value) => value switch
    {
        null => null,
        _ when Masked.Contains(name) => "***",
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("dd/MM/yyyy") : d.ToString("dd/MM/yyyy HH:mm"),
        decimal m => m.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
        string s when s.Length > 300 => s[..300] + "…",
        _ => value.ToString()
    };

    private static string? Describe(EntityEntry e)
    {
        foreach (var name in new[] { "Number", "Code", "UserName", "Name", "Title", "Permission" })
            if (e.Metadata.FindProperty(name) is not null && e.Property(name).CurrentValue is string s && s.Length > 0)
                return s.Length > 200 ? s[..200] : s;
        return null;
    }
}

/// <summary>Ghi các sự kiện không gắn với thay đổi dữ liệu: đăng nhập, xuất file, chạy báo cáo...</summary>
public class AuditService(AppDbContext db, IHttpContextAccessor http)
{
    public async Task LogAsync(string action, string? entity = null, string? entityId = null, string? summary = null, string? userName = null)
    {
        var user = http.HttpContext?.User;
        db.AuditLogs.Add(new AuditLog
        {
            At = DateTime.Now, Action = action, Entity = entity, EntityId = entityId,
            Summary = summary is { Length: > 500 } ? summary[..500] : summary,
            UserId = int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null,
            UserName = userName ?? user?.Identity?.Name,
            Ip = http.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync();
    }
}
