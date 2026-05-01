using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VelocityCredit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdjustDisputeResolutionLength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phase 04 §27.3 — raise the Dispute.Resolution free-text cap from
            // 500 to 512 to match the spec.
            migrationBuilder.AlterColumn<string>(
                name: "Resolution",
                table: "Disputes",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Resolution",
                table: "Disputes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(512)",
                oldMaxLength: 512,
                oldNullable: true);
        }
    }
}
