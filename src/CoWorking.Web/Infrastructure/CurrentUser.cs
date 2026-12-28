using System.Collections.Concurrent;
using System.Security.Claims;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Infrastructure;

/// <summary>Ảnh chụp quyền + vùng dữ liệu + giao diện của một người dùng, lưu cache ngắn hạn.</summary>
public record UserContext(int Id, string UserName, string FullName, bool IsActive, string SecurityStamp,
    HashSet<string> Permissions, bool AllBuildings, int[] BuildingIds, int[] GroupIds, UiSettings Ui, string Language);

/// <summary>Cache trong bộ nhớ (một máy chủ). Gọi <see cref="Clear"/> khi đổi quyền/nhóm/cài đặt.</summary>
public class UserContextCache
{
    private readonly ConcurrentDictionary<int, (UserContext Ctx, DateTime At)> _users = new();
    private UiSettings? _defaultUi;
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(60);

    public UserContext? Get(int id) =>
        _users.TryGetValue(id, out var e) && DateTime.UtcNow - e.At < Ttl ? e.Ctx : null;
    public void Set(UserContext ctx) => _users[ctx.Id] = (ctx, DateTime.UtcNow);
    public void Remove(int id) => _users.TryRemove(id, out _);
    public void Clear() { _users.Clear(); _defaultUi = null; }
    public UiSettings? DefaultUi { get => _defaultUi; set => _defaultUi = value; }
}

public class CurrentUser(IHttpContextAccessor http, AppDbContext db, UserContextCache cache)
{
    public const string StampClaim = "stamp";
    private UserContext? _ctx;
    private bool _loaded;

    public int? Id => int.TryParse(http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public bool IsAuthenticated => Context is not null;
    public UserContext? Context
    {
        get
        {
            if (!_loaded) { _ctx = Id is int id ? LoadAsync(id).GetAwaiter().GetResult() : null; _loaded = true; }
            return _ctx;
        }
    }

    public string UserName => Context?.UserName ?? "";
    public string FullName => Context?.FullName ?? "";
    public bool AllBuildings => Context?.AllBuildings ?? false;
    public int[] BuildingIds => Context?.BuildingIds ?? [];
    public UiSettings Ui => Context?.Ui ?? DefaultUiAsync().GetAwaiter().GetResult();

    public bool Has(string permission) => Context?.Permissions.Contains(permission) == true;
    public bool HasAny(params string[] permissions) => permissions.Any(Has);
    public bool CanAccessBuilding(int? buildingId) =>
        AllBuildings || (buildingId is int b && BuildingIds.Contains(b));

    public async Task<UserContext?> LoadAsync(int id)
    {
        if (cache.Get(id) is { } hit) return hit;
        var u = await db.Users.AsNoTracking()
            .Include(x => x.Groups).ThenInclude(g => g.Group!).ThenInclude(g => g.Permissions)
            .Include(x => x.Permissions).Include(x => x.Buildings)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return null;
        var perms = u.Groups.SelectMany(g => g.Group!.Permissions.Select(p => p.Permission)).ToHashSet();
        foreach (var p in u.Permissions)
            if (p.IsGranted) perms.Add(p.Permission); else perms.Remove(p.Permission);
        var ui = u.UiSettings is null ? await DefaultUiAsync() : UiSettings.Parse(u.UiSettings);
        var ctx = new UserContext(u.Id, u.UserName, u.FullName, u.IsActive, u.SecurityStamp, perms, u.AllBuildings,
            u.Buildings.Select(b => b.BuildingId).ToArray(), u.Groups.Select(g => g.GroupId).ToArray(), ui, u.Language);
        cache.Set(ctx);
        return ctx;
    }

    public async Task<UiSettings> DefaultUiAsync()
    {
        if (cache.DefaultUi is { } d) return d;
        var json = await db.Settings.AsNoTracking().Where(s => s.Key == SettingKeys.DefaultUi).Select(s => s.Value).FirstOrDefaultAsync();
        return cache.DefaultUi = UiSettings.Parse(json);
    }
}

public static class SettingKeys
{
    public const string DefaultUi = "ui.default";
    public const string DemoLoaded = "demo.loaded";
}
