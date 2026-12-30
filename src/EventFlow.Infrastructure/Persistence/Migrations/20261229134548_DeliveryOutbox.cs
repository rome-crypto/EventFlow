using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_deliveries_Id_TenantId",
                table: "deliveries",
                columns: new[] { "Id", "TenantId" });

            migrationBuilder.CreateTable(
                name: "delivery_outbox",
                columns: table => new
                {
                    DeliveryId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_delivery_outbox", x => x.DeliveryId);
                    table.ForeignKey(
                        name: "FK_delivery_outbox_deliveries_DeliveryId_TenantId",
                        columns: x => new { x.DeliveryId, x.TenantId },
                        principalTable: "deliveries",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO delivery_outbox ("DeliveryId", "TenantId", "CreatedAt")
                SELECT "Id", "TenantId", "CreatedAt"
                FROM deliveries
                WHERE "Status" = 'Pending';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_delivery_outbox_CreatedAt_DeliveryId",
                table: "delivery_outbox",
                columns: new[] { "CreatedAt", "DeliveryId" },
                filter: "\"PublishedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_delivery_outbox_DeliveryId_TenantId",
                table: "delivery_outbox",
                columns: new[] { "DeliveryId", "TenantId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "delivery_outbox");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_deliveries_Id_TenantId",
                table: "deliveries");
        }
    }
}
