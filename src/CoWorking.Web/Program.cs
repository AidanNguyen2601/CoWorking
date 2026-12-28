using System.Globalization;
using System.Threading.RateLimiting;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

// Binding số/ngày theo chuẩn của input HTML; hiển thị theo ngôn ngữ dùng helper trong Infrastructure/Ui.cs.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IStringLocalizerFactory, DictLocalizerFactory>();
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<DeadlockFilter>();
}).AddDataAnnotationsLocalization();
// Không mã hóa chữ có dấu thành &#x...; (vẫn mã hóa < > & " ' để chống XSS) — trang nhẹ và dễ đọc hơn.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AuditInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) => o
    .UseSqlServer(builder.Configuration.GetConnectionString("Default"))
    .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
builder.Services.AddSingleton<UserContextCache>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<ContractService>();
builder.Services.AddScoped<BillingService>();
builder.Services.AddScoped<DatasetRunner>();
builder.Services.AddScoped<StandardReports>();
builder.Services.AddScoped<WidgetService>();
builder.Services.AddScoped<DemoData>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Events.OnValidatePrincipal = CookieValidation.ValidateAsync;
});
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Chống dò mật khẩu: mỗi IP tối đa 10 lần đăng nhập/phút (kèm khóa tài khoản sau 5 lần sai).
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});
if (builder.Configuration["KeysPath"] is { Length: > 0 } keys)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keys));

var app = builder.Build();

// SQL Server trong Docker cần một lúc mới sẵn sàng. Mỗi lần thử dùng scope (DbContext) mới.
for (var attempt = 1; ; attempt++)
{
    try
    {
        using var scope = app.Services.CreateScope();
        await Seed.RunAsync(scope.ServiceProvider, app.Configuration, app.Logger);
        break;
    }
    catch (Exception ex) when (attempt < 12)
    {
        app.Logger.LogWarning("Chưa khởi tạo được CSDL (lần {Attempt}): {Message}", attempt, ex.Message);
        await Task.Delay(TimeSpan.FromSeconds(5));
    }
}

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Home/Error");
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseUserLanguage();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
