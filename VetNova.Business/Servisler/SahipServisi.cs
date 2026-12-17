using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Hayvan sahipleriyle ilgili işlemler ve kurallar.</summary>
public class SahipServisi : BaseServis<Sahip>
{
    public SahipServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Sahip";

    /// <summary>Sahipler, hayvanlarıyla birlikte ve ada göre sıralı.</summary>
    protected override List<Sahip> ListeyiGetir(VetNovaDbContext db, IRepository<Sahip> depo)
        => depo.Listele(null, s => s.Hayvanlar).OrderBy(s => s.AdSoyad).ToList();

    /// <summary>Ad soyad veya telefona göre arar (hızlı arama kutusu için).</summary>
    public List<Sahip> Ara(string metin)
        => Calistir(db =>
        {
            var aranan = (metin ?? string.Empty).Trim();
            return db.Sahipler.AsNoTracking()
                .Include(s => s.Hayvanlar)
                .Where(s => s.AdSoyad.Contains(aranan) || (s.Telefon != null && s.Telefon.Contains(aranan)))
                .OrderBy(s => s.AdSoyad)
                .ToList();
        });

    /// <summary>
    /// Sahipler listesi: ad, telefon, e-posta, adres veya hayvan adına göre aranır (Türkçe harf duyarlı, bellekte).
    /// Hayvanı olmayan sahipler de listelenir; böylece hasta kartı olmayan sahipler de düzenlenip silinebilir.
    /// </summary>
    public List<SahipListesiSatiri> SahipListesi(string? arama = null)
        => Calistir(db =>
        {
            var satirlar = db.Sahipler.AsNoTracking()
                .Select(s => new SahipListesiSatiri
                {
                    Id = s.Id, AdSoyad = s.AdSoyad, Telefon = s.Telefon, Eposta = s.Eposta, Adres = s.Adres,
                    OlusturmaTarihi = s.OlusturmaTarihi,
                    HayvanAdlari = s.Hayvanlar.OrderBy(h => h.Ad).Select(h => h.Ad).ToList(),
                })
                .ToList();

            var aranan = Kucult(arama);
            if (aranan.Length > 0)
            {
                satirlar = satirlar.Where(s => Kucult(string.Join(" ",
                    s.AdSoyad, s.Telefon, s.Eposta, s.Adres, string.Join(" ", s.HayvanAdlari))).Contains(aranan)).ToList();
            }
            return satirlar.OrderBy(s => s.AdSoyad, StringComparer.Create(Turkce, ignoreCase: true)).ToList();
        });

    private static readonly System.Globalization.CultureInfo Turkce = new("tr-TR");

    private static string Kucult(string? metin) => (metin ?? string.Empty).Trim().ToLower(Turkce);

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Sahip sahip, Sahip? mevcut)
    {
        if (string.IsNullOrWhiteSpace(sahip.Telefon))
            throw new GecersizVeriException("Telefon", "Sahibin telefon numarası boş bırakılamaz; klinik sahibe ulaşabilmelidir.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Sahip sahip)
    {
        int hayvanSayisi = db.Hayvanlar.Count(h => h.SahipId == sahip.Id);
        if (hayvanSayisi > 0)
            throw new GecersizVeriException(
                $"{sahip.GosterimAdi()} silinemez: {hayvanSayisi} kayıtlı hayvanı var. " +
                "Önce hayvanları silin ya da başka bir sahibe aktarın.");
    }
}
