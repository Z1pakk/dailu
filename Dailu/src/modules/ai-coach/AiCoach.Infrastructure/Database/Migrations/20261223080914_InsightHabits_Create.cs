using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiCoach.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InsightHabits_Create : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "insight_habits",
                schema: "ai_coach",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insight_id = table.Column<Guid>(type: "uuid", nullable: false),
                    habit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    planned = table.Column<int>(type: "integer", nullable: false),
                    done = table.Column<int>(type: "integer", nullable: false),
                    done_before = table.Column<int>(type: "integer", nullable: false),
                    best_day = table.Column<int>(type: "integer", nullable: true),
                    logged_days = table.Column<int[]>(type: "integer[]", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_modified_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_insight_habits", x => x.id);
                    table.ForeignKey(
                        name: "fk_insight_habits_insights_insight_id",
                        column: x => x.insight_id,
                        principalSchema: "ai_coach",
                        principalTable: "insights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_insight_habits_created_at_utc",
                schema: "ai_coach",
                table: "insight_habits",
                column: "created_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_insight_habits_insight_id_habit_id",
                schema: "ai_coach",
                table: "insight_habits",
                columns: new[] { "insight_id", "habit_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_insight_habits_is_deleted",
                schema: "ai_coach",
                table: "insight_habits",
                column: "is_deleted",
                filter: "\"is_deleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "insight_habits",
                schema: "ai_coach");
        }
    }
}
