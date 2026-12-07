using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Reference",
                table: "Reservations",
                type: "char(12)",
                unicode: false,
                fixedLength: true,
                maxLength: 12,
                nullable: false,
                defaultValue: "");

            // Réservations déjà présentes : HB-AAAA-NNNN par année de création, dans l'ordre des Id,
            // avant la création de l'index unique. Les réservations de seed (Id 1 à 3, 2026) obtiennent
            // les mêmes valeurs que les UpdateData ci-dessous.
            migrationBuilder.Sql(
                """
                WITH Numbered AS (
                    SELECT [Reference],
                           CONCAT('HB-', FORMAT(YEAR([CreatedAtUtc]), '0000'), '-',
                                  FORMAT(ROW_NUMBER() OVER (PARTITION BY YEAR([CreatedAtUtc]) ORDER BY [Id]), '0000')) AS [NewReference]
                    FROM [Reservations]
                )
                UPDATE Numbered SET [Reference] = [NewReference];
                """);

            migrationBuilder.UpdateData(
                table: "Reservations",
                keyColumn: "Id",
                keyValue: 1,
                column: "Reference",
                value: "HB-2026-0001");

            migrationBuilder.UpdateData(
                table: "Reservations",
                keyColumn: "Id",
                keyValue: 2,
                column: "Reference",
                value: "HB-2026-0002");

            migrationBuilder.UpdateData(
                table: "Reservations",
                keyColumn: "Id",
                keyValue: 3,
                column: "Reference",
                value: "HB-2026-0003");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Reference",
                table: "Reservations",
                column: "Reference",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_Reference",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "Reference",
                table: "Reservations");
        }
    }
}
