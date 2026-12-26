using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace E2EAnalytics.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TestBuilds",
                columns: table => new
                {
                    TeamCityBuildId = table.Column<long>(type: "bigint", nullable: false),
                    BuildConfigurationId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BuildNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BuildStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    BuildUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    TotalTests = table.Column<int>(type: "int", nullable: false),
                    PassedTests = table.Column<int>(type: "int", nullable: false),
                    FailedTests = table.Column<int>(type: "int", nullable: false),
                    IgnoredTests = table.Column<int>(type: "int", nullable: false),
                    MutedTests = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestBuilds", x => x.TeamCityBuildId);
                });

            migrationBuilder.CreateTable(
                name: "TestExecutions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeamCityTestOccurrenceId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TeamCityBuildId = table.Column<long>(type: "bigint", nullable: false),
                    TestName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestExecutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestExecutions_TestBuilds_TeamCityBuildId",
                        column: x => x.TeamCityBuildId,
                        principalTable: "TestBuilds",
                        principalColumn: "TeamCityBuildId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestBuilds_BuildConfigurationId",
                table: "TestBuilds",
                column: "BuildConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_TestBuilds_BuildStatus_FinishedAt",
                table: "TestBuilds",
                columns: new[] { "BuildStatus", "FinishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TestBuilds_FinishedAt",
                table: "TestBuilds",
                column: "FinishedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TestExecutions_Status_TeamCityBuildId",
                table: "TestExecutions",
                columns: new[] { "Status", "TeamCityBuildId" });

            migrationBuilder.CreateIndex(
                name: "IX_TestExecutions_TeamCityBuildId_TeamCityTestOccurrenceId",
                table: "TestExecutions",
                columns: new[] { "TeamCityBuildId", "TeamCityTestOccurrenceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TestExecutions");

            migrationBuilder.DropTable(
                name: "TestBuilds");
        }
    }
}
