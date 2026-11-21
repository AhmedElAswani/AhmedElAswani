using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddM1DomainSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF (SELECT COUNT_BIG(*) FROM [dbo].[AspNetUsers]) <> 1
                   OR (SELECT COUNT_BIG(*) FROM [dbo].[AspNetUsers] WHERE [Role] = N'SystemAdmin') <> 1
                BEGIN
                    THROW 51000, 'M1 migration requires exactly one existing SystemAdmin user.', 1;
                END;
                """);

            migrationBuilder.Sql(
                """
                DECLARE @roleDefaultConstraint sysname;
                DECLARE @dropRoleDefaultSql nvarchar(max);

                SELECT @roleDefaultConstraint = [default_constraints].[name]
                FROM [sys].[default_constraints] AS [default_constraints]
                INNER JOIN [sys].[columns] AS [columns]
                    ON [columns].[object_id] = [default_constraints].[parent_object_id]
                    AND [columns].[column_id] = [default_constraints].[parent_column_id]
                WHERE [default_constraints].[parent_object_id] = OBJECT_ID(N'[dbo].[AspNetUsers]')
                    AND [columns].[name] = N'Role';

                IF @roleDefaultConstraint IS NOT NULL
                BEGIN
                    SET @dropRoleDefaultSql =
                        N'ALTER TABLE [dbo].[AspNetUsers] DROP CONSTRAINT '
                        + QUOTENAME(@roleDefaultConstraint);
                    EXEC sys.sp_executesql @dropRoleDefaultSql;
                END;

                EXEC sys.sp_executesql
                    N'ALTER TABLE [dbo].[AspNetUsers] ALTER COLUMN [Role] nvarchar(20) NOT NULL';
                """);

            migrationBuilder.AddColumn<int>(
                name: "CompanyId",
                table: "AspNetUsers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "AspNetUsers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AspNetUsers",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: true),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AuditLogs_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Representatives",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Representatives", x => x.UserId);
                    table.CheckConstraint("CK_Representatives_Role", "[Role] = N'Representative'");
                    table.ForeignKey(
                        name: "FK_Representatives_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Representatives_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id");
                });

            migrationBuilder.Sql(
                """
                DECLARE @now datetime2(7) = SYSUTCDATETIME();
                DECLARE @affectedRows int;

                EXEC sys.sp_executesql
                    N'UPDATE [dbo].[AspNetUsers]
                      SET [FullName] = N''Domadiuos Hany'',
                          [IsActive] = 1,
                          [CreatedAtUtc] = @updateNow,
                          [UpdatedAtUtc] = @updateNow
                      WHERE [Role] = N''SystemAdmin'';
                      SELECT @updatedRows = @@ROWCOUNT;',
                    N'@updateNow datetime2(7), @updatedRows int OUTPUT',
                    @updateNow = @now,
                    @updatedRows = @affectedRows OUTPUT;

                IF @affectedRows <> 1
                BEGIN
                    THROW 51001, 'M1 migration failed to backfill the existing SystemAdmin user.', 1;
                END;
                """);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FullName",
                table: "AspNetUsers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_CompanyId_Role_IsActive",
                table: "AspNetUsers",
                columns: new[] { "CompanyId", "Role", "IsActive" });

            migrationBuilder.AlterColumn<bool>(
                name: "IsActive",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_SystemAdminRole",
                table: "AspNetUsers",
                column: "Role",
                unique: true,
                filter: "[Role] = N'SystemAdmin'");

            migrationBuilder.Sql(
                """
                EXEC sys.sp_executesql
                    N'ALTER TABLE [dbo].[AspNetUsers]
                      ADD CONSTRAINT [CK_AspNetUsers_Role_AllowedValues]
                      CHECK ([Role] IN (N''SystemAdmin'', N''CompanyAdmin'', N''Representative''))';
                """);

            migrationBuilder.Sql(
                """
                EXEC sys.sp_executesql
                    N'ALTER TABLE [dbo].[AspNetUsers]
                      ADD CONSTRAINT [CK_AspNetUsers_Role_CompanyId]
                      CHECK (([Role] = N''SystemAdmin'' AND [CompanyId] IS NULL) OR ([Role] IN (N''CompanyAdmin'', N''Representative'') AND [CompanyId] IS NOT NULL))';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_ActorUserId",
                table: "AuditLogs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CompanyId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "CompanyId", "OccurredAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Representatives_CompanyId_EmployeeCode",
                table: "Representatives",
                columns: new[] { "CompanyId", "EmployeeCode" },
                unique: true,
                filter: "[EmployeeCode] IS NOT NULL");

            migrationBuilder.Sql(
                """
                EXEC sys.sp_executesql
                    N'ALTER TABLE [dbo].[AspNetUsers]
                      ADD CONSTRAINT [FK_AspNetUsers_Companies_CompanyId]
                      FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id])';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Companies_CompanyId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "Representatives");

            migrationBuilder.DropTable(
                name: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_CompanyId_Role_IsActive",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_SystemAdminRole",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Role_AllowedValues",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Role_CompanyId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "FullName",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Role",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);
        }
    }
}
