using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Klinikteki veteriner hekimlerle ilgili işlemler.</summary>
public class VeterinerServisi : BaseServis<Veteriner>
{
    public VeterinerServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Veteriner";

    protected override List<Veteriner> ListeyiGetir(VetNovaDbContext db, IRepository<Veteriner> depo)
        => depo.Listele().OrderBy(v => v.AdSoyad, TurkceMetin.Sira).ToList();

    /// <summary>
    /// Giriş ekranı olmadığı için uygulamayı kullandığı varsayılan hekim: ilk kaydedilen (en küçük numaralı) hekim.
    /// Alfabeye bakılmaz; yoksa adı "A" ile başlayan yeni bir hekim eklenince karşılama ona dönerdi.
    /// </summary>
    public Veteriner? VarsayilanHekim()
        => Calistir(db => db.Veterinerler.AsNoTracking().OrderBy(v => v.Id).FirstOrDefault());

    /// <summary>Veterinerler ekranının listesi: ad, telefon, e-posta ve uzmanlıkta aranır; ada göre sıralıdır.</summary>
    public List<VeterinerListesiSatiri> VeterinerListesi(string? arama = null)
        => Calistir(db =>
        {
            var aranan = TurkceMetin.Kucult(arama);
            return db.Veterinerler.AsNoTracking()
                .Select(v => new
                {
                    Hekim = v,
                    Randevu = v.Randevular.Count,
                    Muayene = v.Muayeneler.Count,
                    Asi = v.AsiKayitlari.Count,
                })
                .ToList()
                .Where(x => aranan.Length == 0 || TurkceMetin.Kucult(string.Join(" ",
                    x.Hekim.GosterimAdi(), x.Hekim.Telefon, x.Hekim.Eposta, x.Hekim.Uzmanlik)).Contains(aranan))
                .OrderBy(x => x.Hekim.AdSoyad, TurkceMetin.Sira)
                .Select(x => new VeterinerListesiSatiri
                {
                    Id = x.Hekim.Id, Ad = x.Hekim.GosterimAdi(), Telefon = x.Hekim.Telefon, Eposta = x.Hekim.Eposta,
                    Uzmanlik = x.Hekim.Uzmanlik, RandevuSayisi = x.Randevu, MuayeneSayisi = x.Muayene, AsiKaydiSayisi = x.Asi,
                })
                .ToList();
        });

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Veteriner veteriner, Veteriner? mevcut)
    {
        // Tamamen boş ad Kisi sınıfında yakalanır; burada yalnızca ad yazılıp soyadın unutulması yakalanır.
        if (veteriner.AdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2)
            throw new GecersizVeriException("Ad soyad", "Hekimin adını ve soyadını birlikte yazın (ör. Ahmet Kaya).");
        IletisimKurallari.TelefonZorunlu(veteriner, "Hekimin telefon numarası boş bırakılamaz.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Veteriner veteriner)
    {
        var kayitlar = new List<string>();
        void Ekle(int sayi, string ad) { if (sayi > 0) kayitlar.Add($"{sayi} {ad}"); }
        Ekle(db.Randevular.Count(r => r.VeterinerId == veteriner.Id), "randevusu");
        Ekle(db.Muayeneler.Count(m => m.VeterinerId == veteriner.Id), "muayenesi");
        Ekle(db.AsiKayitlari.Count(a => a.VeterinerId == veteriner.Id), "aşı kaydı");
        if (kayitlar.Count == 0)
            return;

        var metin = kayitlar.Count == 1 ? kayitlar[0] : $"{string.Join(", ", kayitlar[..^1])} ve {kayitlar[^1]}";
        throw new GecersizVeriException($"Bu hekimin {metin} var, silinemez.");
    }
}
