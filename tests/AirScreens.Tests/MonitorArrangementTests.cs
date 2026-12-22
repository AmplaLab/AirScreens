using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class MonitorArrangementTests
{
    static readonly MonitorInfo[] Monitores =
    {
        new(@"\\.\DISPLAY1", new Rectangle(0, 0, 1920, 1080), true, 165),     // notebook
        new(@"\\.\DISPLAY5", new Rectangle(1920, 0, 1920, 1080), false, 60),  // monitor externo
        new(@"\\.\DISPLAY3", new Rectangle(3840, 0, 1920, 1080), false, 120), // óculos
        new(@"\\.\DISPLAY7", new Rectangle(5760, 0, 1920, 1080), false, 60),  // V1
        new(@"\\.\DISPLAY8", new Rectangle(7680, 0, 1920, 1080), false, 60),  // V2
        new(@"\\.\DISPLAY9", new Rectangle(9600, 0, 1920, 1080), false, 60),  // V3
    };

    [Fact]
    public void Plan_CentroNaOrigemEOculosNoCanto()
    {
        var p = MonitorArrangement.Plan(Monitores, new[] { @"\\.\DISPLAY7", @"\\.\DISPLAY8", @"\\.\DISPLAY9" }, @"\\.\DISPLAY3");
        Assert.Equal(new Point(0, 0), p[@"\\.\DISPLAY8"]);
        Assert.Equal(new Point(-1920, 0), p[@"\\.\DISPLAY7"]);
        Assert.Equal(new Point(1920, 0), p[@"\\.\DISPLAY9"]);
        Assert.Equal(new Point(3840, 1080), p[@"\\.\DISPLAY3"]);
        Assert.Equal(new Point(-3840, 0), p[@"\\.\DISPLAY5"]);
        Assert.Equal(new Point(-5760, 0), p[@"\\.\DISPLAY1"]);
    }

    [Fact]
    public void Plan_FisicasMantemDesnivelEntreSi()
    {
        var m = Monitores.ToArray();
        m[0] = m[0] with { Bounds = new Rectangle(0, 528, 1920, 1080) }; // notebook mais baixo que o monitor externo
        var p = MonitorArrangement.Plan(m, new[] { @"\\.\DISPLAY7", @"\\.\DISPLAY8", @"\\.\DISPLAY9" }, @"\\.\DISPLAY3");
        Assert.Equal(new Point(-3840, 0), p[@"\\.\DISPLAY5"]);
        Assert.Equal(new Point(-5760, 528), p[@"\\.\DISPLAY1"]);
    }
}

public class MonitorArrangementPreferidoTests
{
    static readonly MonitorInfo[] Monitores =
    {
        new(@"\\.\DISPLAY1", new Rectangle(0, 0, 1920, 1080), true, 165),
        new(@"\\.\DISPLAY3", new Rectangle(1920, 0, 1920, 1080), false, 120),
        new(@"\\.\DISPLAY7", new Rectangle(3840, 0, 1920, 1080), false, 60),
        new(@"\\.\DISPLAY8", new Rectangle(5760, 0, 1920, 1080), false, 60),
        new(@"\\.\DISPLAY9", new Rectangle(7680, 0, 1920, 1080), false, 60),
    };
    static readonly string[] V = { @"\\.\DISPLAY7", @"\\.\DISPLAY8", @"\\.\DISPLAY9" };

    [Fact]
    public void Plan_UsaPosicaoEscolhidaPeloUsuario()
    {
        var pref = new Dictionary<string, Point> { [@"\\.\DISPLAY1"] = new Point(0, 1080) }; // notebook embaixo da do centro
        var p = MonitorArrangement.Plan(Monitores, V, @"\\.\DISPLAY3", pref);
        Assert.Equal(new Point(0, 1080), p[@"\\.\DISPLAY1"]);
        Assert.Equal(new Point(0, 0), p[@"\\.\DISPLAY8"]);
    }

    [Fact]
    public void Plan_PreferenciaDeOutroMonitor_Ignora()
    {
        var pref = new Dictionary<string, Point> { [@"\\.\DISPLAY5"] = new Point(0, 1080) };
        var p = MonitorArrangement.Plan(Monitores, V, @"\\.\DISPLAY3", pref);
        Assert.Equal(new Point(-3840, 0), p[@"\\.\DISPLAY1"]);
    }

    [Fact]
    public void GlassesCorner_EncostaNoCantoDaVirtualDireita()
    {
        var virt = new[] { new Rectangle(-1920, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080) };
        Assert.Equal(new Point(3840, 1080), MonitorArrangement.GlassesCorner(virt));
    }
}
