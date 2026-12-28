using CoWorking.Web.Services;

namespace CoWorking.Tests;

/// <summary>Bộ lọc T-SQL của báo cáo động — lớp phòng thủ đầu tiên trước user CSDL chỉ đọc + Row-Level Security.</summary>
public class DatasetValidationTests
{
    [Theory]
    [InlineData("SELECT * FROM Customers")]
    [InlineData("  select Id from Buildings  ")]
    [InlineData("WITH x AS (SELECT Id FROM Buildings) SELECT * FROM x")]
    [InlineData(";WITH x AS (SELECT 1 AS n) SELECT n FROM x;")]
    [InlineData("SELECT N'DELETE trong chuỗi' AS [UPDATE trong tên], 1 AS n")]
    [InlineData("SELECT 1 AS n -- DELETE trong chú thích")]
    [InlineData("SELECT 1 /* DROP TABLE x */ AS n")]
    [InlineData("SELECT \"Exec\" FROM (SELECT 1 AS \"Exec\") t")]
    [InlineData("SELECT k.Status, COUNT(*) FROM Contracts k GROUP BY k.Status")]
    public void Validate_AllowsSingleReadOnlySelect(string sql) => Assert.Null(DatasetRunner.Validate(sql));

    [Theory]
    [InlineData("")]
    [InlineData("DELETE FROM Contracts")]
    [InlineData("UPDATE Invoices SET Total = 0")]
    [InlineData("SELECT 1; DELETE FROM Contracts")]
    [InlineData("SELECT 1\nDELETE FROM Contracts")]
    [InlineData("SELECT * INTO dbo.Copy FROM Customers")]
    [InlineData("SELECT 1 EXEC('DROP TABLE Contracts')")]
    [InlineData("SELECT 1 EXECUTE sp_who")]
    [InlineData("SELECT 1 REVERT")]
    [InlineData("SELECT * FROM OPENROWSET('SQLNCLI','x','select 1')")]
    [InlineData("SELECT 1 WAITFOR DELAY '00:01'")]
    [InlineData("SELECT 1 FROM sys.objects; SHUTDOWN")]
    [InlineData("TRUNCATE TABLE Payments")]
    [InlineData("SELECT dbo.fn_x()")]
    [InlineData("SELECT 1 /* */ MERGE Invoices USING x ON 1=1 WHEN MATCHED THEN DELETE;")]
    public void Validate_RejectsWritesExecAndTricks(string sql) => Assert.NotNull(DatasetRunner.Validate(sql));

    [Fact]
    public void Validate_RejectsTooLong() => Assert.NotNull(DatasetRunner.Validate("SELECT 1 AS n " + new string(' ', 20001)));

    [Fact]
    public void ParseParams_ReadsNameLabelTypeDefault()
    {
        var ps = DatasetRunner.ParseParams("FromDate|Từ ngày|date|month_start\n@Top|Số dòng|INT|10\nNote");
        Assert.Collection(ps,
            p => Assert.Equal(new DatasetParam("FromDate", "Từ ngày", "date", "month_start"), p),
            p => Assert.Equal(new DatasetParam("Top", "Số dòng", "int", "10"), p),
            p => Assert.Equal(new DatasetParam("Note", "Note", "text", null), p));
    }

    [Fact]
    public void ParseParams_SkipsInvalidNamesDuplicatesAndBuiltIns()
    {
        var ps = DatasetRunner.ParseParams("1bad|x\nA;DROP|x\nYear|Năm|int\nyear|Trùng|int\nToday|x|date\nScopeBuildingIds|x\nKind|Loại|weird");
        Assert.Equal(["Year", "Kind"], ps.Select(p => p.Name));
        Assert.Equal("text", ps[1].Type); // kiểu lạ → text
    }

    [Fact]
    public void ResolveDefault_DateTokens()
    {
        var today = DateTime.Today;
        string R(string d) => DatasetRunner.ResolveDefault(new DatasetParam("D", "D", "date", d))!;
        Assert.Equal(today.ToString("yyyy-MM-dd"), R("today"));
        Assert.Equal(today.AddDays(-30).ToString("yyyy-MM-dd"), R("today-30"));
        Assert.Equal(today.AddDays(7).ToString("yyyy-MM-dd"), R("today+7"));
        Assert.Equal(new DateTime(today.Year, today.Month, 1).ToString("yyyy-MM-dd"), R("month_start"));
        Assert.Equal(new DateTime(today.Year, 1, 1).ToString("yyyy-MM-dd"), R("year_start"));
        Assert.Equal("2026-01-15", R("2026-01-15"));
        Assert.Equal("abc", DatasetRunner.ResolveDefault(new DatasetParam("T", "T", "text", "abc")));
    }
}
