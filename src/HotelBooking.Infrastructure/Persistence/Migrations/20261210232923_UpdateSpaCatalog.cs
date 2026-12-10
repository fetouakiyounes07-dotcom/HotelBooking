using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateSpaCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 10);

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

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "Massage du corps entier aux huiles essentielles de fleur d'oranger.", "Massage Relaxant à l'Huile d'Argan", 550m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Massage profond ciblé sur les tensions musculaires.", 60, "Massage Tonifiant Deep Tissue", 650m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "Gommage au savon noir beldi, gant de kessa et ghassoul.", "Hammam Traditionnel Marocain", 350m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Hammam complet suivi d'un massage relaxant à l'huile d'argan chaude.", 90, "Rituel Royal Hammam & Massage", 750m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Nettoyage doux, masque d'argile blanche et massage à l'eau de rose.", 50, "Soin du Visage Éclat Orient", 480m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "Présentation de la catégorie à compléter (texte provisoire).");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Présentation de la catégorie à compléter (texte provisoire).");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "Présentation de la catégorie à compléter (texte provisoire).");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 4,
                column: "Description",
                value: "Présentation de la catégorie à compléter (texte provisoire).");

            migrationBuilder.UpdateData(
                table: "SpaCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "Description",
                value: "Présentation de la catégorie à compléter (texte provisoire).");

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "Description à compléter (texte provisoire).", "Massage 1 (à compléter)", 0.00m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Description à compléter (texte provisoire).", 90, "Massage 2 (à compléter)", 0.00m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "Description à compléter (texte provisoire).", "Hammam 1 (à compléter)", 0.00m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Description à compléter (texte provisoire).", 60, "Hammam 2 (à compléter)", 0.00m });

            migrationBuilder.UpdateData(
                table: "SpaServices",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "Description à compléter (texte provisoire).", 60, "Soin 1 (à compléter)", 0.00m });

            migrationBuilder.InsertData(
                table: "SpaServices",
                columns: new[] { "Id", "CategoryId", "Description", "DurationMinutes", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { 6, 3, "Description à compléter (texte provisoire).", 75, true, "Soin 2 (à compléter)", 0.00m },
                    { 7, 4, "Description à compléter (texte provisoire).", 30, true, "Prestation beauté 1 (à compléter)", 0.00m },
                    { 8, 4, "Description à compléter (texte provisoire).", 60, true, "Prestation beauté 2 (à compléter)", 0.00m },
                    { 9, 5, "Description à compléter (texte provisoire).", 45, true, "Activité 1 (à compléter)", 0.00m },
                    { 10, 5, "Description à compléter (texte provisoire).", 60, true, "Activité 2 (à compléter)", 0.00m }
                });
        }
    }
}
