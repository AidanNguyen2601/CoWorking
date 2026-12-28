using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoWorking.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PermissionsReportsAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bookings_SpaceId",
                table: "Bookings");

            // Người dùng hiện có giữ phạm vi như cũ: mọi tòa nhà.
            migrationBuilder.AddColumn<bool>(
                name: "AllBuildings",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FailedLogins",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "Users",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: false,
                defaultValue: "vi");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastLoginAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockoutEnd",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecurityStamp",
                table: "Users",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UiSettings",
                table: "Users",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "Tickets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "ServiceUsages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "Payments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "Invoices",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "Contracts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Entity = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    EntityId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Changes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Ip = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Datasets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Sql = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Parameters = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Datasets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Groups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "UserBuildings",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBuildings", x => new { x.UserId, x.BuildingId });
                    table.ForeignKey(
                        name: "FK_UserBuildings_Buildings_BuildingId",
                        column: x => x.BuildingId,
                        principalTable: "Buildings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserBuildings_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPermissions",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IsGranted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermissions", x => new { x.UserId, x.Permission });
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DynamicReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DatasetId = table.Column<int>(type: "int", nullable: false),
                    Chart = table.Column<int>(type: "int", nullable: false),
                    LabelColumn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValueColumns = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    GroupIds = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DynamicReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DynamicReports_Datasets_DatasetId",
                        column: x => x.DatasetId,
                        principalTable: "Datasets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Widgets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Width = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    DatasetId = table.Column<int>(type: "int", nullable: true),
                    Chart = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    LabelColumn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValueColumns = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Widgets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Widgets_Datasets_DatasetId",
                        column: x => x.DatasetId,
                        principalTable: "Datasets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Widgets_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupPermissions",
                columns: table => new
                {
                    GroupId = table.Column<int>(type: "int", nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupPermissions", x => new { x.GroupId, x.Permission });
                    table.ForeignKey(
                        name: "FK_GroupPermissions_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserGroups",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    GroupId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserGroups", x => new { x.UserId, x.GroupId });
                    table.ForeignKey(
                        name: "FK_UserGroups_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserGroups_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_BuildingId",
                table: "Tickets",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceUsages_BuildingId",
                table: "ServiceUsages",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BuildingId",
                table: "Invoices",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Period",
                table: "Invoices",
                column: "Period");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_BuildingId",
                table: "Contracts",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_SpaceId_Start",
                table: "Bookings",
                columns: new[] { "SpaceId", "Start" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_At",
                table: "AuditLogs",
                column: "At");

            migrationBuilder.CreateIndex(
                name: "IX_DynamicReports_DatasetId",
                table: "DynamicReports",
                column: "DatasetId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_Name",
                table: "Groups",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserBuildings_BuildingId",
                table: "UserBuildings",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_GroupId",
                table: "UserGroups",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Widgets_DatasetId",
                table: "Widgets",
                column: "DatasetId");

            migrationBuilder.CreateIndex(
                name: "IX_Widgets_UserId",
                table: "Widgets",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Contracts_Buildings_BuildingId",
                table: "Contracts",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Buildings_BuildingId",
                table: "Invoices",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceUsages_Buildings_BuildingId",
                table: "ServiceUsages",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Buildings_BuildingId",
                table: "Tickets",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ── Chuyển dữ liệu cũ ──
            migrationBuilder.Sql("UPDATE Users SET SecurityStamp = REPLACE(CONVERT(nvarchar(36), NEWID()), '-', '')");

            // Nhóm quyền mặc định + chuyển 4 vai trò cũ (cột Role) sang nhóm.
            static string Q(string s) => "N'" + s.Replace("'", "''") + "'";
            foreach (var (name, description, legacyRole, perms) in Models.P.DefaultGroups)
            {
                migrationBuilder.Sql($"INSERT INTO Groups (Name, Description) VALUES ({Q(name)}, {Q(description)})");
                migrationBuilder.Sql($"INSERT INTO GroupPermissions (GroupId, Permission) SELECT g.Id, p.value FROM Groups g CROSS JOIN (VALUES {string.Join(",", perms.Select(p => $"({Q(p)})"))}) p(value) WHERE g.Name = {Q(name)}");
                migrationBuilder.Sql($"INSERT INTO UserGroups (UserId, GroupId) SELECT u.Id, g.Id FROM Users u JOIN Groups g ON g.Name = {Q(name)} WHERE u.Role = {Q(legacyRole)}");
            }

            // Gắn tòa nhà cho dữ liệu cũ để phân vùng dữ liệu.
            migrationBuilder.Sql("""
                UPDATE c SET BuildingId = (SELECT TOP 1 s.BuildingId FROM ContractLines l JOIN Spaces s ON s.Id = l.SpaceId WHERE l.ContractId = c.Id ORDER BY l.Id)
                FROM Contracts c WHERE c.BuildingId IS NULL;

                UPDATE i SET BuildingId = COALESCE(
                    (SELECT TOP 1 k.BuildingId FROM InvoiceLines l JOIN Contracts k ON k.Id = l.ContractId WHERE l.InvoiceId = i.Id),
                    (SELECT TOP 1 s.BuildingId FROM Bookings b JOIN Spaces s ON s.Id = b.SpaceId WHERE b.InvoiceId = i.Id))
                FROM Invoices i WHERE i.BuildingId IS NULL;

                -- Hệ thống chỉ có một tòa nhà: mọi dữ liệu còn trống thuộc tòa đó.
                IF (SELECT COUNT(*) FROM Buildings) = 1
                BEGIN
                    DECLARE @b int = (SELECT TOP 1 Id FROM Buildings);
                    UPDATE Contracts SET BuildingId = @b WHERE BuildingId IS NULL;
                    UPDATE Invoices SET BuildingId = @b WHERE BuildingId IS NULL;
                    UPDATE ServiceUsages SET BuildingId = @b WHERE BuildingId IS NULL;
                    UPDATE Tickets SET BuildingId = @b WHERE BuildingId IS NULL;
                END
                """);

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contracts_Buildings_BuildingId",
                table: "Contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Buildings_BuildingId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceUsages_Buildings_BuildingId",
                table: "ServiceUsages");

            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Buildings_BuildingId",
                table: "Tickets");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "DynamicReports");

            migrationBuilder.DropTable(
                name: "GroupPermissions");

            migrationBuilder.DropTable(
                name: "Settings");

            migrationBuilder.DropTable(
                name: "UserBuildings");

            migrationBuilder.DropTable(
                name: "UserGroups");

            migrationBuilder.DropTable(
                name: "UserPermissions");

            migrationBuilder.DropTable(
                name: "Widgets");

            migrationBuilder.DropTable(
                name: "Groups");

            migrationBuilder.DropTable(
                name: "Datasets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_BuildingId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_ServiceUsages_BuildingId",
                table: "ServiceUsages");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_BuildingId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_Period",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_BuildingId",
                table: "Contracts");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_SpaceId_Start",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "AllBuildings",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "FailedLogins",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LastLoginAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SecurityStamp",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "UiSettings",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "ServiceUsages");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "Contracts");

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_SpaceId",
                table: "Bookings",
                column: "SpaceId");
        }
    }
}
