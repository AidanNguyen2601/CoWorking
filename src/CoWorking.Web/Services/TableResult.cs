using System.Globalization;
using System.Text;
using CoWorking.Web.Models;

namespace CoWorking.Web.Services;

/// <summary>Kết quả dạng bảng dùng chung cho báo cáo chuẩn, báo cáo động và widget.</summary>
public class TableResult
{
    public string Title { get; set; } = "";
    public List<string> Columns { get; } = [];
    /// <summary>Định dạng từng cột: money, int, num, pct, date, text.</summary>
    public List<string?> Formats { get; } = [];
    public List<object?[]> Rows { get; } = [];
    public bool Truncated { get; set; }
    public string? Error { get; set; }
    public ChartSpec? Chart { get; set; }
    /// <summary>Dòng tổng cuối bảng (tùy chọn).</summary>
    public object?[]? Totals { get; set; }

    public TableResult Col(string name, string? format = null) { Columns.Add(name); Formats.Add(format); return this; }
    public void Add(params object?[] row) => Rows.Add(row);
    public int IndexOf(string? name) => name is null ? -1 : Columns.FindIndex(c => string.Equals(c, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public string ToCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', Columns.Select(Esc)));
        foreach (var r in Rows) sb.AppendLine(string.Join(',', r.Select(v => Esc(Raw(v)))));
        if (Totals is not null) sb.AppendLine(string.Join(',', Totals.Select(v => Esc(Raw(v)))));
        return sb.ToString();
    }

    private static string Raw(object? v) => v switch
    {
        null or DBNull => "",
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd") : d.ToString("yyyy-MM-dd HH:mm"),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? ""
    };

    /// <summary>Chống CSV/formula injection khi mở bằng Excel.</summary>
    private static string Esc(string s)
    {
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0]) && !decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out _)) s = "'" + s;
        return s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    /// <summary>Dữ liệu cho biểu đồ: nhãn + các chuỗi số, cắt tối đa <paramref name="max"/> điểm.</summary>
    public object? ChartData(int max = 40)
    {
        if (Chart is null || Chart.Type == ChartType.None) return null;
        var li = IndexOf(Chart.Label);
        var vis = Chart.Values.Select(IndexOf).Where(i => i >= 0).ToList();
        if (li < 0 || vis.Count == 0) return null;
        var rows = Rows.Take(max).ToList();
        return new
        {
            type = Chart.Type.ToString().ToLowerInvariant(),
            money = vis.All(i => Formats[i] == "money"),
            pct = vis.All(i => Formats[i] == "pct"),
            labels = rows.Select(r => Ui(r[li])).ToList(),
            series = vis.Select(i => new
            {
                name = Columns[i],
                values = rows.Select(r => ToDouble(r[i])).ToList()
            }).ToList()
        };
    }

    private static string Ui(object? v) => v switch
    {
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("dd/MM/yyyy") : d.ToString("dd/MM HH:mm"),
        Enum e => Infrastructure.Ui.Label(e),
        _ => Infrastructure.Ui.Cell(v)
    };

    private static double? ToDouble(object? v) => v switch
    {
        null or DBNull => null,
        IConvertible c when v is not string && v is not DateTime && v is not bool => c.ToDouble(CultureInfo.InvariantCulture),
        string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) => d,
        _ => null
    };
}

public record ChartSpec(ChartType Type, string Label, string[] Values);
