using CoWorking.Web.Services;

namespace CoWorking.Web.Data;

/// <summary>
/// Row-Level Security cho báo cáo động: khi câu T-SQL chạy dưới user chỉ đọc <see cref="DatasetRunner.ReaderUser"/>,
/// SQL Server tự lọc mọi bảng có tòa nhà theo vùng dữ liệu của người xem (SESSION_CONTEXT 'cw_scope', chỉ đọc).
/// Ứng dụng (user khác) không bị ảnh hưởng. Người viết dataset quên điều kiện vùng dữ liệu cũng không lộ dữ liệu.
/// </summary>
public static class ScopeSecurity
{
    public const string ContextKey = "cw_scope";

    /// <summary>Gỡ chính sách trước khi migrate (SCHEMABINDING chặn ALTER bảng).</summary>
    public const string DropSql = """
        IF OBJECT_ID(N'rls.ScopePolicy') IS NOT NULL DROP SECURITY POLICY rls.ScopePolicy;
        DROP FUNCTION IF EXISTS rls.fn_Building;
        DROP FUNCTION IF EXISTS rls.fn_Space;
        DROP FUNCTION IF EXISTS rls.fn_Contract;
        DROP FUNCTION IF EXISTS rls.fn_Invoice;
        DROP FUNCTION IF EXISTS rls.fn_AllOnly;
        """;

    public const string CreateSchemaSql = "IF SCHEMA_ID(N'rls') IS NULL EXEC(N'CREATE SCHEMA rls');";

    private const string Restricted = $"USER_NAME() = N'{DatasetRunner.ReaderUser}'";
    private const string Scope = $"CAST(SESSION_CONTEXT(N'{ContextKey}') AS nvarchar(4000))";
    private const string InScope = $"(@b IN (SELECT CAST(value AS int) FROM STRING_SPLIT({Scope}, N',')))";

    /// <summary>Mỗi hàm là một lệnh riêng (CREATE FUNCTION phải đứng đầu batch).</summary>
    public static readonly string[] CreateSql =
    [
        $"""
        CREATE FUNCTION rls.fn_Building(@b int) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS ok WHERE NOT ({Restricted}) OR {Scope} = N'*' OR {InScope};
        """,
        $"""
        CREATE FUNCTION rls.fn_Space(@SpaceId int) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS ok WHERE NOT ({Restricted}) OR {Scope} = N'*'
                OR EXISTS (SELECT 1 FROM dbo.Spaces s WHERE s.Id = @SpaceId
                           AND s.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT({Scope}, N',')));
        """,
        $"""
        CREATE FUNCTION rls.fn_Contract(@ContractId int) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS ok WHERE NOT ({Restricted}) OR {Scope} = N'*'
                OR EXISTS (SELECT 1 FROM dbo.Contracts c WHERE c.Id = @ContractId
                           AND c.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT({Scope}, N',')));
        """,
        $"""
        CREATE FUNCTION rls.fn_Invoice(@InvoiceId int) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS ok WHERE NOT ({Restricted}) OR {Scope} = N'*'
                OR EXISTS (SELECT 1 FROM dbo.Invoices i WHERE i.Id = @InvoiceId
                           AND i.BuildingId IN (SELECT CAST(value AS int) FROM STRING_SPLIT({Scope}, N',')));
        """,
        // Nhật ký thao tác chứa dữ liệu mọi tòa nhà: chỉ người xem mọi tòa nhà mới đọc được qua báo cáo động.
        $"""
        CREATE FUNCTION rls.fn_AllOnly(@x bigint) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS ok WHERE NOT ({Restricted}) OR {Scope} = N'*';
        """,
        """
        CREATE SECURITY POLICY rls.ScopePolicy
            ADD FILTER PREDICATE rls.fn_Building(Id) ON dbo.Buildings,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.Spaces,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.Contracts,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.Invoices,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.ServiceUsages,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.Tickets,
            ADD FILTER PREDICATE rls.fn_Space(SpaceId) ON dbo.Bookings,
            ADD FILTER PREDICATE rls.fn_Contract(ContractId) ON dbo.ContractLines,
            ADD FILTER PREDICATE rls.fn_Invoice(InvoiceId) ON dbo.InvoiceLines,
            ADD FILTER PREDICATE rls.fn_Invoice(InvoiceId) ON dbo.Payments,
            ADD FILTER PREDICATE rls.fn_AllOnly(Id) ON dbo.AuditLogs,
            ADD FILTER PREDICATE rls.fn_Building(BuildingId) ON dbo.UserBuildings
        WITH (STATE = ON, SCHEMABINDING = ON);
        """,
    ];
}
