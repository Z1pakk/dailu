using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HabitUser.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class IntegrationSyncLog_KeepHistoryAndActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_integration_sync_logs_integration_configs_integration_confi",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.AlterColumn<Guid>(
                name: "integration_config_id",
                schema: "habit_users",
                table: "integration_sync_logs",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "activities",
                schema: "habit_users",
                table: "integration_sync_logs",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid>(
                name: "habit_user_id",
                schema: "habit_users",
                table: "integration_sync_logs",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty);

            migrationBuilder.AddColumn<string>(
                name: "provider",
                schema: "habit_users",
                table: "integration_sync_logs",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            // Existing logs get their owner and provider from the config they still point to.
            migrationBuilder.Sql(
                """
                UPDATE habit_users.integration_sync_logs AS l
                SET habit_user_id = c.habit_user_id, provider = c.provider
                FROM habit_users.integration_configs AS c
                WHERE c.id = l.integration_config_id;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_integration_sync_logs_habit_user_id_provider_started_at_utc",
                schema: "habit_users",
                table: "integration_sync_logs",
                columns: new[] { "habit_user_id", "provider", "started_at_utc" },
                descending: new[] { false, false, true });

            migrationBuilder.AddForeignKey(
                name: "fk_integration_sync_logs_habit_users_habit_user_id",
                schema: "habit_users",
                table: "integration_sync_logs",
                column: "habit_user_id",
                principalSchema: "habit_users",
                principalTable: "habit_users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_integration_sync_logs_integration_configs_integration_confi",
                schema: "habit_users",
                table: "integration_sync_logs",
                column: "integration_config_id",
                principalSchema: "habit_users",
                principalTable: "integration_configs",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_integration_sync_logs_habit_users_habit_user_id",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.DropForeignKey(
                name: "fk_integration_sync_logs_integration_configs_integration_confi",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.DropIndex(
                name: "ix_integration_sync_logs_habit_user_id_provider_started_at_utc",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.DropColumn(
                name: "activities",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.DropColumn(
                name: "habit_user_id",
                schema: "habit_users",
                table: "integration_sync_logs");

            migrationBuilder.DropColumn(
                name: "provider",
                schema: "habit_users",
                table: "integration_sync_logs");

            // Logs of disconnected integrations can't exist in the old schema.
            migrationBuilder.Sql(
                "DELETE FROM habit_users.integration_sync_logs WHERE integration_config_id IS NULL;");

            migrationBuilder.AlterColumn<Guid>(
                name: "integration_config_id",
                schema: "habit_users",
                table: "integration_sync_logs",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_integration_sync_logs_integration_configs_integration_confi",
                schema: "habit_users",
                table: "integration_sync_logs",
                column: "integration_config_id",
                principalSchema: "habit_users",
                principalTable: "integration_configs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
