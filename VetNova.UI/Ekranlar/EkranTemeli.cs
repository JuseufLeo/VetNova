using DevExpress.XtraEditors;

namespace VetNova.UI;

/// <summary>
/// Ana penceredeki tüm ekranların (ana ekran, hasta kartı, takvim, muayene...) ortak atası.
/// Soyut sınıftır: her ekran kendi başlığını ve verisini nasıl yenileyeceğini kendisi belirler (çok biçimlilik).
/// Ana pencere ekranları yalnızca bu sınıf üzerinden tanır.
/// </summary>
public abstract class EkranTemeli : XtraUserControl
{
    protected EkranTemeli()
    {
        Dock = DockStyle.Fill;
        BackColor = Tema.Zemin;
        Padding = new Padding(24);
    }

    /// <summary>Pencere başlığında ve menü ipucunda görünen ad (ör. "Randevu takvimi").</summary>
    public abstract string Baslik { get; }

    /// <summary>
    /// Ekran her gösterildiğinde çağrılır; ekran verilerini servislerden yeniden okur.
    /// Varsayılan: bir şey yapmaz. Veri gösteren ekranlar bunu ezer.
    /// </summary>
    public virtual Task YenileAsync() => Task.CompletedTask;

    /// <summary>
    /// Uygulama kapanırsa kaybolacak bir şey varsa kullanıcıya gösterilecek uyarı; yoksa null (sormadan kapanır).
    /// Varsayılan: null. Kaydedilmemiş yazı tutan ekranlar bunu ezer.
    /// </summary>
    public virtual string? KapanisUyarisi => null;
}
