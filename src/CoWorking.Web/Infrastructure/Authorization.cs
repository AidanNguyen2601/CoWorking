using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace CoWorking.Web.Infrastructure;

/// <summary>Yêu cầu một trong các quyền đã nêu: [Perm(P.InvoicesPay)].</summary>
public class PermAttribute(params string[] permissions) : AuthorizeAttribute(PermissionPolicyProvider.Prefix + string.Join('|', permissions));

public record PermissionRequirement(string[] Permissions) : IAuthorizationRequirement;

public class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public const string Prefix = "perm:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
        policyName.StartsWith(Prefix)
            ? new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName[Prefix.Length..].Split('|'))).Build()
            : await base.GetPolicyAsync(policyName);
}

public class PermissionHandler(CurrentUser me) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (me.HasAny(requirement.Permissions)) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public static class CookieValidation
{
    /// <summary>Mỗi request: người dùng phải còn hoạt động và security stamp chưa đổi (khóa, đổi mật khẩu, đổi quyền).</summary>
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var me = context.HttpContext.RequestServices.GetRequiredService<CurrentUser>();
        var stamp = context.Principal?.FindFirst(CurrentUser.StampClaim)?.Value;
        var ctx = int.TryParse(context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id)
            ? await me.LoadAsync(id) : null;
        if (ctx is null || !ctx.IsActive || ctx.SecurityStamp != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
