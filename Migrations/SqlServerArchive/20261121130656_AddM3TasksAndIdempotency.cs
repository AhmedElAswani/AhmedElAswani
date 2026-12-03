using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddM3TasksAndIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_CompanyId",
                table: "Customers");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Medicines_CompanyId_Id",
                table: "Medicines",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Customers_CompanyId_Id",
                table: "Customers",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.CreateTable(
                name: "IdempotencyKeys",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ResultEntityId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyKeys", x => x.Id);
                    table.CheckConstraint("CK_IdempotencyKeys_Expiration", "[ExpiresAtUtc] > [CreatedAtUtc]");
                    table.CheckConstraint("CK_IdempotencyKeys_Operation", "[Operation] IN (N'TaskCreate', N'VisitStart', N'ReportSubmit')");
                    table.ForeignKey(
                        name: "FK_IdempotencyKeys_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Tasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    RepresentativeId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    ScheduledDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledByUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tasks", x => x.Id);
                    table.UniqueConstraint("AK_Tasks_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_Tasks_CancellationFields", "([Status] = N'Scheduled' AND [CancelledAtUtc] IS NULL AND [CancelledByUserId] IS NULL AND [CancelReason] IS NULL) OR ([Status] = N'Cancelled' AND [CancelledAtUtc] IS NOT NULL AND [CancelledByUserId] IS NOT NULL AND [CancelReason] IS NOT NULL AND LEN(LTRIM(RTRIM([CancelReason]))) > 0)");
                    table.CheckConstraint("CK_Tasks_Status", "[Status] IN (N'Scheduled', N'Cancelled')");
                    table.ForeignKey(
                        name: "FK_Tasks_AspNetUsers_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tasks_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tasks_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tasks_Customers_CompanyId_CustomerId",
                        columns: x => new { x.CompanyId, x.CustomerId },
                        principalTable: "Customers",
                        principalColumns: new[] { "CompanyId", "Id" });
                    table.ForeignKey(
                        name: "FK_Tasks_Representatives_RepresentativeId",
                        column: x => x.RepresentativeId,
                        principalTable: "Representatives",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "TaskMedicines",
                columns: table => new
                {
                    TaskId = table.Column<int>(type: "int", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskMedicines", x => new { x.TaskId, x.MedicineId });
                    table.ForeignKey(
                        name: "FK_TaskMedicines_Medicines_CompanyId_MedicineId",
                        columns: x => new { x.CompanyId, x.MedicineId },
                        principalTable: "Medicines",
                        principalColumns: new[] { "CompanyId", "Id" });
                    table.ForeignKey(
                        name: "FK_TaskMedicines_Tasks_CompanyId_TaskId",
                        columns: x => new { x.CompanyId, x.TaskId },
                        principalTable: "Tasks",
                        principalColumns: new[] { "CompanyId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_ExpiresAtUtc",
                table: "IdempotencyKeys",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_UserId_Operation_IdempotencyKey",
                table: "IdempotencyKeys",
                columns: new[] { "UserId", "Operation", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskMedicines_CompanyId_MedicineId",
                table: "TaskMedicines",
                columns: new[] { "CompanyId", "MedicineId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskMedicines_CompanyId_TaskId",
                table: "TaskMedicines",
                columns: new[] { "CompanyId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CancelledByUserId",
                table: "Tasks",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId_CustomerId",
                table: "Tasks",
                columns: new[] { "CompanyId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId_RepresentativeId_ScheduledDate",
                table: "Tasks",
                columns: new[] { "CompanyId", "RepresentativeId", "ScheduledDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId_ScheduledDate_Status",
                table: "Tasks",
                columns: new[] { "CompanyId", "ScheduledDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CreatedByUserId",
                table: "Tasks",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_RepresentativeId",
                table: "Tasks",
                column: "RepresentativeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IdempotencyKeys");

            migrationBuilder.DropTable(
                name: "TaskMedicines");

            migrationBuilder.DropTable(
                name: "Tasks");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Medicines_CompanyId_Id",
                table: "Medicines");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Customers_CompanyId_Id",
                table: "Customers");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CompanyId",
                table: "Customers",
                column: "CompanyId");
        }
    }
}
