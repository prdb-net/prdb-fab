using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prdb.Fab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SiteReleasesAndCardPictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReportedAt",
                table: "user_preview",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SiteReleasesDueSince",
                table: "catalogue_video",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalogue_video_SiteReleasesDueSince",
                table: "catalogue_video",
                column: "SiteReleasesDueSince",
                filter: "\"SiteReleasesDueSince\" IS NOT NULL");

            // ADR 0075: the feed now also finds pictures for cards, so a position
            // that has already passed the last week's goes back over it once. Only
            // ever backwards: moving an older position forward would skip
            // withdrawals. An installation that never read the feed has no row.
            migrationBuilder.Sql("""
                UPDATE feed_cursor
                SET Cursor = strftime('%Y-%m-%dT%H:%M:%S.0000000Z', 'now', '-7 days')
                WHERE Feed = 'VideoUserImages'
                  AND Cursor > strftime('%Y-%m-%dT%H:%M:%S.0000000Z', 'now', '-7 days');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_catalogue_video_SiteReleasesDueSince",
                table: "catalogue_video");

            migrationBuilder.DropColumn(
                name: "ReportedAt",
                table: "user_preview");

            migrationBuilder.DropColumn(
                name: "SiteReleasesDueSince",
                table: "catalogue_video");
        }
    }
}
