using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetNova.Data.Migrations
{
    /// <inheritdoc />
    public partial class Hatirlatmalar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Hatirlatmalar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SahipId = table.Column<int>(type: "int", nullable: false),
                    GonderimTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Kanal = table.Column<int>(type: "int", nullable: false),
                    Metin = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    YapayZekaIleHazirlandi = table.Column<bool>(type: "bit", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hatirlatmalar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hatirlatmalar_Sahipler_SahipId",
                        column: x => x.SahipId,
                        principalTable: "Sahipler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HatirlatmaAsiKayitlari",
                columns: table => new
                {
                    HatirlatmaId = table.Column<int>(type: "int", nullable: false),
                    AsiKaydiId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HatirlatmaAsiKayitlari", x => new { x.HatirlatmaId, x.AsiKaydiId });
                    table.ForeignKey(
                        name: "FK_HatirlatmaAsiKayitlari_AsiKayitlari_AsiKaydiId",
                        column: x => x.AsiKaydiId,
                        principalTable: "AsiKayitlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HatirlatmaAsiKayitlari_Hatirlatmalar_HatirlatmaId",
                        column: x => x.HatirlatmaId,
                        principalTable: "Hatirlatmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HatirlatmaAsiKayitlari_AsiKaydiId",
                table: "HatirlatmaAsiKayitlari",
                column: "AsiKaydiId");

            migrationBuilder.CreateIndex(
                name: "IX_Hatirlatmalar_GonderimTarihi",
                table: "Hatirlatmalar",
                column: "GonderimTarihi");

            migrationBuilder.CreateIndex(
                name: "IX_Hatirlatmalar_SahipId",
                table: "Hatirlatmalar",
                column: "SahipId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HatirlatmaAsiKayitlari");

            migrationBuilder.DropTable(
                name: "Hatirlatmalar");
        }
    }
}
