using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Aşı hatırlatmalarının veritabanı tarafı: kime hatırlatma yapılacağını bulur (sahip başına gruplar),
/// onaylanan hatırlatmayı kaydeder ve geçmişini listeler. Mesaj metnini YapayZekaAsistani hazırlar.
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
    /// Bu dönem için zaten hatırlatılmış aşılar varsayılan olarak çıkarılır; aynı sahip için aynı mesaj iki kez hazırlanmaz.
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

    /// <summary>Kullanıcı metni onayladığında çağrılır: hatırlatmayı ve kapsadığı aşıları kaydeder.</summary>
    public Hatirlatma HazirlandiOlarakKaydet(int sahipId, IReadOnlyCollection<int> asiKaydiIdleri, string metin,
                                             bool yapayZekaIleHazirlandi)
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
                YapayZekaIleHazirlandi = yapayZekaIleHazirlandi,
                HazirlanmaTarihi = DateTime.Now,
                AsiKayitlari = kayitlar,
            };
            new Repository<Hatirlatma>(db).Ekle(hatirlatma);
            return hatirlatma;
        });

    /// <summary>
    /// Kullanıcının onayladığı metni kaydeder. İlk onay yeni kayıt açar; metin değiştirilip yeniden onaylanırsa
    /// aynı kayıt güncellenir. Metin değişmediyse (ör. düğmeye çift tıklama) hiçbir şey yazılmaz.
    /// </summary>
    public void Onayla(HatirlatmaTaslagi taslak)
    {
        lock (taslak) // Aynı anda gelen iki tıklama sırayla işlenir; ikincisi kaydın zaten onaylı olduğunu görür.
        {
            if (taslak.Onayli)
                return;

            var metin = taslak.Metin;
            var kayit = taslak.KayitId is { } id
                ? OnayliMetniGuncelle(id, metin, taslak.YapayZekaIleHazirlandi)
                : HazirlandiOlarakKaydet(taslak.SahipId, taslak.AsiKayitlari.Select(k => k.Id).ToList(), metin, taslak.YapayZekaIleHazirlandi);

            taslak.KayitId = kayit.Id;
            taslak.OnayTarihi = kayit.HazirlanmaTarihi;
            taslak.OnaylananMetin = HatirlatmaTaslagi.SatirSonlariniEsitle(metin);
        }
    }

    private Hatirlatma OnayliMetniGuncelle(int hatirlatmaId, string metin, bool yapayZekaIleHazirlandi)
        => Calistir(db =>
        {
            var kayit = db.Hatirlatmalar.Find(hatirlatmaId)
                ?? throw new GecersizVeriException("Hatırlatma kaydı bulunamadı. Silinmiş olabilir; mesajı yeniden hazırlayın.");
            kayit.Metin = metin;
            kayit.YapayZekaIleHazirlandi = yapayZekaIleHazirlandi;
            kayit.HazirlanmaTarihi = DateTime.Now;
            db.SaveChanges();
            return kayit;
        });

    /// <summary>
    /// Seçilen aşının sahibine yazılacak mesajın kapsadığı kayıtlar: sahibin bütün hayvanlarının geciken ve yaklaşan
    /// aşıları. Güncel aşılar girmez. Bu dönemde hatırlatılmış olanlar da dahildir; ekran bunu uyarıyla belirtir.
    /// </summary>
    public List<AsiKaydi> SecileninAdaylari(int asiKaydiId, DateTime? bugun = null)
    {
        var adaylar = SahipBazindaAdaylar(bugun: bugun, hatirlatilanlariDahilEt: true).Values
            .FirstOrDefault(kayitlar => kayitlar.Any(k => k.Id == asiKaydiId));
        if (adaylar is not null)
            return adaylar;

        throw Calistir(db => db.AsiKayitlari.Any(a => a.Id == asiKaydiId))
            ? new GecersizVeriException("Bu aşı için hatırlatma gerekmiyor: zamanı henüz yaklaşmadı ya da yeni dozu yapılmış.")
            : new GecersizVeriException("Aşı kaydı bulunamadı. Silinmiş olabilir; listeyi yenileyin.");
    }

    /// <summary>Verilen aşılardan biri için bu dönemde hazırlanmış en son hatırlatmanın tarihi (yoksa null).</summary>
    public DateTime? BuDonemdekiSonHatirlatma(IReadOnlyCollection<AsiKaydi> kayitlar)
    {
        var sonlar = SonHatirlatmaTarihleri(kayitlar.Select(k => k.Id).ToList());
        return kayitlar.Where(k => BuDonemdeHatirlatildi(k, sonlar, VarsayilanGun)).Max(k => (DateTime?)sonlar[k.Id]);
    }

    /// <summary>Hayvanın hatırlatma geçmişi, yeniden eskiye (hasta kartı için).</summary>
    public List<Hatirlatma> HayvaninHatirlatmalari(int hayvanId)
        => Calistir(db => db.Hatirlatmalar.AsNoTracking()
            .Include(h => h.AsiKayitlari).ThenInclude(a => a.Asi)
            .Where(h => h.AsiKayitlari.Any(a => a.HayvanId == hayvanId))
            .OrderByDescending(h => h.HazirlanmaTarihi)
            .ToList());

    /// <summary>Her aşı kaydı için en son hatırlatma tarihi (hiç hatırlatılmadıysa sözlükte yok).</summary>
    private Dictionary<int, DateTime> SonHatirlatmaTarihleri(List<int> asiKaydiIdleri)
        => Calistir(db => db.AsiKayitlari.AsNoTracking()
            .Where(a => asiKaydiIdleri.Contains(a.Id) && a.Hatirlatmalar.Any())
            .Select(a => new { a.Id, Son = a.Hatirlatmalar.Max(h => h.HazirlanmaTarihi) })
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
