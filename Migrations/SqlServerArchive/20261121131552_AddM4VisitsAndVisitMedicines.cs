using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddM4VisitsAndVisitMedicines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Visits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    TaskId = table.Column<int>(type: "int", nullable: false),
                    RepresentativeId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CustomerLatitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    CustomerLongitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CheckInLatitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    CheckInLongitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    CheckInAccuracyMeters = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AbandonedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AbandonedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    AbandonReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Visits", x => x.Id);
                    table.UniqueConstraint("AK_Visits_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_Visits_State", "([Status] = N'InProgress' AND [CompletedAtUtc] IS NULL AND [AbandonedAtUtc] IS NULL AND [AbandonedByUserId] IS NULL AND [AbandonReason] IS NULL) OR ([Status] = N'Completed' AND [CompletedAtUtc] IS NOT NULL AND [AbandonedAtUtc] IS NULL AND [AbandonedByUserId] IS NULL AND [AbandonReason] IS NULL) OR ([Status] = N'Abandoned' AND [CompletedAtUtc] IS NULL AND [AbandonedAtUtc] IS NOT NULL AND [AbandonedByUserId] IS NOT NULL AND [AbandonReason] IS NOT NULL AND LEN(LTRIM(RTRIM([AbandonReason]))) > 0)");
                    table.CheckConstraint("CK_Visits_Status", "[Status] IN (N'InProgress', N'Completed', N'Abandoned')");
                    table.ForeignKey(
                        name: "FK_Visits_AspNetUsers_AbandonedByUserId",
                        column: x => x.AbandonedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Visits_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Visits_Customers_CompanyId_CustomerId",
                        columns: x => new { x.CompanyId, x.CustomerId },
                        principalTable: "Customers",
                        principalColumns: new[] { "CompanyId", "Id" });
                    table.ForeignKey(
                        name: "FK_Visits_Representatives_RepresentativeId",
                        column: x => x.RepresentativeId,
                        principalTable: "Representatives",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Visits_Tasks_CompanyId_TaskId",
                        columns: x => new { x.CompanyId, x.TaskId },
                        principalTable: "Tasks",
                        principalColumns: new[] { "CompanyId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "VisitMedicines",
                columns: table => new
                {
                    VisitId = table.Column<int>(type: "int", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    MedicineName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Strength = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DosageForm = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitMedicines", x => new { x.VisitId, x.MedicineId });
                    table.ForeignKey(
                        name: "FK_VisitMedicines_Medicines_CompanyId_MedicineId",
                        columns: x => new { x.CompanyId, x.MedicineId },
                        principalTable: "Medicines",
                        principalColumns: new[] { "CompanyId", "Id" });
                    table.ForeignKey(
                        name: "FK_VisitMedicines_Visits_CompanyId_VisitId",
                        columns: x => new { x.CompanyId, x.VisitId },
                        principalTable: "Visits",
                        principalColumns: new[] { "CompanyId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_VisitMedicines_CompanyId_MedicineId",
                table: "VisitMedicines",
                columns: new[] { "CompanyId", "MedicineId" });

            migrationBuilder.CreateIndex(
                name: "IX_VisitMedicines_CompanyId_VisitId",
                table: "VisitMedicines",
                columns: new[] { "CompanyId", "VisitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Visits_AbandonedByUserId",
                table: "Visits",
                column: "AbandonedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Visits_CompanyId_CustomerId",
                table: "Visits",
                columns: new[] { "CompanyId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Visits_CompanyId_TaskId",
                table: "Visits",
                columns: new[] { "CompanyId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_Visits_RepresentativeId",
                table: "Visits",
                column: "RepresentativeId");

            migrationBuilder.CreateIndex(
                name: "IX_Visits_RepresentativeId_InProgress",
                table: "Visits",
                column: "RepresentativeId",
                unique: true,
                filter: "[Status] = N'InProgress'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VisitMedicines");

            migrationBuilder.DropTable(
                name: "Visits");
        }
    }
}
