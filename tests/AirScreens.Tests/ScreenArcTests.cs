using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class ScreenArcTests
{
    static ScreenArc Arc() => new(new[]
    {
        new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080), new Rectangle(3840, 0, 1920, 1080),
    });

    [Fact]
    public void Paineis_EmArcoDe44Graus()
    {
        var a = Arc();
        Assert.Equal(new[] { -44f, 0f, 44f }, a.Panels.Select(p => p.YawDeg));
        Assert.All(a.Panels, p => Assert.Equal(38.5f, p.WidthDeg));
    }

    [Fact]
    public void LarguraEmMetros()
    {
        var a = Arc();
        Assert.Equal(1.397f, a.WidthM(a.Panels[1]), 3);
    }

    [Fact]
    public void Locate_BordaEntreTelas()
    {
        var a = Arc();
        var l = a.Locate(new Point(1919, 500))!.Value;
        Assert.Equal(0, l.panel.Index);
        Assert.Equal(0.9995f, l.uv.X, 4);
        var r = a.Locate(new Point(1920, 500))!.Value;
        Assert.Equal(1, r.panel.Index);
        Assert.Equal(0f, r.uv.X, 6);
    }

    [Fact]
    public void Locate_ForaDasTelas()
    {
        Assert.Null(Arc().Locate(new Point(-1, 0)));
    }

    [Fact]
    public void LookedAt_TelaMaisPerto()
    {
        var a = Arc();
        Assert.Equal(2, a.LookedAt(30).Index);
        Assert.Equal(0, a.LookedAt(-23).Index);
        Assert.Equal(1, a.LookedAt(-21).Index);
        Assert.Equal(1, a.LookedAt(21).Index);
    }

    [Fact]
    public void CenterOf_MeioDaTela()
    {
        var a = Arc();
        Assert.Equal(new Point(4800, 540), a.CenterOf(a.Panels[2]));
    }
}
