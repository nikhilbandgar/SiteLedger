using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteClientContactPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientContactPhone",
                table: "sites",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClientContactPhone",
                table: "sites");
        }
    }
}
