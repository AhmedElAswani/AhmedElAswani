using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddM5VisitReportsAndEvaluations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Evaluations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    VisitId = table.Column<int>(type: "int", nullable: false),
                    EvaluatorUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Score = table.Column<byte>(type: "tinyint", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Evaluations", x => x.Id);
                    table.CheckConstraint("CK_Evaluations_Score", "[Score] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Evaluations_AspNetUsers_EvaluatorUserId",
                        column: x => x.EvaluatorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Evaluations_Visits_CompanyId_VisitId",
                        columns: x => new { x.CompanyId, x.VisitId },
                        principalTable: "Visits",
                        principalColumns: new[] { "CompanyId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "VisitReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    VisitId = table.Column<int>(type: "int", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    NextStep = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SubmittedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewComment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitReports", x => x.Id);
                    table.CheckConstraint("CK_VisitReports_ReviewMetadata", "([Status] = N'PendingReview' AND [ReviewedByUserId] IS NULL AND [ReviewedAtUtc] IS NULL AND [ReviewComment] IS NULL) OR ([Status] IN (N'Approved', N'RevisionRequested') AND [ReviewedByUserId] IS NOT NULL AND [ReviewedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_VisitReports_Status", "[Status] IN (N'PendingReview', N'Approved', N'RevisionRequested')");
                    table.CheckConstraint("CK_VisitReports_Summary", "LEN(LTRIM(RTRIM([Summary]))) > 0");
                    table.CheckConstraint("CK_VisitReports_VersionNumber", "[VersionNumber] > 0");
                    table.ForeignKey(
                        name: "FK_VisitReports_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReports_AspNetUsers_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReports_Visits_CompanyId_VisitId",
                        columns: x => new { x.CompanyId, x.VisitId },
                        principalTable: "Visits",
                        principalColumns: new[] { "CompanyId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_CompanyId_VisitId",
                table: "Evaluations",
                columns: new[] { "CompanyId", "VisitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_EvaluatorUserId",
                table: "Evaluations",
                column: "EvaluatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReports_CompanyId_VisitId_Approved",
                table: "VisitReports",
                columns: new[] { "CompanyId", "VisitId" },
                unique: true,
                filter: "[Status] = N'Approved'");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReports_CompanyId_VisitId_PendingReview",
                table: "VisitReports",
                columns: new[] { "CompanyId", "VisitId" },
                unique: true,
                filter: "[Status] = N'PendingReview'");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReports_CompanyId_VisitId_VersionNumber",
                table: "VisitReports",
                columns: new[] { "CompanyId", "VisitId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VisitReports_ReviewedByUserId",
                table: "VisitReports",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReports_SubmittedByUserId",
                table: "VisitReports",
                column: "SubmittedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Evaluations");

            migrationBuilder.DropTable(
                name: "VisitReports");
        }
    }
}
