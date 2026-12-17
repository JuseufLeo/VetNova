namespace VetNova.UI;

/// <summary>Ana penceredeki ekranlar (sol menüdeki sırayla).</summary>
public enum EkranTuru
{
    AnaEkran,
    Hastalar,
    Takvim,
    Muayene,
    Asilar,
    Faturalar,
    Raporlar,
}

/// <summary>
/// Ekranlar arası geçişi yönetir. Her ekran ilk açıldığında bir kez oluşturulur ve saklanır
/// (Dictionary); sonraki geçişlerde aynı ekran yeniden kullanılır, yalnızca verisi yenilenir.
/// </summary>
public class EkranYoneticisi
{
    private readonly Control _kapsayici;
    private readonly Dictionary<EkranTuru, Func<EkranTemeli>> _olusturucular;
    private readonly Dictionary<EkranTuru, EkranTemeli> _acilanlar = new();

    public EkranYoneticisi(Control kapsayici, Dictionary<EkranTuru, Func<EkranTemeli>> olusturucular)
    {
        _kapsayici = kapsayici;
        _olusturucular = olusturucular;
    }

    public EkranTuru? Gecerli { get; private set; }

    /// <summary>Daha önce açılmış bir ekran (açılmadıysa null).</summary>
    public EkranTemeli? Getir(EkranTuru tur) => _acilanlar.GetValueOrDefault(tur);

    /// <summary>Ekran değiştiğinde (ör. pencere başlığını güncellemek için).</summary>
    public event Action<EkranTemeli>? EkranDegisti;

    public async Task GosterAsync(EkranTuru tur)
    {
        if (!_acilanlar.TryGetValue(tur, out var ekran))
        {
            ekran = _olusturucular[tur]();
            _acilanlar[tur] = ekran;
            _kapsayici.Controls.Add(ekran);
        }

        // Yeni ekran öne alınır, diğerleri gizlenir (kapatılmaz; geri dönünce bekleme olmaz).
        _kapsayici.SuspendLayout();
        foreach (var (digerTur, digerEkran) in _acilanlar)
            digerEkran.Visible = digerTur == tur;
        ekran.BringToFront();
        _kapsayici.ResumeLayout();

        Gecerli = tur;
        EkranDegisti?.Invoke(ekran);
        await ekran.YenileAsync();
    }
}
