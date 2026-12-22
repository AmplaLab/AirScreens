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
}
