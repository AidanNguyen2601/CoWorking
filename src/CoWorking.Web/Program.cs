using System.Globalization;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Binding số/ngày theo chuẩn của input HTML; hiển thị kiểu Việt Nam dùng helper trong Infrastructure/Ui.cs.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<DeadlockFilter>();
});
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<ContractService>();
builder.Services.AddScoped<BillingService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
});
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
if (builder.Configuration["KeysPath"] is { Length: > 0 } keys)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keys));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // SQL Server trong Docker cần một lúc mới sẵn sàng.
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await Seed.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Configuration, app.Logger);
            break;
        }
        catch (Exception ex) when (attempt < 12)
        {
            app.Logger.LogWarning("Chưa kết nối được CSDL (lần {Attempt}): {Message}", attempt, ex.Message);
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }
}

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Home/Error");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
