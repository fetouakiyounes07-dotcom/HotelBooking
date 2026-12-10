using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdjustSpaHoursAndDescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SpaBookingRequests_RequestedTime",
                table: "SpaBookingRequests");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "Des massages pour relâcher les tensions et retrouver le calme, à l'huile d'argan ou en profondeur.");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Le rituel marocain du hammam, au savon noir beldi et au ghassoul, seul ou suivi d'un massage.");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "Un soin du visage à l'argile blanche et à l'eau de rose, pour une peau nette et apaisée.");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 4,
                column: "Description",
                value: "Coiffure et soins de beauté, bientôt proposés au spa.");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "Description",
                value: "Activités sportives au spa, bientôt proposées.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SpaBookingRequests_RequestedTime",
                table: "SpaBookingRequests",
                sql: "[RequestedTime] BETWEEN '09:00' AND '19:30'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SpaBookingRequests_RequestedTime",
                table: "SpaBookingRequests");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 4,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "Description",
                value: null);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SpaBookingRequests_RequestedTime",
                table: "SpaBookingRequests",
                sql: "[RequestedTime] BETWEEN '09:00' AND '20:00'");
        }
    }
}
