using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetNova.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParazitUygulamasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ParazitUygulamasi",
                table: "Asilar",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Mevcut veritabanlarındaki parazit kayıtları aşı değil, ilaç uygulamasıdır: işaretlenir ve
            // "İç parazit" gibi adlar "İç parazit uygulaması" olur (veri silinmez).
            migrationBuilder.Sql("UPDATE Asilar SET ParazitUygulamasi = 1 WHERE Ad LIKE N'%parazit%';");
            migrationBuilder.Sql("UPDATE Asilar SET Ad = Ad + N' uygulaması' WHERE ParazitUygulamasi = 1 AND Ad NOT LIKE N'%uygulama%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ParazitUygulamasi",
                table: "Asilar");
        }
    }
}
