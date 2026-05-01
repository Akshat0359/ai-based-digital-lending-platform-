using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VelocityCredit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRazorpayDocumentIdToDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RazorpayDocumentId",
                table: "Documents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_RazorpayDocumentId",
                table: "Documents",
                column: "RazorpayDocumentId",
                unique: true,
                filter: "[RazorpayDocumentId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Documents_RazorpayDocumentId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "RazorpayDocumentId",
                table: "Documents");
        }
    }
}
