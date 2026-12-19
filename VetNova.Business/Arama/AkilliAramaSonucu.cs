namespace VetNova.Business;

public enum AramaDurumu
{
    Anlasildi,      // Süzgeç çıktı (sonuç boş olabilir)
    Anlasilmadi,    // Hiçbir ölçüt çıkmadı: sonuç yerine örnek cümleler gösterilir
    KelimeAramasi,  // Yapay zeka cevap vermedi: cümlenin kelimeleriyle normal arama yapıldı
}

/// <summary>Akıllı aramanın ekranda gösterilecek sonucu.</summary>
public sealed record AkilliAramaSonucu
{
    public const string SonucYok = "Bu ölçütlere uyan kayıt yok";

    /// <summary>Cümle anlaşılmayınca ekranda tıklanabilir olarak gösterilen örnekler.</summary>
    public static readonly IReadOnlyList<string> OrnekCumleler =
        ["geçen ay kusma şikayetiyle gelen kediler", "ödenmemiş faturası olan hastalar", "aşısı geciken köpekler"];

    public required AramaDurumu Durum { get; init; }
    public AramaSuzgeci Suzgec { get; init; } = new();
    public IReadOnlyList<HastaListesiSatiri> Satirlar { get; init; } = [];

    /// <summary>Kelime aramasında aranan kelimeler (Suzgec o zaman yalnızca kişi ölçütlerini taşır).</summary>
    public IReadOnlyList<string> Kelimeler { get; init; } = [];

    /// <summary>"Anlaşılmadı: iki kez" yazısı için; arama yine de anlaşılan ölçütlerle yapılmıştır.</summary>
    public IReadOnlyList<string> Anlasilmayanlar { get; init; } = [];

    /// <summary>"Yerel yapay zeka" / "Gemini (yedek)"; yapay zekaya sorulmadıysa null.</summary>
    public string? Kaynak { get; init; }

    /// <summary>Kelime aramasına neden dönüldüğü.</summary>
    public string? Aciklama { get; init; }
}
