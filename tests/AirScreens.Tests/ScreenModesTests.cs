using System.Drawing;
using System.Numerics;
using AirScreens;

namespace AirScreens.Tests;

public class ScreenModesTests
{
    [Theory]
    [InlineData(ScreenMode.Uma, 1, 1920)]
    [InlineData(ScreenMode.Duas, 2, 1920)]
    [InlineData(ScreenMode.Tres, 3, 1920)]
    [InlineData(ScreenMode.Larga, 1, 3840)]
    public void QuantasTelasEResolucao(ScreenMode m, int n, int w)
    {
        Assert.Equal(n, ScreenModes.Count(m));
        Assert.Equal(new Size(w, 1080), ScreenModes.Resolution(m));
    }

    [Fact]
    public void TelaLarga_TemODobroDoTamanho()
    {
        var arc = new ScreenArc(new[] { new Rectangle(0, 0, 3840, 1080) }, new ArcSettings { WidthDeg = 36f, GapDeg = 0 });
        Assert.Equal(72f, arc.Panels[0].WidthDeg, 3);
        Assert.Equal(0f, arc.Panels[0].YawDeg, 3);
    }

    [Fact]
    public void DuasTelas_CentradasComEspaco()
    {
        var arc = new ScreenArc(new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080) },
                                new ArcSettings { WidthDeg = 36f, GapDeg = 4f });
        Assert.Equal(-20f, arc.Panels[0].YawDeg, 3);
        Assert.Equal(20f, arc.Panels[1].YawDeg, 3);
    }

    [Fact]
    public void Altura_PassaParaAsTelas()
    {
        var arc = new ScreenArc(new[] { new Rectangle(0, 0, 1920, 1080) }, new ArcSettings { HeightDeg = 10f });
        Assert.Equal(10f, arc.Panels[0].PitchDeg, 3);
    }

    [Fact]
    public void AlturaPositiva_SobeOCentroDaTela()
    {
        var w = ScreenArc.PanelWorld(widthM: 1f, heightM: 0.5f, distanceM: 2f, yawDeg: 0f, pitchDeg: 10f);
        var c = Vector3.Transform(Vector3.Zero, w);
        Assert.True(c.Y > 0.3f, $"y = {c.Y}");
        Assert.InRange(c.Length(), 1.99f, 2.01f);
    }

    [Fact]
    public void Altura_FicaEntreMenos20E20()
    {
        Assert.Equal(20f, new ArcSettings { HeightDeg = 35f }.Clamped().HeightDeg);
        Assert.Equal(-20f, new ArcSettings { HeightDeg = -35f }.Clamped().HeightDeg);
        Assert.Equal(70f, new ArcSettings { WidthDeg = 90f }.Clamped().WidthDeg);
    }
}

public class EmendaDasTelasTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-8f, 0f)]
    [InlineData(12f, 0f)]
    [InlineData(-8f, 73f)]
    [InlineData(10f, 180f)]
    public void TelasColadas_EmendamCertinho(float altura, float curvaturaPct)
    {
        var rects = new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080) };
        var arc = new ScreenArc(rects, new ArcSettings { WidthDeg = 32f, GapDeg = 0f, HeightDeg = altura, CurvaturePct = curvaturaPct });
        var a = arc.Panels[0]; var b = arc.Panels[1];
        var ca = PanelCurve.For(a.WidthDeg, 2f, curvaturaPct / 100f);
        var cb = PanelCurve.For(b.WidthDeg, 2f, curvaturaPct / 100f);
        float h = ca.WidthM * 1080f / 1920f;
        foreach (var y in new[] { -0.5f, 0f, 0.5f })
        {
            var pa = ca.Point(0.5f) + new Vector3(0, y * h, 0);
            var pb = cb.Point(-0.5f) + new Vector3(0, y * h, 0);
            var wa = Vector3.Transform(pa, ScreenArc.Place(a.YawDeg, a.PitchDeg));
            var wb = Vector3.Transform(pb, ScreenArc.Place(b.YawDeg, b.PitchDeg));
            Assert.True(Vector3.Distance(wa, wb) < 0.001f, $"y={y}: abertura de {Vector3.Distance(wa, wb) * 1000:0} mm");
        }
    }

    [Fact]
    public void CurvaturaVaiAte200() => Assert.Equal(200f, new ArcSettings { CurvaturePct = 250f }.Clamped().CurvaturePct);

    [Fact]
    public void CurvaturaForte_BordasNoMesmoLugarDaVisao()
    {
        var c = PanelCurve.For(70f, 2f, 2f);
        var e = c.Point(0.5f);
        Assert.Equal(35f, MathF.Atan2(e.X, e.Z) * 180f / MathF.PI, 1);
        Assert.Equal(2f, c.Point(0f).Z, 3);
    }
}
