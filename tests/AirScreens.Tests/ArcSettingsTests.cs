using AirScreens;

public class ArcSettingsTests
{
    [Fact]
    public void Padrao_TamanhoEEspacoDeHoje()
    {
        var s = new ArcSettings();
        Assert.Equal(38.5f, s.WidthDeg);
        Assert.Equal(44f, s.SpacingDeg, 3);
    }

    [Fact]
    public void Maior_AumentaDoisGrausAteSetenta()
    {
        Assert.Equal(40.5f, new ArcSettings().Bigger().WidthDeg, 3);
        Assert.Equal(70f, new ArcSettings { WidthDeg = 69.5f }.Bigger().WidthDeg, 3);
    }

    [Fact]
    public void Menor_DiminuiDoisGrausAteVinte()
    {
        Assert.Equal(36.5f, new ArcSettings().Smaller().WidthDeg, 3);
        Assert.Equal(20f, new ArcSettings { WidthDeg = 21f }.Smaller().WidthDeg, 3);
    }

    [Fact]
    public void Afastar_EJuntar_MudamSoOEspaco_EntreZeroETrinta()
    {
        var s = new ArcSettings();
        Assert.Equal(7.5f, s.Apart().GapDeg, 3);
        Assert.Equal(s.WidthDeg, s.Apart().WidthDeg);
        Assert.Equal(3.5f, s.Together().GapDeg, 3);
        Assert.Equal(0f, new ArcSettings { GapDeg = 1f }.Together().GapDeg, 3);
        Assert.Equal(30f, new ArcSettings { GapDeg = 29f }.Apart().GapDeg, 3);
    }

    [Fact]
    public void Tela_MaiorMantemOEspacoEntreElas()
    {
        var s = new ArcSettings().Bigger();
        Assert.Equal(s.WidthDeg + 5.5f, s.SpacingDeg, 3);
    }
}
