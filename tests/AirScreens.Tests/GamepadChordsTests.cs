using AirScreens;

namespace AirScreens.Tests;

public class GamepadChordsTests
{
    const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Menu = 0x0010, View = 0x0020, A = 0x1000, B = 0x2000;
    const ushort Combo = View | Menu;

    static List<PadAction> Run(params ushort[] frames)
    {
        var c = new GamepadChords(); var all = new List<PadAction>();
        foreach (var f in frames) all.AddRange(c.Update(f));
        return all;
    }

    [Fact] public void SemCombo_NadaAcontece() => Assert.Empty(Run(0, A, 0, Up, 0, View, View | Up, Menu | Right));
    [Fact] public void Combo_A_Recentraliza() => Assert.Equal(new[] { PadAction.Recenter }, Run(0, Combo, Combo | A, Combo | A, Combo));
    [Fact] public void Combo_B_MouseNaTelaOlhada() => Assert.Equal(new[] { PadAction.PointerToLooked }, Run(Combo, Combo | B));
    [Fact] public void Combo_Direcional() => Assert.Equal(
        new[] { PadAction.Bigger, PadAction.Smaller, PadAction.Apart, PadAction.Together },
        Run(Combo, Combo | Up, Combo, Combo | Down, Combo, Combo | Right, Combo, Combo | Left));
    [Fact] public void CadaToqueContaUmaVez() => Assert.Equal(
        new[] { PadAction.Bigger, PadAction.Bigger },
        Run(Combo, Combo | Up, Combo | Up, Combo | Up, Combo, Combo | Up));
    [Fact] public void BotaoJaSeguradoAntesDoCombo_NaoConta() => Assert.Empty(Run(Up, Up | View, Up | Combo, Combo));

    const ushort L3 = 0x0040, R3 = 0x0080, LB = 0x0100, RB = 0x0200, X = 0x4000, Y = 0x8000;

    [Fact] public void Combo_TodasAsFuncoesTemBotao() => Assert.Equal(
        new[] { PadAction.OnlyGlasses, PadAction.Snapshot, PadAction.PreviousMode, PadAction.NextMode, PadAction.Curve, PadAction.Exit,
                PadAction.Lower, PadAction.Higher },
        Run(Combo, Combo | X, Combo, Combo | Y, Combo, Combo | LB, Combo, Combo | RB, Combo, Combo | L3, Combo, Combo | R3,
            Combo, Combo | GamepadChords.LT, Combo, Combo | GamepadChords.RT));

    [Fact] public void TodaAcaoTemUmBotao() => Assert.Equal(
        Enum.GetValues<PadAction>().OrderBy(a => a), GamepadChords.Actions.OrderBy(a => a));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, 0, 0)]                      // encostar de leve não conta
    [InlineData(200, 0, GamepadChords.LT)]
    [InlineData(0, 255, GamepadChords.RT)]
    public void Gatilhos_ViramBotoes(int lt, int rt, int esperado) => Assert.Equal((ushort)esperado, GamepadChords.Triggers((byte)lt, (byte)rt));
}

public class ModePickerTests
{
    [Fact]
    public void DoisToques_TrocaUmaVezSo_DepoisDaPausa()
    {
        var p = new ModePicker();
        Assert.Equal(ScreenMode.Duas, p.Press(+1, ScreenMode.Uma, 0));
        Assert.Equal(ScreenMode.Tres, p.Press(+1, ScreenMode.Uma, 500));
        Assert.Null(p.Due(1_000));
        Assert.Equal(ScreenMode.Tres, p.Due(500 + ModePicker.PauseMs));
        Assert.Null(p.Due(60_000)); // só uma vez
    }

    [Fact]
    public void DaAVolta()
    {
        Assert.Equal(ScreenMode.Larga, new ModePicker().Press(-1, ScreenMode.Uma, 0));
        Assert.Equal(ScreenMode.Uma, new ModePicker().Press(+1, ScreenMode.Larga, 0));
    }
}