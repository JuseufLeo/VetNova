using System.Drawing;
using VetNova.UI;

namespace VetNova.Tests;

/// <summary>Pencerenin en küçük boyutu ekranın kullanılabilir alanını (görev çubuğu hariç) aşmamalı.</summary>
public class PencereBoyutuTestleri
{
    [Theory]
    [InlineData(1920, 1032, 1100, 700)] // Full HD: tasarım boyutu aynen kalır
    [InlineData(1280, 672, 1100, 672)]  // 1280x720, görev çubuğu 48
    [InlineData(1366, 708, 1100, 700)]  // 1366x768, %125 ölçekte görev çubuğu 60
    [InlineData(1024, 552, 1024, 552)]  // Hem dar hem kısa
    public void En_kucuk_boyut_kullanilabilir_alani_asmaz(int alanEn, int alanBoy, int en, int boy)
        => Assert.Equal(new Size(en, boy), PencereBoyutu.Sigdir(PencereBoyutu.TasarimEnKucuk, new Size(alanEn, alanBoy)));

    [Fact]
    public void Tasan_pencere_kuculur_ve_iceri_alinir()
    {
        // İkinci ekran solda (eksi koordinat) olsa da pencere o ekranın içinde kalır.
        var alan = new Rectangle(-1280, 0, 1280, 672);

        Assert.Equal(alan, PencereBoyutu.Sigdir(new Rectangle(-1400, -20, 1440, 900), alan));
        Assert.Equal(new Rectangle(-1100, 0, 1100, 672), PencereBoyutu.Sigdir(new Rectangle(-500, 300, 1100, 700), alan));
    }

    [Fact]
    public void Sigan_pencereye_dokunulmaz()
    {
        var pencere = new Rectangle(100, 50, 1440, 900);
        Assert.Equal(pencere, PencereBoyutu.Sigdir(pencere, new Rectangle(0, 0, 1920, 1032)));
    }
}
