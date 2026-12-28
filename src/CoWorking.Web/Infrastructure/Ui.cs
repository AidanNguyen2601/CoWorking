using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoWorking.Web.Infrastructure;

public static class Ui
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    public static string Money(this decimal v) => v.ToString("N0", Vi) + " ₫";
    public static string D(this DateTime v) => v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    public static string Dt(this DateTime v) => v.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public static string Label(this Enum v) =>
        v.GetType().GetField(v.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? v.ToString();
    public static List<SelectListItem> Options<T>() where T : struct, Enum =>
        Enum.GetValues<T>().Select(e => new SelectListItem(e.Label(), e.ToString())).ToList();
}

public abstract class AppController : Controller
{
    protected IActionResult Done(string? error, string success, string action = "Index", object? route = null)
    {
        if (error is null) TempData["Ok"] = success; else TempData["Error"] = error;
        return RedirectToAction(action, route);
    }
}
