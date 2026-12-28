using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoWorking.Web.Models;

/// <summary>Cấu hình giao diện: hệ thống có một bản mặc định, mỗi người dùng có thể ghi đè.</summary>
public partial class UiSettings
{
    public static readonly string[] MenuPositions = ["left", "right", "top", "bottom"];
    public static readonly string[] Themes = ["light", "dark", "auto"];
    public static readonly string[] FontSizes = ["sm", "md", "lg"];
    public static readonly string[] Densities = ["comfortable", "compact"];
    public static readonly (string Key, string Css)[] Fonts =
    [
        ("system", "system-ui, -apple-system, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"),
        ("segoe", "'Segoe UI', Tahoma, sans-serif"),
        ("roboto", "Roboto, 'Segoe UI', Arial, sans-serif"),
        ("arial", "Arial, Helvetica, sans-serif"),
        ("tahoma", "Tahoma, Verdana, sans-serif"),
        ("times", "'Times New Roman', Times, serif"),
        ("mono", "'Cascadia Code', Consolas, 'Courier New', monospace"),
    ];
    public static readonly string[] Swatches = ["#2563eb", "#0f766e", "#7c3aed", "#c2410c", "#be123c", "#15803d", "#334155"];

    public string MenuPosition { get; set; } = "left";
    public string Theme { get; set; } = "light";
    public string PrimaryColor { get; set; } = "#2563eb";
    public string Font { get; set; } = "system";
    public string FontSize { get; set; } = "md";
    public string Density { get; set; } = "comfortable";
    public int PageSize { get; set; } = 20;

    public string FontCss => Fonts.FirstOrDefault(f => f.Key == Font).Css ?? Fonts[0].Css;

    /// <summary>"r, g, b" của màu chủ đạo — cho biến --bs-primary-rgb.</summary>
    public string PrimaryRgb => string.Join(", ", Rgb(PrimaryColor));

    /// <summary>Màu chủ đạo đậm hơn (hover/active).</summary>
    public string PrimaryDark => Shade(PrimaryColor, 0.82);

    private static int[] Rgb(string hex) => HexColor().IsMatch(hex)
        ? [Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16)]
        : [37, 99, 235];

    private static string Shade(string hex, double f) =>
        "#" + string.Concat(Rgb(hex).Select(c => ((int)Math.Round(c * f)).ToString("x2")));

    /// <summary>Đưa mọi giá trị về tập hợp lệ (chống chèn CSS qua màu/font).</summary>
    public UiSettings Normalize()
    {
        if (!MenuPositions.Contains(MenuPosition)) MenuPosition = "left";
        if (!Themes.Contains(Theme)) Theme = "light";
        if (!FontSizes.Contains(FontSize)) FontSize = "md";
        if (!Densities.Contains(Density)) Density = "comfortable";
        if (Fonts.All(f => f.Key != Font)) Font = "system";
        if (!HexColor().IsMatch(PrimaryColor ?? "")) PrimaryColor = "#2563eb";
        if (PageSize is not (20 or 50 or 100)) PageSize = 20;
        return this;
    }

    public string ToJson() => JsonSerializer.Serialize(this);

    public static UiSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new UiSettings();
        try { return (JsonSerializer.Deserialize<UiSettings>(json) ?? new UiSettings()).Normalize(); }
        catch (JsonException) { return new UiSettings(); }
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")] private static partial Regex HexColor();
}
