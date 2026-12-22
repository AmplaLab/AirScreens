using System.Drawing;
using AirScreens;

namespace AirScreens.Tests;

public class WindowGuardTests
{
    static readonly Rectangle Centro = new(0, 0, 1920, 1080);

    [Fact]
    public void Recenter_MantemTamanho()
    {
        Assert.Equal(new Rectangle(560, 240, 800, 600), WindowGuard.Recenter(new Rectangle(4000, 1200, 800, 600), Centro));
    }

    [Fact]
    public void Recenter_JanelaMaiorQueATela_Limita()
    {
        Assert.Equal(Centro, WindowGuard.Recenter(new Rectangle(4000, 1200, 2500, 1400), Centro));
    }
}
