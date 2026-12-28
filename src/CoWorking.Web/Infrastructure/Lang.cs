using System.Globalization;
using Microsoft.Extensions.Localization;

namespace CoWorking.Web.Infrastructure;

/// <summary>
/// Song ngữ Việt/Anh. Khóa là chuỗi tiếng Việt; bản tiếng Anh nằm trong <see cref="Translations"/>.
/// Chỉ đổi UICulture — Culture giữ Invariant để binding số/ngày từ form HTML ổn định.
/// </summary>
public static class Lang
{
    public static readonly string[] Supported = ["vi", "en"];
    public const string Cookie = "lang";

    public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";
    public static string Current => IsEnglish ? "en" : "vi";

    public static string T(string vi) =>
        IsEnglish && Translations.En.TryGetValue(vi, out var en) ? en : vi;

    public static string T(string vi, params object?[] args) => string.Format(CultureInfo.InvariantCulture, T(vi), args);

    public static CultureInfo UiCulture(string? lang) => CultureInfo.GetCultureInfo(lang == "en" ? "en-US" : "vi-VN");
}

/// <summary>Đưa nhãn [Display]/thông báo kiểm tra qua cùng từ điển.</summary>
public class DictLocalizerFactory : IStringLocalizerFactory
{
    private static readonly DictLocalizer Instance = new();
    public IStringLocalizer Create(Type resourceSource) => Instance;
    public IStringLocalizer Create(string baseName, string location) => Instance;

    private sealed class DictLocalizer : IStringLocalizer
    {
        public LocalizedString this[string name] => new(name, Lang.T(name));
        public LocalizedString this[string name, params object[] arguments] => new(name, Lang.T(name, arguments));
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
            Translations.En.Select(kv => new LocalizedString(kv.Key, Lang.IsEnglish ? kv.Value : kv.Key));
    }
}

public static class LanguageMiddleware
{
    /// <summary>Ngôn ngữ: theo người dùng đăng nhập, nếu chưa đăng nhập thì theo cookie.</summary>
    public static IApplicationBuilder UseUserLanguage(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
    {
        string? lang = null;
        if (ctx.User.Identity?.IsAuthenticated == true)
            lang = ctx.RequestServices.GetRequiredService<CurrentUser>().Context?.Language;
        lang ??= ctx.Request.Cookies[Lang.Cookie];
        CultureInfo.CurrentUICulture = Lang.UiCulture(lang);
        await next();
    });
}
