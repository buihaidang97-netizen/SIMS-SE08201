using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIMS.SimsDB.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingUserStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_Status",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_Status",
                table: "users",
                sql: "[Status] IN (N'Active', N'Inactive', N'Pending', N'Rejected')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_Status",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_Status",
                table: "users",
                sql: "[Status] IN (N'Active', N'Inactive', N'Rejected')");
        }
    }
}
