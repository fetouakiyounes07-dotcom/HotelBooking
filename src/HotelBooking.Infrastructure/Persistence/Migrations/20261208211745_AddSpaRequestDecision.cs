using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSpaRequestDecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAtUtc",
                table: "SpaBookingRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DecidedByUserId",
                table: "SpaBookingRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeclineReason",
                table: "SpaBookingRequests",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpaBookingRequests_DecidedByUserId",
                table: "SpaBookingRequests",
                column: "DecidedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SpaBookingRequests_Decision",
                table: "SpaBookingRequests",
                sql: "([Status] IN ('Confirmed', 'Declined') AND [DecidedByUserId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL) OR ([Status] NOT IN ('Confirmed', 'Declined') AND [DecidedByUserId] IS NULL AND [DecidedAtUtc] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SpaBookingRequests_DeclineReason",
                table: "SpaBookingRequests",
                sql: "[DeclineReason] IS NULL OR [Status] = 'Declined'");

            migrationBuilder.AddForeignKey(
                name: "FK_SpaBookingRequests_Users_DecidedByUserId",
                table: "SpaBookingRequests",
                column: "DecidedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SpaBookingRequests_Users_DecidedByUserId",
                table: "SpaBookingRequests");

            migrationBuilder.DropIndex(
                name: "IX_SpaBookingRequests_DecidedByUserId",
                table: "SpaBookingRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SpaBookingRequests_Decision",
                table: "SpaBookingRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SpaBookingRequests_DeclineReason",
                table: "SpaBookingRequests");

            migrationBuilder.DropColumn(
                name: "DecidedAtUtc",
                table: "SpaBookingRequests");

            migrationBuilder.DropColumn(
                name: "DecidedByUserId",
                table: "SpaBookingRequests");

            migrationBuilder.DropColumn(
                name: "DeclineReason",
                table: "SpaBookingRequests");
        }
    }
}
