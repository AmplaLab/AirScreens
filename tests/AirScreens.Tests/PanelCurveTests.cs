using AirScreens;

namespace AirScreens.Tests;

public class PanelCurveTests
{
    static float AngDeg(System.Numerics.Vector3 p) => MathF.Atan2(p.X, p.Z) * 180f / MathF.PI;

    [Fact]
    public void Plana_IgualAntes()
    {
        var c = PanelCurve.For(widthDeg: 40f, distanceM: 2f, curvature: 0f);
        Assert.False(c.Bent);
        Assert.Equal(2f * 2f * MathF.Tan(20f * MathF.PI / 180f), c.WidthM, 4);
        var e = c.Point(0.5f);
        Assert.Equal(20f, AngDeg(e), 2);
        Assert.Equal(2f, e.Z, 4);
    }

    [Fact]
    public void CurvaInteira_TodaAMesmaDistanciaDaCabeca()
    {
        var c = PanelCurve.For(40f, 2f, 1f);
        Assert.True(c.Bent);
        foreach (var u in new[] { -0.5f, -0.2f, 0f, 0.3f, 0.5f })
            Assert.Equal(2f, c.Point(u).Length(), 3);
        Assert.Equal(20f, AngDeg(c.Point(0.5f)), 2);
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.6f)]
    public void MeioTermo_MesmasBordasNaVisao(float k)
    {
        var c = PanelCurve.For(70f, 2f, k);
        Assert.Equal(35f, AngDeg(c.Point(0.5f)), 1);
        Assert.Equal(-35f, AngDeg(c.Point(-0.5f)), 1);
        Assert.Equal(2f, c.Point(0f).Z, 3); // o meio continua à mesma distância
        Assert.True(c.Point(0.5f).Length() < 2f / MathF.Cos(35f * MathF.PI / 180f)); // bordas mais perto que na plana
    }

    [Fact]
    public void Curvatura_FicaEntre0E200() =>
        Assert.Equal(0f, new ArcSettings { CurvaturePct = -10f }.Clamped().CurvaturePct);
}
