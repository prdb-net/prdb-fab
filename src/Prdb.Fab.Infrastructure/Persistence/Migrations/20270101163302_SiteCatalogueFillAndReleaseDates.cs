using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prdb.Fab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SiteCatalogueFillAndReleaseDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "site_video_load_state",
                columns: table => new
                {
                    SiteId = table.Column<long>(type: "INTEGER", nullable: false),
                    ResumePage = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    VideosSeen = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_site_video_load_state", x => x.SiteId);
                    table.ForeignKey(
                        name: "FK_site_video_load_state_catalogue_site_SiteId",
                        column: x => x.SiteId,
                        principalTable: "catalogue_site",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "site_video_load_video",
                columns: table => new
                {
                    SiteId = table.Column<long>(type: "INTEGER", nullable: false),
                    VideoId = table.Column<long>(type: "INTEGER", nullable: false),
                    LoadedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_site_video_load_video", x => new { x.SiteId, x.VideoId });
                    table.ForeignKey(
                        name: "FK_site_video_load_video_catalogue_video_VideoId",
                        column: x => x.VideoId,
                        principalTable: "catalogue_video",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_site_video_load_video_site_video_load_state_SiteId",
                        column: x => x.SiteId,
                        principalTable: "site_video_load_state",
                        principalColumn: "SiteId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalogue_video_ReleaseDate",
                table: "catalogue_video",
                column: "ReleaseDate");

            migrationBuilder.CreateIndex(
                name: "IX_site_video_load_video_VideoId",
                table: "site_video_load_video",
                column: "VideoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "site_video_load_video");

            migrationBuilder.DropTable(
                name: "site_video_load_state");

            migrationBuilder.DropIndex(
                name: "IX_catalogue_video_ReleaseDate",
                table: "catalogue_video");
        }
    }
}
