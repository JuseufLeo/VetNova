using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Bir sayının önceki dönemle karşılaştırması. Yüzde yalnızca anlamlıysa hesaplanır: önceki dönemde çok az
/// kayıt varsa (ör. 1 muayene) "%5600 artış" gibi yanıltıcı bir sonuç çıkmasın diye yüzde yerine sayı gösterilir.
/// </summary>
/// <param name="OncekiKayitSayisi">Önceki dönemdeki kayıt (fatura, muayene, hasta) sayısı; tutarlarda fatura sayısıdır.</param>
public record DonemKarsilastirmasi(decimal Simdiki, decimal Onceki, int OncekiKayitSayisi)
{
    /// <summary>Yüzde göstermek için önceki dönemde en az bu kadar kayıt olmalı.</summary>
    public const int EnAzKayit = 5;

    public int? Yuzde => OncekiKayitSayisi < EnAzKayit ? null : OzetServisi.DegisimYuzdesi(Simdiki, Onceki);

    /// <summary>Kartta görünen karşılaştırma ("%12 ↑", "önceki: 1", "önceki dönemde kayıt yok").</summary>
    /// <param name="bicim">Sayının nasıl yazılacağı (tutarlarda "1.200 ₺").</param>
    public string Metin(Func<decimal, string> bicim)
    {
        if (OncekiKayitSayisi == 0)
            return "önceki dönemde kayıt yok";
        return Yuzde switch
        {
            null => $"önceki: {bicim(Onceki)}",
            0 => "önceki dönemle aynı",
            > 0 and var y => $"%{y} ↑",
            var y => $"%{-y} ↓",
        };
    }
}

/// <summary>Grafikteki bir çubuk: ad ve sayı (ör. "Köpek", 9).</summary>
public record GrafikSatiri(string Ad, int Sayi);

/// <summary>Para grafiğinin bir dilimi. Ödenen, bu dilimde KESİLEN faturaların bugüne kadar ödenen kısmıdır.</summary>
public record ParaDilimi(string Ad, decimal Kesilen, decimal Odenen);

/// <summary>İstatistikler ekranının tüm içeriği; arayüz hesap yapmaz, yalnızca gösterir.</summary>
public class IstatistikOzeti
{
    public IstatistikDonemi Donem { get; init; }
    public TarihAraligi Aralik { get; init; }

    public required DonemKarsilastirmasi Kesilen { get; init; }

    /// <summary>
    /// Dönemde kesilen faturaların bugüne kadar ödenen kısmı. Ödeme tarihi saklanmadığı için
    /// "bu dönemde kasaya giren para" değildir; ekranda da "Bu faturalardan ödenen" diye adlandırılır.
    /// </summary>
    public required DonemKarsilastirmasi Odenen { get; init; }

    public decimal Kalan => Kesilen.Simdiki - Odenen.Simdiki;
    public int FaturaSayisi { get; init; }

    public required DonemKarsilastirmasi Muayene { get; init; }
    public required DonemKarsilastirmasi YeniHasta { get; init; }

    public List<ParaDilimi> ParaDilimleri { get; init; } = new();

    /// <summary>Dönemde muayene edilen farklı hastalar, türlerine göre (aynı hasta bir kez sayılır).</summary>
    public List<GrafikSatiri> TureGoreHasta { get; init; } = new();

    /// <summary>En sık yapılan işlemler (ilaçlar hariç): kaç kez yapıldığı.</summary>
    public List<GrafikSatiri> EnSikIslemler { get; init; } = new();

    /// <summary>Hekime göre muayene; toplamı <see cref="Muayene"/> sayısına eşittir.</summary>
    public List<GrafikSatiri> HekimeGoreMuayene { get; init; } = new();
}
