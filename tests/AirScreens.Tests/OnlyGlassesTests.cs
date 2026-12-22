using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class OnlyGlassesTests
{
    static readonly string[] Virtuais = { @"\\.\DISPLAY7", @"\\.\DISPLAY8", @"\\.\DISPLAY9" };

    [Fact]
    public void ToTurnOff_ApagaSoAsFisicas()
    {
        var ligadas = new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY5", @"\\.\DISPLAY3", @"\\.\DISPLAY7", @"\\.\DISPLAY8", @"\\.\DISPLAY9" };
        var r = MonitorArrangement.ToTurnOff(ligadas, Virtuais, @"\\.\display3");
        Assert.Equal(new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY5" }, r);
    }

    [Fact]
    public void ToTurnOff_SemOutrasTelas_NadaParaApagar()
    {
        var r = MonitorArrangement.ToTurnOff(new[] { @"\\.\DISPLAY3", @"\\.\DISPLAY7" }, new[] { @"\\.\DISPLAY7" }, @"\\.\DISPLAY3");
        Assert.Empty(r);
    }

    [Fact]
    public void MergePositions_GuardaATelaApagada()
    {
        var antes = new Dictionary<string, int[]> { [@"\\.\DISPLAY1"] = new[] { 0, 1080 }, [@"\\.\DISPLAY5"] = new[] { -1920, 0 } };
        var agora = new Dictionary<string, int[]> { [@"\\.\DISPLAY5"] = new[] { -1920, 200 } };
        var r = MonitorArrangement.MergePositions(antes, agora);
        Assert.Equal(new[] { 0, 1080 }, r[@"\\.\DISPLAY1"]);   // apagada: mantém
        Assert.Equal(new[] { -1920, 200 }, r[@"\\.\DISPLAY5"]); // mexida: vale a nova
    }

    [Fact]
    public void MergePositions_SemAnterior_UsaANova()
    {
        var agora = new Dictionary<string, int[]> { [@"\\.\DISPLAY5"] = new[] { 1, 2 } };
        Assert.Equal(new[] { 1, 2 }, MonitorArrangement.MergePositions(null, agora)[@"\\.\DISPLAY5"]);
    }

    [Theory]
    [InlineData(new[] { 24, 30, 60, 144, 240 }, 120, 144)] // Parsec: não tem 120, a menor acima é 144
    [InlineData(new[] { 24, 30, 60, 120, 144 }, 120, 120)]
    [InlineData(new[] { 60 }, 120, 60)]                   // só 60: fica 60
    [InlineData(new[] { 24, 30, 60, 144, 240 }, 60, 60)]  // óculos a 60: telas a 60
    public void PickVirtualRate(int[] taxas, int oculos, int esperado) =>
        Assert.Equal(esperado, MonitorArrangement.PickVirtualRate(taxas, oculos));

    [Fact]
    public void PickVirtualRate_SemLista_60() => Assert.Equal(60, MonitorArrangement.PickVirtualRate(Array.Empty<int>(), 120));
}

public class OnlyGlassesProtectTests
{
    [Fact]
    public void ToTurnOff_NaoApagaOQueDeveFicar()
    {
        var ligadas = new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY3", @"\\.\DISPLAY4", @"\\.\DISPLAY7" };
        // DISPLAY4: tela virtual que sobrou de outra execução (placa da Parsec)
        var r = MonitorArrangement.ToTurnOff(ligadas, new[] { @"\\.\DISPLAY7" }, @"\\.\DISPLAY3", keep: n => n == @"\\.\DISPLAY4");
        Assert.Equal(new[] { @"\\.\DISPLAY1" }, r);
    }

    [Fact]
    public void Guard_OculosCaiDuasVezesLogoDepois_Desiste()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(0); Assert.True(g.Lost(5_000));    // 1ª queda rápida: ainda tenta
        g.TurnedOff(6_000); Assert.False(g.Lost(11_000)); // 2ª seguida: desiste
        Assert.True(g.GaveUp);
    }

    [Fact]
    public void Guard_UsoNormal_NaoDesiste()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(0); Assert.True(g.Lost(5_000));       // tirou o óculos logo
        g.TurnedOff(10_000); Assert.True(g.Lost(600_000)); // depois usou 10 min: zera
        g.TurnedOff(610_000); Assert.True(g.Lost(612_000));
        Assert.False(g.GaveUp);
    }

    [Fact]
    public void Guard_Reset_VoltaATentar()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(0); g.Lost(1_000); g.TurnedOff(2_000); g.Lost(3_000);
        Assert.True(g.GaveUp);
        g.Reset();
        Assert.False(g.GaveUp);
    }
}

public class OnlyGlassesUserTests
{
    [Fact]
    public void ReenabledByUser_TelaApagadaQueVoltouSozinha()
    {
        var apagadas = new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY5" };
        var ligadas = new[] { @"\\.\display1", @"\\.\DISPLAY3", @"\\.\DISPLAY7" };
        Assert.Equal(new[] { @"\\.\DISPLAY1" }, MonitorArrangement.ReenabledByUser(apagadas, ligadas));
    }

    [Fact]
    public void ReenabledByUser_NadaVoltou() =>
        Assert.Empty(MonitorArrangement.ReenabledByUser(new[] { @"\\.\DISPLAY1" }, new[] { @"\\.\DISPLAY3" }));
}
