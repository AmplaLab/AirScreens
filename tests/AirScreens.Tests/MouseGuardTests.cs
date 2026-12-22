using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class MouseGuardTests
{
    static readonly Rectangle Oculos = new(3840, 1080, 1920, 1080);
    static readonly Rectangle[] Virtuais = { new(-1920, 0, 1920, 1080), new(0, 0, 1920, 1080), new(1920, 0, 1920, 1080) };

    [Fact]
    public void ClampOut_PontoNoOculos_VaiParaAVirtualDireita()
    {
        var p = MouseGuard.ClampOut(new Point(3900, 1200), Oculos, Virtuais);
        Assert.True(Virtuais[2].Contains(p));
        Assert.True(Virtuais[2].Right - p.X <= 1 && Virtuais[2].Bottom - p.Y <= 1);
    }

    [Fact]
    public void ClampOut_PontoForaDoOculos_NaoMuda()
    {
        Assert.Equal(new Point(100, 100), MouseGuard.ClampOut(new Point(100, 100), Oculos, Virtuais));
    }
}
