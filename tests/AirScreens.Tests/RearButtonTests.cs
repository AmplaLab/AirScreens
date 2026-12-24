using AirScreens;

namespace AirScreens.Tests;

public class RearButtonTests
{
    const byte Down = 0xA5, Up = 0x00, WithA = 0xA0, WithB = 0x3E;
    const int F9 = 0x78, Esc = 0x1B;
    const ushort A = 0x1000, RB = 0x0200;

    [Fact]
    public void UmToque_ArmaPorTresSegundos()
    {
        var r = new RearButton();
        r.Asus(Down, 0); Assert.False(r.Active(50));
        r.Asus(Up, 100);
        Assert.True(r.Active(200));
        Assert.True(r.Active(100 + RearButton.ArmMs - 1));
        Assert.False(r.Active(100 + RearButton.ArmMs));
        Assert.Null(r.Take());
    }

    [Fact]
    public void DoisToques_Recentraliza_ENaoFicaArmado()
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(Up, 100); r.Asus(Down, 300); r.Asus(Up, 400);
        Assert.Equal(PadAction.Recenter, r.Take());
        Assert.Null(r.Take());
        Assert.False(r.Active(450));
    }

    [Fact]
    public void ToquesEspacados_NaoRecentraliza()
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(Up, 100); r.Asus(Down, 1_500); r.Asus(Up, 1_600);
        Assert.Null(r.Take());
        Assert.True(r.Active(1_700));
    }

    [Theory] // segurando o de trás, o Ally manda um código próprio no lugar do A e do B
    [InlineData(WithA, PadAction.Recenter)]
    [InlineData(WithB, PadAction.PointerToLooked)]
    public void SeguraEAperta_AeB(byte codigo, PadAction esperado)
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(codigo, 200); r.Asus(Up, 400);
        Assert.Equal(esperado, r.Take());
        Assert.False(r.Active(450)); // já usado: não arma ao soltar
    }

    [Fact]
    public void OutroBotaoDaAsus_SemOdeTras_NaoFazNada()
    {
        var r = new RearButton();
        r.Asus(0xA6, 0); r.Asus(Up, 50);
        Assert.False(r.Active(60));
        Assert.Null(r.Take());
    }

    [Fact]
    public void Usado_Desarma()
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(Up, 100);
        r.Used(PadAction.Snapshot, 150);
        Assert.False(r.Active(200));
    }

    [Fact]
    public void Ajuste_UmToqueValeParaVariosApertos_EnquantoNaoPararPorTresSegundos()
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(Up, 100);
        r.Used(PadAction.Bigger, 2_000);
        Assert.True(r.Active(4_500));      // o prazo recomeçou no aperto
        r.Used(PadAction.Bigger, 4_500);
        Assert.True(r.Active(7_400));
        Assert.False(r.Active(4_500 + RearButton.ArmMs));
    }

    [Fact]
    public void Ajuste_DepoisDeRecentralizar_Desarma()
    {
        var r = new RearButton();
        r.Asus(Down, 0); r.Asus(Up, 100);
        r.Used(PadAction.Bigger, 1_000);
        r.Used(PadAction.Recenter, 1_500);
        Assert.False(r.Active(1_600));
    }

    [Theory]
    [InlineData(PadAction.Bigger, true)] [InlineData(PadAction.Smaller, true)] [InlineData(PadAction.Apart, true)] [InlineData(PadAction.Together, true)]
    [InlineData(PadAction.Higher, true)] [InlineData(PadAction.Lower, true)] [InlineData(PadAction.Curve, true)]
    [InlineData(PadAction.NextMode, true)] [InlineData(PadAction.PreviousMode, true)]
    [InlineData(PadAction.Exit, false)] [InlineData(PadAction.OnlyGlasses, false)] [InlineData(PadAction.Snapshot, false)]
    public void SoOsAjustesRepetem(PadAction a, bool repete) => Assert.Equal(repete, RearButton.Repeats(a));

    [Fact]
    public void TresSetasDepoisDeUmToque_TresZooms()
    {
        const ushort Seta = 0x0001;
        var r = new RearButton(); var c = new GamepadChords(); int zooms = 0; long t = 0;
        r.Asus(Down, 0); r.Asus(Up, 50);
        foreach (var b in new ushort[] { 0, 0, Seta, Seta, 0, Seta, 0, Seta, 0 })
            foreach (var a in c.Update(b, r.Active(t += 400)).ToList()) { zooms++; r.Used(a, t); }
        Assert.Equal(3, zooms);
    }

    [Fact]
    public void TeclaF_NoBotaoDeTras_SeguraEToca()
    {
        var r = new RearButton();
        r.Key(F9, true, 0); r.Key(F9, true, 30);
        Assert.True(r.Active(50)); // com tecla própria o Ally não bloqueia os outros: vale segurar
        r.Used(PadAction.Recenter, 55);
        Assert.True(r.Active(60)); // continua segurando: outro toque vale de novo
        r.Key(F9, false, 100);
        Assert.False(r.Active(110));
        r.Key(F9, true, 5_000); r.Key(F9, false, 5_100);
        Assert.True(r.Active(5_200));
    }

    [Fact]
    public void Esc_DoModoDesktop_NaoConta()
    {
        var r = new RearButton();
        r.Key(Esc, true, 0); r.Key(Esc, false, 100);
        Assert.False(r.Active(150));
    }

    [Fact]
    public void Atalho_ComODeTrasAtivo()
    {
        var c = new GamepadChords(); var all = new List<PadAction>();
        foreach (var (b, rear) in new (ushort, bool)[] { (A, false), (0, false), (0, true), (A, true), (0, true), (RB, true), (0, false), (RB, false) })
            all.AddRange(c.Update(b, rear));
        Assert.Equal(new[] { PadAction.Recenter, PadAction.NextMode }, all);
    }
}