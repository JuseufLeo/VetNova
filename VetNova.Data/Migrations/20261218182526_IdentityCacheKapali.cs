using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetNova.Data.Migrations
{
    /// <summary>
    /// SQL Server, kimlik (Id) sayaçlarını hız için 1000'erli bloklar halinde önbelleğe alır (IDENTITY_CACHE).
    /// LocalDB beklenmedik kapanınca bu blok kaybolur ve numaralar atlar (ör. fatura 63 → 1002 → 2002).
    /// Bu migration önbelleği sadece bu veritabanı için kapatır; numaralar sırayla ilerler.
    /// </summary>
    /// <remarks>
    /// ALTER DATABASE SCOPED CONFIGURATION bir işlem (transaction) içinde çalışamaz; bu yüzden suppressTransaction: true.
    /// Demo verisi yenilenirken de Migrate() çalıştığı için yeni veritabanında da kapalı kalır.
    /// </remarks>
    public partial class IdentityCacheKapali : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE SCOPED CONFIGURATION SET IDENTITY_CACHE = OFF;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE SCOPED CONFIGURATION SET IDENTITY_CACHE = ON;", suppressTransaction: true);
        }
    }
}
