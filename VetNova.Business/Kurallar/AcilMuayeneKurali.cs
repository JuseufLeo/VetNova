using System.Linq.Expressions;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Randevusuz (acil) muayenenin ne zaman "açık" sayıldığını tek yerde tanımlar. Randevulu muayenede bu bilgi randevunun
/// durumundadır; acil muayenenin randevusu olmadığı için tanısına ve faturasına bakılır.
/// </summary>
public static class AcilMuayeneKurali
{
    /// <summary>Veritabanı sorgusunda kullanılan hali (EF Core bunu SQL'e çevirir).</summary>
    public static readonly Expression<Func<Muayene, bool>> Acik = m => m.RandevuId == null && m.Tani == null && m.Fatura == null;

    /// <summary>Tanısı yazılan ya da faturası kesilen acil muayene bitmiş sayılır ve bekleyenler listesinden düşer.</summary>
    public static bool BitmisSayilir(int? randevuId, string? tani, bool faturaVar)
        => randevuId is null && (!string.IsNullOrWhiteSpace(tani) || faturaVar);
}
