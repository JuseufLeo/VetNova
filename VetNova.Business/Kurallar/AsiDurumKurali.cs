using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Bir aşının "Gecikti / Yaklaşıyor / Güncel" durumunu belirleyen tek yer.
/// Ana ekran, aşı listesi, hasta kartı ve yapay zeka istemleri aynı kuralı kullanır; sınır değişirse yalnızca burası değişir.
/// </summary>
public static class AsiDurumKurali
{
    /// <summary>Sonraki doza en fazla bu kadar gün kaldıysa (bugün dahil) aşı "Yaklaşıyor" sayılır.</summary>
    public const int YaklasanGun = 30;

    /// <summary>Sonraki doza kalan gün; negatifse o kadar gün gecikmiş. Sonraki tarih yoksa null.</summary>
    public static int? KalanGun(AsiKaydi kayit, DateTime bugun)
        => kayit.SonrakiTarih is null ? null : (kayit.SonrakiTarih.Value.Date - bugun.Date).Days;

    /// <summary>Sonraki tarihi olmayan (tekrarı gerekmeyen) aşı "Güncel" sayılır.</summary>
    /// <param name="yaklasanGun">Takvim önerisi gibi daha dar bir sınır isteyenler için; normalde 30 gün.</param>
    public static AsiDurumu Hesapla(AsiKaydi kayit, DateTime bugun, int yaklasanGun = YaklasanGun)
        => KalanGun(kayit, bugun) switch
        {
            null => AsiDurumu.Guncel,
            < 0 => AsiDurumu.Gecikti,
            var kalan when kalan <= yaklasanGun => AsiDurumu.Yaklasiyor,
            _ => AsiDurumu.Guncel,
        };

    /// <summary>
    /// Her hayvan + aşı çifti için yalnızca en son kayıt. Hayvan yeniden aşılandıysa eski kaydın
    /// tarihi geçmiş olsa bile "Gecikti" görünmez.
    /// </summary>
    public static List<AsiKaydi> EnSonKayitlar(IEnumerable<AsiKaydi> kayitlar)
        => kayitlar
            .GroupBy(a => (a.HayvanId, a.AsiId))
            .Select(grup => grup.OrderByDescending(a => a.UygulamaTarihi).ThenByDescending(a => a.Id).First())
            .ToList();
}
