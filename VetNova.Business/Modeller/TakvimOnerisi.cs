namespace VetNova.Business;

/// <summary>Takvimdeki "Öneri" kartı: kısa metin ve tıklanınca yeni randevu formunu açan boş saatler.</summary>
public record TakvimOnerisi(string Metin, IReadOnlyList<DateTime> BosSaatler);
