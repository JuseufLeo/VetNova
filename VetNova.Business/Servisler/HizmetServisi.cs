using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Fiyat listesi (ilaçlar ve işlemler) ile ilgili işlemler.</summary>
public class HizmetServisi : BaseServis<Hizmet>
{
    /// <summary>Veritabanındaki fiyat alanına sığan en büyük tutar.</summary>
    private const decimal EnFazlaFiyat = 99_999_999.99m;

    public HizmetServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Hizmet";

    /// <summary>Önce türe (İlaç / İşlem), sonra ada göre sıralı fiyat listesi.</summary>
    protected override List<Hizmet> ListeyiGetir(VetNovaDbContext db, IRepository<Hizmet> depo)
        => depo.Listele().OrderBy(h => h.TurAdi).ThenBy(h => h.Ad).ToList();

    /// <summary>Hizmetler ekranının listesi: ada göre aranır, türe göre süzülür; önce ilaçlar, sonra işlemler.</summary>
    public List<HizmetListesiSatiri> HizmetListesi(string? arama = null, HizmetTurFiltresi tur = HizmetTurFiltresi.Tumu)
        => Calistir(db =>
        {
            var kullanimlar = db.MuayeneKalemleri
                .GroupBy(k => k.HizmetId)
                .Select(g => new { HizmetId = g.Key, Sayi = g.Select(k => k.MuayeneId).Distinct().Count() })
                .ToDictionary(x => x.HizmetId, x => x.Sayi);

            // EF Core her satırı gerçek sınıfıyla (Ilac ya da Islem) oluşturur; tür adı ve ücret şekli o sınıftan gelir.
            var aranan = TurkceMetin.Kucult(arama);
            return db.Hizmetler.AsNoTracking().ToList()
                .Where(h => tur switch
                {
                    HizmetTurFiltresi.Ilac => h is Ilac,
                    HizmetTurFiltresi.Islem => h is Islem,
                    _ => true,
                })
                .Where(h => aranan.Length == 0 || TurkceMetin.Kucult(h.Ad).Contains(aranan))
                .OrderByDescending(h => h is Ilac).ThenBy(h => h.Ad, TurkceMetin.Sira)
                .Select(h => new HizmetListesiSatiri
                {
                    Id = h.Id, Ad = h.Ad, IlacMi = h is Ilac, TurAdi = h.TurAdi, UcretSekli = h.UcretSekli,
                    BirimFiyat = h.BirimFiyat, KullanimSayisi = kullanimlar.GetValueOrDefault(h.Id),
                })
                .ToList();
        });

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Hizmet hizmet, Hizmet? mevcut)
    {
        if (string.IsNullOrWhiteSpace(hizmet.Ad))
            throw new GecersizVeriException("Hizmet adı", "Hizmet adı boş bırakılamaz.");
        if (hizmet.BirimFiyat > EnFazlaFiyat)
            throw new GecersizVeriException("Birim fiyat", "Birim fiyat çok büyük. Tutarı kontrol edin.");

        if (mevcut is not null && mevcut.GetType() != hizmet.GetType())
            throw new GecersizVeriException("Tür", "Hizmetin türü (İlaç / İşlem) sonradan değiştirilemez. Gerekirse yeni bir hizmet ekleyin.");

        // Eski muayene ve faturalar hizmetin adını buradan okur; ad değişirse geçmiş belgeler de değişmiş görünürdü.
        if (mevcut is not null && mevcut.Ad != hizmet.Ad && KullanimSayisi(db, hizmet.Id) > 0)
            throw new GecersizVeriException("Hizmet adı",
                "Bu hizmet muayenelerde kullanıldığı için adı değiştirilemez; eski faturalarda da değişirdi. Gerekirse yeni bir hizmet ekleyin.");

        var digerAdlar = db.Hizmetler.Where(h => h.Id != hizmet.Id).Select(h => h.Ad).ToList();
        if (digerAdlar.FirstOrDefault(ad => TurkceMetin.AyniMi(ad, hizmet.Ad)) is { } ayni)
            throw new GecersizVeriException("Hizmet adı", $"\"{ayni}\" adlı bir hizmet zaten var.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Hizmet hizmet)
    {
        int kullanim = KullanimSayisi(db, hizmet.Id);
        if (kullanim > 0)
            throw new GecersizVeriException($"Bu hizmet {kullanim} muayenede kullanılmış, silinemez.");
    }

    /// <summary>Hizmetin kaç ayrı muayenede kullanıldığı.</summary>
    private static int KullanimSayisi(VetNovaDbContext db, int hizmetId)
        => db.MuayeneKalemleri.Where(k => k.HizmetId == hizmetId).Select(k => k.MuayeneId).Distinct().Count();
}
