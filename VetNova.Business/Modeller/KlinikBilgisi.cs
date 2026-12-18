using Microsoft.Extensions.Configuration;
using VetNova.Data;

namespace VetNova.Business;

/// <summary>
/// Faturada görünen klinik adı, adresi ve telefonu. appsettings.Local.json içindeki "Klinik" bölümünden okunur;
/// ayar yoksa (ya da dosya okunamazsa) demo değerleri kullanılır, böylece PDF her durumda üretilebilir.
/// </summary>
public record KlinikBilgisi(string Ad, string Adres, string Telefon)
{
    public static readonly KlinikBilgisi Varsayilan =
        new("VetNova Veteriner Kliniği (Demo)", "Örnek Mah. Demo Cad. No: 1, Elazığ", "0424 000 00 00");

    /// <summary>Uygulamanın yerel ayar dosyasından okur.</summary>
    public static KlinikBilgisi Oku()
    {
        try
        {
            return Oku(VeritabaniBaglantisi.YerelAyarlar());
        }
        catch (Exception)
        {
            return Varsayilan; // Klinik bilgisi süs değil ama eksikliği fatura üretimini durdurmamalı.
        }
    }

    public static KlinikBilgisi Oku(IConfiguration ayarlar)
    {
        var bolum = ayarlar.GetSection("Klinik");
        static string Deger(string? okunan, string varsayilan) => string.IsNullOrWhiteSpace(okunan) ? varsayilan : okunan.Trim();
        return new KlinikBilgisi(
            Deger(bolum["Ad"], Varsayilan.Ad),
            Deger(bolum["Adres"], Varsayilan.Adres),
            Deger(bolum["Telefon"], Varsayilan.Telefon));
    }
}
