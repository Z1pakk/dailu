using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiCoach.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InsightHabits_Text : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "text",
                schema: "ai_coach",
                table: "insight_habits",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "text",
                schema: "ai_coach",
                table: "insight_habits");
        }
    }
}
