using System.Globalization;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;

namespace CoWorking.Tests;

public class UiSettingsTests
{
    [Fact]
    public void Normalize_ReplacesInvalidValuesWithDefaults()
    {
        var s = new UiSettings { MenuPosition = "evil", Theme = "x", FontSize = "xxl", Density = "?", Font = "comic", PageSize = 7 }.Normalize();
        Assert.Equal(("left", "light", "md", "comfortable", "system", 20), (s.MenuPosition, s.Theme, s.FontSize, s.Density, s.Font, s.PageSize));
    }

    [Theory]
    [InlineData("red;}body{display:none")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("url(x)")]
    public void Normalize_BlocksCssInjectionThroughColor(string color) =>
        Assert.Equal("#2563eb", new UiSettings { PrimaryColor = color }.Normalize().PrimaryColor);

    [Fact]
    public void Normalize_KeepsValidValues()
    {
        var s = new UiSettings { MenuPosition = "bottom", Theme = "dark", PrimaryColor = "#15803d", Font = "roboto", FontSize = "lg", Density = "compact", PageSize = 100 }.Normalize();
        Assert.Equal(("bottom", "dark", "#15803d", "roboto", "lg", "compact", 100), (s.MenuPosition, s.Theme, s.PrimaryColor, s.Font, s.FontSize, s.Density, s.PageSize));
    }

    [Fact]
    public void Parse_BadJsonFallsBackToDefaults()
    {
        Assert.Equal("left", UiSettings.Parse("{not json").MenuPosition);
        Assert.Equal("left", UiSettings.Parse(null).MenuPosition);
        Assert.Equal("top", UiSettings.Parse("{\"MenuPosition\":\"top\"}").MenuPosition);
    }

    [Fact]
    public void PrimaryShades()
    {
        var s = new UiSettings { PrimaryColor = "#ff0000" };
        Assert.Equal("255, 0, 0", s.PrimaryRgb);
        Assert.Equal("#d10000", s.PrimaryDark);
    }
}

public class TableResultTests
{
    [Fact]
    public void ToCsv_EscapesCommasQuotesAndNewLines()
    {
        var t = new TableResult().Col("Tên").Col("Ghi chú");
        t.Add("Công ty A, B", "Nói \"xin chào\"\nxuống dòng");
        var lines = t.ToCsv().Split(Environment.NewLine);
        Assert.Equal("Tên,Ghi chú", lines[0]);
        Assert.StartsWith("\"Công ty A, B\",\"Nói \"\"xin chào\"\"", lines[1]);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")")]
    [InlineData("+cmd")]
    [InlineData("@SUM(A1)")]
    [InlineData("-2+3")]
    public void ToCsv_NeutralisesFormulaInjection(string value)
    {
        var t = new TableResult().Col("x");
        t.Add(value);
        Assert.StartsWith("'", t.ToCsv().Split(Environment.NewLine)[1].TrimStart('"'));
    }

    [Fact]
    public void ToCsv_NumbersAndDatesAreInvariant()
    {
        var t = new TableResult().Col("n").Col("d");
        t.Add(-1234.5m, new DateTime(2026, 12, 28));
        Assert.Equal("-1234.5,2026-12-28", t.ToCsv().Split(Environment.NewLine)[1]);
    }

    [Fact]
    public void ChartData_UsesNamedColumnsAndCapsRows()
    {
        var t = new TableResult().Col("Tháng").Col("Phải thu", "money").Col("Đã thu", "money");
        for (var i = 0; i < 50; i++) t.Add($"M{i}", (decimal)i, (decimal)i / 2);
        t.Chart = new ChartSpec(ChartType.Bar, "Tháng", ["Phải thu", "Đã thu", "Không có cột này"]);
        using var d = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(t.ChartData(40)));
        Assert.Equal(40, d.RootElement.GetProperty("labels").GetArrayLength());
        Assert.True(d.RootElement.GetProperty("money").GetBoolean());
        Assert.Equal(2, d.RootElement.GetProperty("series").GetArrayLength()); // bỏ qua cột không tồn tại
        Assert.Equal("bar", d.RootElement.GetProperty("type").GetString());
    }
}

public class LangTests
{
    private static T WithCulture<T>(string culture, Func<T> f)
    {
        var old = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try { return f(); } finally { CultureInfo.CurrentUICulture = old; }
    }

