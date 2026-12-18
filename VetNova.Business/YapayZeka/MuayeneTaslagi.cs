namespace VetNova.Business;

/// <summary>Yapay zekanın muayene için hazırladığı taslak. Hekim onaylamadan kaydedilmez.</summary>
public class MuayeneTaslagi
{
    /// <summary>Anamnez, Bulgular, Ön tanı, Tedavi, Plan başlıklı düzenli tıbbi kayıt.</summary>
    public string TibbiKayit { get; init; } = string.Empty;

    /// <summary>Sahibe gidecek, tıbbi terim içermeyen sade mesaj.</summary>
    public string SahipMesaji { get; init; } = string.Empty;

    /// <summary>Önce kodun kesin olarak bulduğu uyarılar, sonra yapay zekanın eklediği uyarılar.</summary>
    public List<KlinikUyari> Uyarilar { get; init; } = new();

    /// <summary>Taslağı hangi sağlayıcının hazırladığı (ekranda ve raporda belirtmek için).</summary>
    public string Saglayici { get; init; } = string.Empty;

    /// <summary>Ekranda cevabın yanında görünen kısa kaynak: "Yerel yapay zeka" ya da "Gemini (yedek)".</summary>
    public string Kaynak { get; init; } = string.Empty;
}

public enum UyariTuru
{
    AlerjiCakismasi,
    TekrarlayanSikayet,
    Diger,
}

/// <summary>Muayene ekranındaki yapay zeka panelinde gösterilen tek bir uyarı.</summary>
public class KlinikUyari
{
    public UyariTuru Tur { get; init; }
    public string Mesaj { get; init; } = string.Empty;

    /// <summary>
    /// true: uyarıyı kod kesin kurallarla buldu (yapay zeka çalışmasa da çıkar).
    /// false: uyarıyı yapay zeka ekledi (hekim doğrulamalı).
    /// </summary>
    public bool KuralKaynakli { get; init; }

    public override string ToString() => Mesaj;
}
