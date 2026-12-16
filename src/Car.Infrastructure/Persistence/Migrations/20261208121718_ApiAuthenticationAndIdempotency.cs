using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Car.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApiAuthenticationAndIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                table: "CarUsers",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CarCreateIdempotency",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarCreateIdempotency", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarCreateIdempotency_CorrectiveActions_CarId",
                        column: x => x.CarId,
                        principalTable: "CorrectiveActions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CarCreateIdempotency_CarId",
                table: "CarCreateIdempotency",
                column: "CarId");

            migrationBuilder.CreateIndex(
                name: "IX_CarCreateIdempotency_UserId_Key",
                table: "CarCreateIdempotency",
                columns: new[] { "UserId", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CarCreateIdempotency");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "CarUsers");
        }
    }
}
