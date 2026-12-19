using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Aşı hatırlatmalarının veritabanı tarafı: kime hatırlatma yapılacağını bulur (sahip başına gruplar),
/// gönderilen hatırlatmayı kaydeder ve geçmişini listeler. Mesaj metnini YapayZekaAsistani hazırlar.
/// </summary>
public class AsiHatirlatmaServisi : ServisTemeli
{
    public const int VarsayilanGun = AsiDurumKurali.YaklasanGun;

    private readonly AsiServisi _asilar;

    public AsiHatirlatmaServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
        _asilar = new AsiServisi(contextFabrikasi);
    }

    /// <summary>
    /// Hatırlatma bekleyen aşılar, sahiplere göre gruplanmış (anahtar: SahipId, değer: o sahibin aşı kayıtları).
    /// Zamanı geçmiş ve <paramref name="gunIcinde"/> gün içinde yaklaşan aşılar dahildir.
    /// Bu dönem için zaten hatırlatılmış aşılar varsayılan olarak çıkarılır; aynı sahibe aynı mesaj iki kez gitmez.
    /// </summary>
    public Dictionary<int, List<AsiKaydi>> SahipBazindaAdaylar(int gunIcinde = VarsayilanGun, DateTime? bugun = null, bool hatirlatilanlariDahilEt = false)
    {
        var gun = (bugun ?? DateTime.Today).Date;
        var kayitlar = _asilar.Gecikmisler(gun).Concat(_asilar.Yaklasanlar(gunIcinde, gun)).ToList();

        if (!hatirlatilanlariDahilEt && kayitlar.Count > 0)
        {
            var sonHatirlatmalar = SonHatirlatmaTarihleri(kayitlar.Select(k => k.Id).ToList());
            kayitlar = kayitlar.Where(k => !BuDonemdeHatirlatildi(k, sonHatirlatmalar, gunIcinde)).ToList();
        }

        return kayitlar
            .GroupBy(k => k.Hayvan.SahipId)
            .OrderBy(g => g.First().Hayvan.Sahip.AdSoyad)
            .ToDictionary(g => g.Key, g => g.OrderBy(k => k.SonrakiTarih).ToList());
    }

    /// <summary>Hekim mesajı gönderdiğinde çağrılır: hatırlatmayı ve kapsadığı aşıları kaydeder.</summary>
    public Hatirlatma GonderildiOlarakKaydet(int sahipId, IReadOnlyCollection<int> asiKaydiIdleri, string metin,
                                             HatirlatmaKanali kanal, bool yapayZekaIleHazirlandi)
        => Calistir(db =>
        {
            if (!db.Sahipler.Any(s => s.Id == sahipId))
                throw new GecersizVeriException("Sahip bulunamadı. Silinmiş olabilir; listeyi yenileyin.");

            var idler = asiKaydiIdleri.Distinct().ToList();
            if (idler.Count == 0)
                throw new GecersizVeriException("Hatırlatma için en az bir aşı seçilmelidir.");

            var kayitlar = db.AsiKayitlari.Include(a => a.Hayvan).Where(a => idler.Contains(a.Id)).ToList();
            if (kayitlar.Count != idler.Count)
                throw new GecersizVeriException("Seçilen aşı kayıtlarından bazıları bulunamadı. Listeyi yenileyin.");
            if (kayitlar.Any(k => k.Hayvan.SahipId != sahipId))
                throw new GecersizVeriException("Seçilen aşılar bu sahibin hayvanlarına ait değil.");

            var hatirlatma = new Hatirlatma
            {
                SahipId = sahipId,
                Metin = metin, // Boşsa Hatirlatma sınıfı GecersizVeriException fırlatır.
                Kanal = kanal,
                YapayZekaIleHazirlandi = yapayZekaIleHazirlandi,
                GonderimTarihi = DateTime.Now,
                AsiKayitlari = kayitlar,
            };
            new Repository<Hatirlatma>(db).Ekle(hatirlatma);
            return hatirlatma;
        });

    /// <summary>Taslağı (hekim metni düzenlemiş olabilir) gönderildi olarak kaydeder.</summary>
    public Hatirlatma GonderildiOlarakKaydet(HatirlatmaTaslagi taslak, HatirlatmaKanali kanal)
        => GonderildiOlarakKaydet(taslak.SahipId, taslak.AsiKayitlari.Select(k => k.Id).ToList(), taslak.Metin, kanal, taslak.YapayZekaIleHazirlandi);

    /// <summary>Hayvanın hatırlatma geçmişi, yeniden eskiye (hasta kartı için).</summary>
    public List<Hatirlatma> HayvaninHatirlatmalari(int hayvanId)
        => Calistir(db => db.Hatirlatmalar.AsNoTracking()
            .Include(h => h.AsiKayitlari).ThenInclude(a => a.Asi)
            .Where(h => h.AsiKayitlari.Any(a => a.HayvanId == hayvanId))
            .OrderByDescending(h => h.GonderimTarihi)
            .ToList());

    /// <summary>Her aşı kaydı için en son hatırlatma tarihi (hiç hatırlatılmadıysa sözlükte yok).</summary>
    private Dictionary<int, DateTime> SonHatirlatmaTarihleri(List<int> asiKaydiIdleri)
        => Calistir(db => db.AsiKayitlari.AsNoTracking()
            .Where(a => asiKaydiIdleri.Contains(a.Id) && a.Hatirlatmalar.Any())
            .Select(a => new { a.Id, Son = a.Hatirlatmalar.Max(h => h.GonderimTarihi) })
            .ToDictionary(x => x.Id, x => x.Son));

    /// <summary>
    /// Bu dozun hatırlatma dönemi, sonraki tarihten <paramref name="gunIcinde"/> gün önce başlar.
    /// O tarihten sonra hatırlatma yapıldıysa tekrar önerilmez. (Bir önceki dozun eski hatırlatması sayılmaz.)
    /// </summary>
    private static bool BuDonemdeHatirlatildi(AsiKaydi kayit, Dictionary<int, DateTime> sonHatirlatmalar, int gunIcinde)
        => kayit.SonrakiTarih is not null
           && sonHatirlatmalar.TryGetValue(kayit.Id, out var son)
           && son.Date >= kayit.SonrakiTarih.Value.Date.AddDays(-gunIcinde);
}
