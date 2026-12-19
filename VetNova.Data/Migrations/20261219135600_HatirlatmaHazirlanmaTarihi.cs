using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetNova.Data.Migrations
{
    /// <summary>
    /// Uygulama mesaj göndermediği için "gönderim" adları düzeltildi: GonderimTarihi → HazirlanmaTarihi.
    /// Sütun yalnızca yeniden adlandırılır, içindeki tarihler korunur. Kullanılmayan Kanal sütunu kaldırılır.
    /// </summary>
    public partial class HatirlatmaHazirlanmaTarihi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kanal",
                table: "Hatirlatmalar");

            migrationBuilder.RenameColumn(
                name: "GonderimTarihi",
                table: "Hatirlatmalar",
                newName: "HazirlanmaTarihi");

            migrationBuilder.RenameIndex(
                name: "IX_Hatirlatmalar_GonderimTarihi",
                table: "Hatirlatmalar",
                newName: "IX_Hatirlatmalar_HazirlanmaTarihi");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "HazirlanmaTarihi",
                table: "Hatirlatmalar",
                newName: "GonderimTarihi");

            migrationBuilder.RenameIndex(
                name: "IX_Hatirlatmalar_HazirlanmaTarihi",
                table: "Hatirlatmalar",
                newName: "IX_Hatirlatmalar_GonderimTarihi");

            migrationBuilder.AddColumn<int>(
                name: "Kanal",
                table: "Hatirlatmalar",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }
    }
}
