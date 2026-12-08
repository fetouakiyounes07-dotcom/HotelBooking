using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSpaCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SpaCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpaCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SpaServices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpaServices", x => x.Id);
                    table.CheckConstraint("CK_SpaServices_DurationMinutes", "[DurationMinutes] BETWEEN 15 AND 240");
                    table.CheckConstraint("CK_SpaServices_Price", "[Price] >= 0");
                    table.ForeignKey(
                        name: "FK_SpaServices_SpaCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "SpaCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "SpaCategories",
                columns: new[] { "Id", "Description", "Name", "SortOrder" },
                values: new object[,]
                {
                    { 1, "Présentation de la catégorie à compléter (texte provisoire).", "Massages", 10 },
                    { 2, "Présentation de la catégorie à compléter (texte provisoire).", "Hammams", 20 },
                    { 3, "Présentation de la catégorie à compléter (texte provisoire).", "Soins du visage et du corps", 30 },
                    { 4, "Présentation de la catégorie à compléter (texte provisoire).", "Coiffure et beauté", 40 },
                    { 5, "Présentation de la catégorie à compléter (texte provisoire).", "Activités sportives", 50 }
                });

            migrationBuilder.InsertData(
                table: "SpaServices",
                columns: new[] { "Id", "CategoryId", "Description", "DurationMinutes", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { 1, 1, "Description à compléter (texte provisoire).", 60, true, "Massage 1 (à compléter)", 0.00m },
                    { 2, 1, "Description à compléter (texte provisoire).", 90, true, "Massage 2 (à compléter)", 0.00m },
                    { 3, 2, "Description à compléter (texte provisoire).", 45, true, "Hammam 1 (à compléter)", 0.00m },
                    { 4, 2, "Description à compléter (texte provisoire).", 60, true, "Hammam 2 (à compléter)", 0.00m },
                    { 5, 3, "Description à compléter (texte provisoire).", 60, true, "Soin 1 (à compléter)", 0.00m },
                    { 6, 3, "Description à compléter (texte provisoire).", 75, true, "Soin 2 (à compléter)", 0.00m },
                    { 7, 4, "Description à compléter (texte provisoire).", 30, true, "Prestation beauté 1 (à compléter)", 0.00m },
                    { 8, 4, "Description à compléter (texte provisoire).", 60, true, "Prestation beauté 2 (à compléter)", 0.00m },
                    { 9, 5, "Description à compléter (texte provisoire).", 45, true, "Activité 1 (à compléter)", 0.00m },
                    { 10, 5, "Description à compléter (texte provisoire).", 60, true, "Activité 2 (à compléter)", 0.00m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpaCategories_Name",
                table: "SpaCategories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpaCategories_SortOrder",
                table: "SpaCategories",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_SpaServices_CategoryId_Name",
                table: "SpaServices",
                columns: new[] { "CategoryId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SpaServices");

            migrationBuilder.DropTable(
                name: "SpaCategories");
        }
    }
}
