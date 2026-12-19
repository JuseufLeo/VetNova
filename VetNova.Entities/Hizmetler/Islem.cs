namespace VetNova.Entities;

/// <summary>İşlem (muayene, röntgen, pansuman...): adetten bağımsız sabit ücretlidir.</summary>
public class Islem : Hizmet
{
    public override string TurAdi => "İşlem";

    public override string UcretSekli => "Sabit ücret";

    /// <summary>Örn. röntgen 800 TL; adet kaç olursa olsun ücret 800 TL.</summary>
    public override decimal FiyatHesapla(int adet)
    {
        Dogrula.EnAz(adet, 1, "Adet");
        return BirimFiyat;
    }
}
