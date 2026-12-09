using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRestaurant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RestaurantTables",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestaurantTables", x => x.Id);
                    table.CheckConstraint("CK_RestaurantTables_Capacity", "[Capacity] BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_RestaurantTables_Name", "LEN(LTRIM([Name])) >= 1");
                });

            migrationBuilder.CreateTable(
                name: "RestaurantBookings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Reference = table.Column<string>(type: "char(12)", unicode: false, fixedLength: true, maxLength: 12, nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    RestaurantTableId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    PartySize = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestaurantBookings", x => x.Id);
                    table.CheckConstraint("CK_RestaurantBookings_Cancellation", "([Status] = N'Cancelled' AND [CancelledAtUtc] IS NOT NULL) OR ([Status] <> N'Cancelled' AND [CancelledAtUtc] IS NULL)");
                    table.CheckConstraint("CK_RestaurantBookings_PartySize", "[PartySize] BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_RestaurantBookings_StartTime", "[StartTime] BETWEEN '12:00' AND '21:00' AND DATEPART(MINUTE, [StartTime]) % 30 = 0 AND DATEPART(SECOND, [StartTime]) = 0 AND DATEPART(NANOSECOND, [StartTime]) = 0");
                    table.ForeignKey(
                        name: "FK_RestaurantBookings_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RestaurantBookings_RestaurantTables_RestaurantTableId",
                        column: x => x.RestaurantTableId,
                        principalTable: "RestaurantTables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RestaurantTables",
                columns: new[] { "Id", "Capacity", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, 2, true, "T1" },
                    { 2, 2, true, "T2" },
                    { 3, 4, true, "T3" },
                    { 4, 4, true, "T4" },
                    { 5, 6, true, "T5" },
                    { 6, 8, true, "T6" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantBookings_CustomerId_Date",
                table: "RestaurantBookings",
                columns: new[] { "CustomerId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantBookings_Reference",
                table: "RestaurantBookings",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantBookings_RestaurantTableId_Date_StartTime",
                table: "RestaurantBookings",
                columns: new[] { "RestaurantTableId", "Date", "StartTime" },
                unique: true,
                filter: "[Status] IN (N'Confirmed')");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_Name",
                table: "RestaurantTables",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RestaurantBookings");

            migrationBuilder.DropTable(
                name: "RestaurantTables");
        }
    }
}
