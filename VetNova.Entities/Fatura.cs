namespace VetNova.Entities;

/// <summary>
/// Bir muayenenin faturası (muayene başına en fazla bir fatura).
/// Ödenen tutar ve durum dışarıdan doğrudan değiştirilemez; sadece <see cref="OdemeAl"/> ile güncellenir.
/// Böylece "ödenen, toplamdan fazla" gibi tutarsız bir fatura oluşamaz (kapsülleme).
/// </summary>
public class Fatura : BaseEntity
{
    private decimal _toplam;

    public int MuayeneId { get; set; }
    public Muayene Muayene { get; set; } = null!;

    public DateTime Tarih { get; set; } = DateTime.Now;

    public decimal Toplam
    {
        get => _toplam;
        set
        {
            Dogrula.NegatifOlamaz(value, "Toplam");
            if (value < Odenen)
                throw new GecersizVeriException("Toplam", "Fatura toplamı, şimdiye kadar ödenen tutardan az olamaz.");
            _toplam = value;
            DurumGuncelle();
        }
    }

    public decimal Odenen { get; private set; }

    public FaturaDurumu Durum { get; private set; } = FaturaDurumu.Odenmedi;

    /// <summary>Henüz ödenmemiş tutar.</summary>
    public decimal Kalan => Toplam - Odenen;

    /// <summary>
    /// Ekranda ve PDF'te görünen fatura numarası (ör. "VN-2026-000042"). Ayrı bir sütun olarak saklanmaz;
    /// yılı ve veritabanı numarasından üretilir, böylece iki faturanın numarası asla çakışmaz.
    /// </summary>
    public string FaturaNo => NumaraUret(Tarih, Id);

    public static string NumaraUret(DateTime tarih, int id) => $"VN-{tarih.Year}-{id:D6}";

    /// <summary>Ödeme alır. Tutar 0'dan büyük olmalı ve kalan borcu aşmamalıdır.</summary>
    public void OdemeAl(decimal tutar)
    {
        OdemeTutariniDogrula(tutar, Kalan);
        Odenen += tutar;
        DurumGuncelle();
    }

    /// <summary>
    /// Ödeme tutarı kuralı tek yerde: 0'dan büyük olmalı, kalan borcu aşmamalı.
    /// Ekran da onay sormadan önce bunu çağırır; böylece hatalı tutar için boşuna onay sorulmaz.
    /// </summary>
    public static void OdemeTutariniDogrula(decimal tutar, decimal kalan)
    {
        Dogrula.Pozitif(tutar, "Ödeme tutarı");
        if (tutar > kalan)
            throw new GecersizVeriException("Ödeme tutarı", $"Ödeme tutarı kalan borçtan ({kalan:N2} TL) fazla olamaz.");
    }

    private void DurumGuncelle()
    {
        if (Odenen == 0)
            Durum = Toplam == 0 ? FaturaDurumu.Odendi : FaturaDurumu.Odenmedi;
        else
            Durum = Odenen >= Toplam ? FaturaDurumu.Odendi : FaturaDurumu.KismenOdendi;
    }
}
