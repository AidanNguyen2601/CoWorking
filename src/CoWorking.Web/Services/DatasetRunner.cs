using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.Data.SqlClient;

namespace CoWorking.Web.Services;

public record DatasetParam(string Name, string Label, string Type, string? Default);

/// <summary>
/// Chạy dataset T-SQL an toàn:
/// 1) chỉ một câu SELECT/WITH, chặn từ khóa ghi/thực thi;
/// 2) chạy dưới user CSDL chỉ đọc <see cref="ReaderUser"/> (db_datareader, bị chặn cột mật khẩu) với WITH NO REVERT;
/// 3) kết nối riêng không pooling, giao dịch luôn rollback, giới hạn thời gian và số dòng.
/// </summary>
public partial class DatasetRunner(IConfiguration config, CurrentUser me)
{
    public const string ReaderUser = "coworking_report";
    public static readonly string[] ParamTypes = ["text", "int", "decimal", "date"];
    public static readonly string[] BuiltIns = ["Today", "UserId", "ScopeBuildingIds"];

    /// <summary>Tạo user chỉ đọc cho báo cáo động (gọi khi khởi động, idempotent).</summary>
    public const string EnsureReaderSql = $"""
        IF DATABASE_PRINCIPAL_ID('{ReaderUser}') IS NULL CREATE USER [{ReaderUser}] WITHOUT LOGIN;
        IF IS_ROLEMEMBER('db_datareader', '{ReaderUser}') = 0 ALTER ROLE db_datareader ADD MEMBER [{ReaderUser}];
        DENY SELECT ON dbo.Users (PasswordHash, SecurityStamp) TO [{ReaderUser}];
        DENY SELECT ON dbo.__EFMigrationsHistory TO [{ReaderUser}];
        DENY SELECT ON dbo.Settings TO [{ReaderUser}];
        """;

