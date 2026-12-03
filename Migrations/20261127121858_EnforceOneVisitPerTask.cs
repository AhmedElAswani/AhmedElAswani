using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class EnforceOneVisitPerTask : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Visits_CompanyId_TaskId",
                table: "Visits");

            migrationBuilder.CreateIndex(
                name: "IX_Visits_CompanyId_TaskId",
                table: "Visits",
                columns: new[] { "CompanyId", "TaskId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Visits_CompanyId_TaskId",
                table: "Visits");

            migrationBuilder.CreateIndex(
                name: "IX_Visits_CompanyId_TaskId",
                table: "Visits",
                columns: new[] { "CompanyId", "TaskId" });
        }
    }
}
