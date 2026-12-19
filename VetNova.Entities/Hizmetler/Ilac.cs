namespace VetNova.Entities;

/// <summary>İlaç: kaç adet verildiyse o kadar ücretlendirilir.</summary>
public class Ilac : Hizmet
{
    public override string TurAdi => "İlaç";

    public override string UcretSekli => "Adetle çarpılır";

    /// <summary>Örn. birim fiyatı 120 TL olan ilaçtan 3 adet → 360 TL.</summary>
    public override decimal FiyatHesapla(int adet)
        => BirimFiyat * Dogrula.EnAz(adet, 1, "Adet");
}