    public static List<DatasetParam> ParseParams(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('|').Select(x => x.Trim()).ToArray())
            .Where(p => p.Length > 0 && ParamName().IsMatch(p[0]))
            .Select(p => new DatasetParam(p[0].TrimStart('@'), p.ElementAtOrDefault(1) is { Length: > 0 } l ? l : p[0].TrimStart('@'),
                ParamTypes.Contains(p.ElementAtOrDefault(2)?.ToLowerInvariant()) ? p[2].ToLowerInvariant() : "text",
                p.ElementAtOrDefault(3)))
            .DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Where(p => !BuiltIns.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Trả về thông báo lỗi nếu câu lệnh không được phép, null nếu hợp lệ.</summary>
    public static string? Validate(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql)) return "Câu lệnh trống.";
        if (sql.Length > 20000) return "Câu lệnh quá dài (tối đa 20.000 ký tự).";
        var code = Strip(sql).Trim().TrimStart(';').Trim().TrimEnd(';').Trim();
        if (code.Contains(';')) return "Chỉ được một câu lệnh (không dùng dấu ; giữa câu).";
        if (!StartsSelect().IsMatch(code)) return "Câu lệnh phải bắt đầu bằng SELECT hoặc WITH.";
        if (Forbidden().Match(code) is { Success: true } m) return Lang.T("Không được dùng từ khóa: {0}", m.Value.ToUpperInvariant());
        if (SelectInto().IsMatch(code)) return "Không được dùng SELECT ... INTO.";
        return null;
    }

    /// <summary>Bỏ chú thích, chuỗi, tên trong [] và "" để kiểm tra từ khóa không bị đánh lừa.</summary>
    private static string Strip(string sql)
    {
        var s = BlockComment().Replace(sql, " ");
        s = LineComment().Replace(s, " ");
        s = StringLiteral().Replace(s, "''");
        s = Bracketed().Replace(s, "[x]");
        return Quoted().Replace(s, "\"x\"");
    }

    public async Task<TableResult> RunAsync(ReportDataset ds, IDictionary<string, string?> values, int maxRows = 5000)
    {
        var result = new TableResult { Title = ds.Name };
        if (Validate(ds.Sql) is { } invalid) { result.Error = Lang.T(invalid); return result; }

        var csb = new SqlConnectionStringBuilder(config.GetConnectionString("Default"))
        {
            Pooling = false, ApplicationName = "CoWorking-DynamicReport", CommandTimeout = 30
        };
        try
        {
            await using var conn = new SqlConnection(csb.ConnectionString);
            await conn.OpenAsync();
            // Vùng dữ liệu của người xem cho Row-Level Security (Data/ScopeSecurity.cs): chỉ đọc, câu T-SQL không đổi được.
            await using (var scope = new SqlCommand(
                $"EXEC sys.sp_set_session_context @key = N'{Data.ScopeSecurity.ContextKey}', @value = @scope, @read_only = 1;", conn))
            {
                scope.Parameters.Add(new SqlParameter("@scope", SqlDbType.NVarChar, 4000) { Value = me.AllBuildings ? "*" : me.ScopeCsv() });
                await scope.ExecuteNonQueryAsync();
            }
            // WITH NO REVERT chỉ hợp lệ trong lệnh ad-hoc (không tham số) → lệnh riêng.
            await using (var guard = new SqlCommand($"SET LOCK_TIMEOUT 10000; EXECUTE AS USER = '{ReaderUser}' WITH NO REVERT;", conn))
                await guard.ExecuteNonQueryAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            await using var cmd = new SqlCommand(ds.Sql, conn, tx) { CommandTimeout = 30 };
            foreach (var p in ParseParams(ds.Parameters))
            {
                values.TryGetValue(p.Name, out var raw);
                cmd.Parameters.Add(Build(p, string.IsNullOrWhiteSpace(raw) ? ResolveDefault(p) : raw));
            }
            cmd.Parameters.Add(new SqlParameter("@Today", SqlDbType.Date) { Value = DateTime.Today });
            cmd.Parameters.Add(new SqlParameter("@UserId", SqlDbType.Int) { Value = (object?)me.Id ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@ScopeBuildingIds", SqlDbType.NVarChar, 4000) { Value = (object?)me.ScopeCsv() ?? DBNull.Value });

            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var t = reader.GetFieldType(i);
                    result.Col(string.IsNullOrEmpty(reader.GetName(i)) ? Lang.T("Cột {0}", i + 1) : reader.GetName(i),
                        t == typeof(DateTime) ? "date" : t == typeof(int) || t == typeof(long) || t == typeof(short) ? "int" :
                        t == typeof(decimal) || t == typeof(double) ? "num" : null);
                }
                while (await reader.ReadAsync())
                {
                    if (result.Rows.Count >= maxRows) { result.Truncated = true; break; }
                    var row = new object?[reader.FieldCount];
                    reader.GetValues(row!);
                    for (var i = 0; i < row.Length; i++) if (row[i] is DBNull) row[i] = null;
                    result.Rows.Add(row);
                }
            }
            await tx.RollbackAsync();
        }
        catch (SqlException ex)
        {
            result.Error = ex.Message;
        }
        catch (FormatException ex)
        {
            result.Error = ex.Message;
        }
        return result;
    }

    public static string? ResolveDefault(DatasetParam p)
    {
        var d = p.Default?.Trim().ToLowerInvariant();
        if (p.Type != "date" || string.IsNullOrEmpty(d)) return p.Default;
        var today = DateTime.Today;
        DateTime? v = d switch
        {
            "today" => today,
            "month_start" => new DateTime(today.Year, today.Month, 1),
            "year_start" => new DateTime(today.Year, 1, 1),
            _ when d.StartsWith("today-") && int.TryParse(d[6..], out var n) => today.AddDays(-n),
            _ when d.StartsWith("today+") && int.TryParse(d[6..], out var n) => today.AddDays(n),
            _ => null
        };
        return v?.ToString("yyyy-MM-dd") ?? p.Default;
    }

    private static SqlParameter Build(DatasetParam p, string? raw)
    {
        var inv = CultureInfo.InvariantCulture;
        object value = string.IsNullOrWhiteSpace(raw) ? DBNull.Value : p.Type switch
        {
            "int" => int.Parse(raw, inv),
            "decimal" => decimal.Parse(raw, inv),
            "date" => DateTime.ParseExact(raw, "yyyy-MM-dd", inv),
            _ => raw.Length > 4000 ? raw[..4000] : raw
        };
        return p.Type switch
        {
            "int" => new SqlParameter("@" + p.Name, SqlDbType.Int) { Value = value },
            "decimal" => new SqlParameter("@" + p.Name, SqlDbType.Decimal) { Value = value, Precision = 18, Scale = 4 },
            "date" => new SqlParameter("@" + p.Name, SqlDbType.Date) { Value = value },
            _ => new SqlParameter("@" + p.Name, SqlDbType.NVarChar, 4000) { Value = value }
        };
    }

    [GeneratedRegex(@"^@?[A-Za-z_][A-Za-z0-9_]{0,49}$")] private static partial Regex ParamName();
    [GeneratedRegex(@"^\(*\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase)] private static partial Regex StartsSelect();
    [GeneratedRegex(@"\b(INSERT|UPDATE|DELETE|MERGE|DROP|ALTER|CREATE|TRUNCATE|EXEC|EXECUTE|GRANT|REVOKE|DENY|REVERT|SETUSER|BACKUP|RESTORE|SHUTDOWN|KILL|DBCC|OPENROWSET|OPENQUERY|OPENDATASOURCE|OPENXML|BULK|WAITFOR|USE|RECONFIGURE|xp_\w*|sp_\w*|fn_\w*)\b", RegexOptions.IgnoreCase)] private static partial Regex Forbidden();
    [GeneratedRegex(@"\bINTO\b", RegexOptions.IgnoreCase)] private static partial Regex SelectInto();
    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)] private static partial Regex BlockComment();
    [GeneratedRegex(@"--[^\r\n]*")] private static partial Regex LineComment();
    [GeneratedRegex(@"N?'(?:[^']|'')*'")] private static partial Regex StringLiteral();
    [GeneratedRegex(@"\[[^\]]*\]")] private static partial Regex Bracketed();
    [GeneratedRegex("\"[^\"]*\"")] private static partial Regex Quoted();
}
