using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIMS.SimsDB.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "attendance_edits",
                columns: table => new
                {
                    EditId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassSessionId = table.Column<int>(type: "int", nullable: false),
                    ClassId = table.Column<int>(type: "int", nullable: false),
                    EditorId = table.Column<int>(type: "int", nullable: false),
                    EditedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ChangedCount = table.Column<int>(type: "int", nullable: false),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attendance_edits", x => x.EditId);
                    table.CheckConstraint("CK_attendance_edits_ChangedCount", "[ChangedCount] > 0");
                    table.ForeignKey(
                        name: "FK_attendance_edits_class_sessions_ClassSessionId",
                        column: x => x.ClassSessionId,
                        principalTable: "class_sessions",
                        principalColumn: "SessionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attendance_edits_classrooms_ClassId",
                        column: x => x.ClassId,
                        principalTable: "classrooms",
                        principalColumn: "ClassId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attendance_edits_users_EditorId",
                        column: x => x.EditorId,
                        principalTable: "users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_edits_ClassId",
                table: "attendance_edits",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_edits_ClassSessionId",
                table: "attendance_edits",
                column: "ClassSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_edits_EditedAt",
                table: "attendance_edits",
                column: "EditedAt");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_edits_EditorId",
                table: "attendance_edits",
                column: "EditorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendance_edits");
        }
    }
}
