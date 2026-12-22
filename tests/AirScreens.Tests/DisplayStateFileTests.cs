using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class DisplayStateFileTests
{
    [Fact]
    public void SalvarECarregar_MesmosDados()
    {
        var path = Path.Combine(Path.GetTempPath(), $"airscreens-teste-{Guid.NewGuid():N}.json");
        try
        {
            var s = new DisplayState(new[]
            {
                new MonitorInfo(@"\\.\DISPLAY1", new Rectangle(0, 528, 1920, 1080), true, 165),
                new MonitorInfo(@"\\.\DISPLAY3", new Rectangle(1920, 0, 1920, 1080), false, 60),
            });
            s.SaveTo(path);
            var l = DisplayState.Load(path)!;
            Assert.Equal(s.Monitors, l.Monitors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Load_ArquivoInexistente_Nulo()
    {
        Assert.Null(DisplayState.Load(Path.Combine(Path.GetTempPath(), "nao-existe-airscreens.json")));
    }
}

public class DisplayStateLeftoverTests
{
    [Fact]
    public void RestoreLeftover_ArquivoEstragado_ApagaSemMexer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"airscreens-estragado-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ isto não é json");
        Assert.False(DisplayState.RestoreLeftover(path));
        Assert.False(File.Exists(path));
    }
}

public class DisplayStateCompareTests
{
    static DisplayState S(params MonitorInfo[] m) => new(m);
    static readonly MonitorInfo Note = new(@"\\.\DISPLAY1", new System.Drawing.Rectangle(0, 0, 1920, 1080), true, 165);
    static readonly MonitorInfo Oculos = new(@"\\.\DISPLAY3", new System.Drawing.Rectangle(1920, 0, 1920, 1080), false, 60);

    [Fact]
    public void SameLayout_MesmasPosicoesEPrincipal()
    {
        Assert.True(S(Note, Oculos).SameLayout(S(Note, Oculos with { Hz = 120 })));
    }

    [Fact]
    public void SameLayout_PrincipalTrocada_Falso()
    {
        Assert.False(S(Note, Oculos).SameLayout(S(Note with { Primary = false }, Oculos with { Primary = true })));
    }

    [Fact]
    public void SameLayout_SobrouTelaVirtual_Falso()
    {
        var v = new MonitorInfo(@"\\.\DISPLAY7", new System.Drawing.Rectangle(-1920, 0, 1920, 1080), false, 60);
        Assert.False(S(Note, Oculos).SameLayout(S(Note, Oculos, v)));
    }
}
