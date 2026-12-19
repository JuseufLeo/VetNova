namespace VetNova.Entities;

/// <summary>
/// Varlıkların property'lerinde kullanılan ortak doğrulama yardımcıları.
/// Kural bozulursa anlaşılır Türkçe mesajlı <see cref="GecersizVeriException"/> fırlatır.
/// </summary>
internal static class Dogrula
{
    // AsyncLocal: sabitlenen gün yalnızca o işlem akışında geçerlidir; aynı anda çalışan başka kodu etkilemez.
    private static readonly AsyncLocal<DateTime?> SabitBugun = new();

    /// <summary>
    /// Örnek veri ileri bir güne göre kurulurken (sunum günü testi) "bugün"ü geçici olarak sabitler.
    /// Uygulamada kullanılmaz; dönen nesne kapatılınca gerçek güne dönülür.
    /// </summary>
    public static IDisposable BugunuSabitle(DateTime bugun)
    {
        SabitBugun.Value = bugun.Date;
        return new SabitlemeyiKaldir();
    }

    private sealed class SabitlemeyiKaldir : IDisposable
    {
        public void Dispose() => SabitBugun.Value = null;
    }

    /// <summary>Boş bırakılamayan metin. Baştaki/sondaki boşlukları temizler.</summary>
    public static string Zorunlu(string? deger, string alanAdi)
    {
        if (string.IsNullOrWhiteSpace(deger))
            throw new GecersizVeriException(alanAdi, $"{alanAdi} boş bırakılamaz.");
        return deger.Trim();
    }

    /// <summary>İsteğe bağlı metin. Boşsa null olarak saklanır.</summary>
    public static string? Istege(string? deger)
        => string.IsNullOrWhiteSpace(deger) ? null : deger.Trim();

    /// <summary>İsteğe bağlı e-posta. Girilmişse "ad@alan" biçiminde olmalıdır.</summary>
    public static string? Eposta(string? deger)
    {
        var temiz = Istege(deger);
        if (temiz is null)
            return null;

        int at = temiz.IndexOf('@');
        if (at <= 0 || at != temiz.LastIndexOf('@') || at == temiz.Length - 1 || temiz.Contains(' '))
            throw new GecersizVeriException("E-posta", "E-posta adresi geçerli değil (ör. ornek@mail.com).");
        return temiz;
    }

    /// <summary>0'dan büyük olması gereken sayı.</summary>
    public static decimal Pozitif(decimal deger, string alanAdi)
    {
        if (deger <= 0)
            throw new GecersizVeriException(alanAdi, $"{alanAdi} 0'dan büyük olmalıdır.");
        return deger;
    }

    /// <summary>Boş bırakılabilen ama girilirse 0'dan büyük olması gereken sayı.</summary>
    public static decimal? PozitifVeyaBos(decimal? deger, string alanAdi)
        => deger is null ? null : Pozitif(deger.Value, alanAdi);

    /// <summary>Negatif olamayan sayı (fiyat, tutar gibi).</summary>
    public static decimal NegatifOlamaz(decimal deger, string alanAdi)
    {
        if (deger < 0)
            throw new GecersizVeriException(alanAdi, $"{alanAdi} negatif olamaz.");
        return deger;
    }

    /// <summary>En az belirtilen değerde olması gereken tam sayı.</summary>
    public static int EnAz(int deger, int enAz, string alanAdi)
    {
        if (deger < enAz)
            throw new GecersizVeriException(alanAdi, $"{alanAdi} en az {enAz} olmalıdır.");
        return deger;
    }

    /// <summary>Boş bırakılabilen ama girilirse 0'dan büyük olması gereken tam sayı.</summary>
    public static int? PozitifVeyaBos(int? deger, string alanAdi)
        => deger is null ? null : EnAz(deger.Value, 1, alanAdi);

    /// <summary>Gelecekte olamayan tarih (doğum tarihi gibi). Boş bırakılabilir.</summary>
    public static DateTime? GelecekteOlamaz(DateTime? deger, string alanAdi)
    {
        if (deger is not null && deger.Value.Date > (SabitBugun.Value ?? DateTime.Today))
            throw new GecersizVeriException(alanAdi, $"{alanAdi} bugünden sonra olamaz.");
        return deger;
    }
}
