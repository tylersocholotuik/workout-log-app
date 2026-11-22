using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkoutLogAPI.Migrations
{
    /// <inheritdoc />
    public partial class CreateExerciseSettingsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "show_one_rep_max",
                table: "workout_exercises",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Backfill pre-existing rows: ShowOneRepMax may only be true for Reps-type
            // exercises, so default new/existing non-Reps rows to false explicitly rather
            // than relying on the column default above.
            migrationBuilder.Sql(
                """
                UPDATE workout_exercises we
                SET show_one_rep_max = true
                FROM exercises e
                WHERE we.exercise_id = e.id
                  AND e.exercise_type = 'reps';
                """);

            migrationBuilder.CreateTable(
                name: "exercise_settings",
                columns: table => new
                {
                    exercise_id = table.Column<int>(type: "integer", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    weight_unit = table.Column<string>(type: "text", nullable: true),
                    distance_unit = table.Column<string>(type: "text", nullable: true),
                    effort_type = table.Column<string>(type: "text", nullable: true),
                    show_one_rep_max = table.Column<bool>(type: "boolean", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_settings", x => new { x.exercise_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_exercise_settings_exercises_exercise_id",
                        column: x => x.exercise_id,
                        principalTable: "exercises",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exercise_settings_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_settings_user_id",
                table: "exercise_settings",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exercise_settings");

            migrationBuilder.DropColumn(
                name: "show_one_rep_max",
                table: "workout_exercises");
        }
    }
}