    [Fact]
    public void T_ReturnsVietnameseByDefaultAndEnglishWhenSelected()
    {
        Assert.Equal("Hóa đơn", WithCulture("vi-VN", () => Lang.T("Hóa đơn")));
        Assert.Equal("Invoices", WithCulture("en-US", () => Lang.T("Hóa đơn")));
    }

    [Fact]
    public void T_FormatsArgumentsAndFallsBackWhenMissing()
    {
        Assert.Equal("Generated 3 invoices for period 12/2026.", WithCulture("en-US", () => Lang.T("Đã lập {0} hóa đơn cho kỳ {1}.", 3, "12/2026")));
        Assert.Equal("Chuỗi chưa dịch", WithCulture("en-US", () => Lang.T("Chuỗi chưa dịch")));
    }

    [Fact]
    public void Money_FollowsLanguage()
    {
        Assert.Equal("1.800.000 ₫", WithCulture("vi-VN", () => 1_800_000m.Money()));
        Assert.Equal("1,800,000 ₫", WithCulture("en-US", () => 1_800_000m.Money()));
    }
}

/// <summary>Bảo đảm mọi nhãn cố định (menu, quyền, báo cáo, widget, enum) đều có bản tiếng Anh — thêm nhãn mới mà quên dịch sẽ đỏ.</summary>
public class TranslationCoverageTests
{
    private static IEnumerable<string> FixedLabels()
    {
        foreach (var g in Menu.Groups) { yield return g.Text; foreach (var i in g.Items) yield return i.Text; }
        foreach (var f in P.Features) { yield return f.Name; foreach (var a in f.Actions) yield return a.Action; }
        foreach (var g in P.DefaultGroups) { yield return g.Name; yield return g.Description; }
        foreach (var r in StandardReports.Catalog) { yield return r.Name; yield return r.Description; yield return r.Group; }
        foreach (var s in WidgetService.Sources) yield return s.Title;
        foreach (var e in typeof(Entity).Assembly.GetTypes().Where(t => t.IsEnum && t.Namespace == "CoWorking.Web.Models"))
            foreach (var f in e.GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.GetCustomAttribute<DisplayAttribute>()?.Name is { } n) yield return n;
        foreach (var t in typeof(Entity).Assembly.GetTypes().Where(t => t.Namespace == "CoWorking.Web.Models"))
            foreach (var p in t.GetProperties())
                if (p.GetCustomAttribute<DisplayAttribute>()?.Name is { } n) yield return n;
    }

    [Fact]
    public void AllFixedLabelsHaveEnglish()
    {
        var missing = FixedLabels().Distinct().Where(l => !Translations.En.ContainsKey(l)).ToList();
        Assert.True(missing.Count == 0, "Thiếu bản dịch: " + string.Join(" | ", missing));
    }

    [Fact]
    public void TranslationsAreNotEmpty() =>
        Assert.DoesNotContain(Translations.En, kv => string.IsNullOrWhiteSpace(kv.Value));
}

public class PermissionTests
{
    [Fact]
    public void PermissionCodesAreUniqueAndWellFormed()
    {
        Assert.Equal(P.All.Length, P.All.Distinct().Count());
        Assert.All(P.All, p => Assert.Matches(@"^[A-Z][A-Za-z]+\.[A-Z][A-Za-z]+$", p));
    }

    [Fact]
    public void DefaultGroups_AdminHasEverything_OthersAreSubsetsWithoutAdministration()
    {
        Assert.Equal(P.All.OrderBy(x => x), P.DefaultGroups[0].Perms.OrderBy(x => x));
        foreach (var g in P.DefaultGroups.Skip(1))
        {
            Assert.All(g.Perms, p => Assert.Contains(p, P.All));
            Assert.DoesNotContain(g.Perms, p => p.StartsWith("Admin."));
            Assert.DoesNotContain(P.ReportsDesign, g.Perms); // viết T-SQL chỉ dành cho quản trị
        }
    }

    [Fact]
    public void EveryMenuItemPermissionExists() =>
        Assert.All(Menu.Groups.SelectMany(g => g.Items).SelectMany(i => i.Permissions), p => Assert.Contains(p, P.All));
}
