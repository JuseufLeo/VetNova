namespace VetNova.UI;

/// <summary>
/// Ana pencerenin boyutunu ekrana uydurur. Küçük ekranda ya da %125 ölçekte kullanılabilir alan
/// (görev çubuğu hariç) tasarımdaki en küçük boyuttan dar olabilir; o zaman alan kadarı kullanılır.
/// </summary>
public static class PencereBoyutu
{
    /// <summary>Tasarımın rahat sığdığı en küçük boyut.</summary>
    public static readonly Size TasarimEnKucuk = new(1100, 700);

    /// <summary>İstenen boyut, kullanılabilir alanı aşıyorsa alan kadarına iner.</summary>
    public static Size Sigdir(Size istenen, Size alan)
        => new(Math.Min(istenen.Width, alan.Width), Math.Min(istenen.Height, alan.Height));

    /// <summary>Pencereyi alana sığdırır; dışarı taşan kenarı içeri alır.</summary>
    public static Rectangle Sigdir(Rectangle pencere, Rectangle alan)
    {
        var boyut = Sigdir(pencere.Size, alan.Size);
        return new Rectangle(
            Math.Clamp(pencere.X, alan.Left, alan.Right - boyut.Width),
            Math.Clamp(pencere.Y, alan.Top, alan.Bottom - boyut.Height),
            boyut.Width, boyut.Height);
    }
}
