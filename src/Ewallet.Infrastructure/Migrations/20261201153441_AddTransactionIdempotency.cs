using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ewallet.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TransactionIdempotensiRequest",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Key = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompleteAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionIdempotensiRequest", x => new { x.UserId, x.Key });
                });

            migrationBuilder.CreateIndex(
                name: "IX_TransactionIdempotensiRequest_CreatedAtUtc",
                schema: "dbo",
                table: "TransactionIdempotensiRequest",
                column: "CreatedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransactionIdempotensiRequest",
                schema: "dbo");
        }
    }
}
