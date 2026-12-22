using System.Numerics;
using AirScreens;

namespace AirScreens.Tests;

public class HeadTrackerTests
{
    static readonly Vector3 Vies = new(0, 2f * MathF.PI / 180f, 0); // giroscópio lendo 2°/s parado
    static readonly Vector3 Cima = new(0, 1, 0);

    [Fact]
    public void RecentroDuranteCalibracao()
    {
        var t = new HeadTracker();
        for (int i = 0; i < 100; i++) t.OnSample(Vies, Cima, 0.001f);
        t.Recenter(); // botão apertado enquanto ainda calibra
        for (int i = 0; i < 1500; i++) t.OnSample(Vies, Cima, 0.001f);
        Assert.False(t.Calibrating);
        for (int i = 0; i < 2000; i++) t.OnSample(Vies, Cima, 0.001f); // 2 s depois
        Assert.InRange(t.AnglesDeg().yaw, -0.2f, 0.2f);
    }

    [Fact]
    public void ResetCalibration_CalibraDeNovo()
    {
        var t = new HeadTracker();
        for (int i = 0; i < 1600; i++) t.OnSample(Vies, Cima, 0.001f);
        Assert.False(t.Calibrating);
        t.ResetCalibration();
        Assert.True(t.Calibrating);
        for (int i = 0; i < 1600; i++) t.OnSample(Vies, Cima, 0.001f);
        Assert.False(t.Calibrating);
    }
}

public class HeadTrackerDerivaTests
{
    const float Grau = MathF.PI / 180f;
    static readonly Vector3 Cima = new(0, 1, 0);

    // tremor da cabeça no rosto: ruído de ±1°/s em cada eixo (nunca fica 100% parado)
    static Vector3 Tremor(Random r) => new(
        (float)(r.NextDouble() * 2 - 1) * Grau, (float)(r.NextDouble() * 2 - 1) * Grau, (float)(r.NextDouble() * 2 - 1) * Grau);

    static HeadTracker Calibrado(Vector3 vies)
    {
        var t = new HeadTracker { PredictSeconds = 0 };
        for (int i = 0; i < 1600; i++) t.OnSample(vies, Cima, 0.001f);
        Assert.False(t.Calibrating);
        return t;
    }

    [Fact]
    public void ViesMudaComAquecimento_TelaNaoEscorrega()
    {
        var vies0 = new Vector3(0, 0.5f * Grau, 0);
        var t = Calibrado(vies0);
        var r = new Random(1);
        var vies1 = vies0 + new Vector3(0, 0.1f * Grau, 0); // óculos esquentou: viés andou 0,1°/s (6°/min)
        float y120 = 0;
        for (int i = 0; i < 180_000; i++)
        {
            t.OnSample(vies1 + Tremor(r), Cima, 0.001f);
            if (i == 120_000) y120 = t.AnglesDeg().yaw;
        }
        float deriva = t.AnglesDeg().yaw - y120; // no último minuto
        Assert.InRange(deriva, -1f, 1f);
    }

    [Fact]
    public void GiroDeVerdade_NaoEAbsorvido()
    {
        var vies = new Vector3(0, 0.5f * Grau, 0);
        var t = Calibrado(vies);
        var r = new Random(2);
        for (int i = 0; i < 10_000; i++) t.OnSample(vies + new Vector3(0, 3f * Grau, 0) + Tremor(r), Cima, 0.001f); // 3°/s por 10 s = 30°
        for (int i = 0; i < 20_000; i++) t.OnSample(vies + Tremor(r), Cima, 0.001f); // fica parado 20 s
        Assert.InRange(MathF.Abs(t.AnglesDeg().yaw), 29f, 31f);
    }
}

public class HeadTrackerCalibracaoTests
{
    const float Grau = MathF.PI / 180f;
    static readonly Vector3 Cima = new(0, 1, 0);

    [Fact]
    public void CabecaMexeuNaCalibracao_RecomecaENaoGuardaViesErrado()
    {
        var vies = new Vector3(0.2f * Grau, -0.3f * Grau, 0.1f * Grau);
        var t = new HeadTracker { PredictSeconds = 0 };
        for (int i = 0; i < 600; i++) t.OnSample(vies, Cima, 0.001f);
        for (int i = 0; i < 400; i++) t.OnSample(vies + new Vector3(4f * Grau, 0, 0), Cima, 0.001f); // acenou a cabeça
        for (int i = 0; i < 1600; i++) t.OnSample(vies, Cima, 0.001f);
        Assert.False(t.Calibrating);
        Assert.InRange((t.Bias - vies).Length() / Grau, 0f, 0.1f);
    }

    [Fact]
    public void ViesErradoNumEixo_NaoImpedeCorrigirOGiro()
    {
        var vies0 = new Vector3(0, 0.5f * Grau, 0);
        var t = new HeadTracker { PredictSeconds = 0 };
        for (int i = 0; i < 1600; i++) t.OnSample(vies0, Cima, 0.001f);
        var r = new Random(3);
        // de verdade o sensor passou a ler +3°/s no eixo X (inclinação) e +0,1°/s no giro
        var vies1 = vies0 + new Vector3(3f * Grau, 0.1f * Grau, 0);
        float y120 = 0;
        for (int i = 0; i < 180_000; i++)
        {
            var tremor = new Vector3((float)(r.NextDouble() * 2 - 1), (float)(r.NextDouble() * 2 - 1), (float)(r.NextDouble() * 2 - 1)) * Grau;
            t.OnSample(vies1 + tremor, Cima, 0.001f);
            if (i == 120_000) y120 = t.AnglesDeg().yaw;
        }
        Assert.InRange(t.AnglesDeg().yaw - y120, -1f, 1f);
    }
}

public class HeadTrackerRecentroTests
{
    const float Grau = MathF.PI / 180f;

    static Vector3 Gauss(Random r, float sigma)
    {
        Vector3 v = default;
        for (int k = 0; k < 3; k++)
        {
            double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
            float g = (float)(Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2)) * sigma;
            v = k == 0 ? v with { X = g } : k == 1 ? v with { Y = g } : v with { Z = g };
        }
        return v;
    }

    [Fact]
    public void CalibracaoTerminaComTremorDeVerdade()
    {
        var vies = new Vector3(0.1f, -0.2f, 0.05f) * Grau;
        var t = new HeadTracker { PredictSeconds = 0 };
        var r = new Random(4);
        int n = 0;
        while (t.Calibrating && n < 10_000) { t.OnSample(vies + Gauss(r, 0.8f * Grau), Vector3.UnitY, 0.001f); n++; }
        Assert.False(t.Calibrating); // terminou em menos de 10 s
        Assert.InRange((t.Bias - vies).Length() / Grau, 0f, 0.15f);
    }

    [Fact]
    public void Recentralizar_DeitadoOlhandoParaCima_TrazATelaParaOMeio()
    {
        // cabeça inclinada 60° para cima: o "cima" do mundo, visto do óculos, fica entre o cima e a frente do óculos
        var cimaNoCorpo = Vector3.Normalize(new Vector3(0, MathF.Cos(60 * Grau), MathF.Sin(60 * Grau)));
        var t = new HeadTracker { PredictSeconds = 0 };
        for (int i = 0; i < 1600; i++) t.OnSample(Vector3.Zero, cimaNoCorpo, 0.001f);
        Assert.False(t.Calibrating);
        for (int i = 0; i < 200; i++) t.OnSample(Vector3.Zero, cimaNoCorpo, 0.001f);
        var (y, p, rl) = t.AnglesDeg();
        Assert.InRange(MathF.Abs(p), 0f, 1f);
        Assert.InRange(MathF.Abs(y), 0f, 1f);
        Assert.InRange(MathF.Abs(rl), 0f, 1f);
    }

    [Fact]
    public void Recentralizar_SentadoComCabecaUmPoucoTorta_NaoEntortaAsTelas()
    {
        var cimaNoCorpo = Vector3.Normalize(new Vector3(MathF.Sin(8 * Grau), MathF.Cos(8 * Grau), 0)); // 8° de lado
        var t = new HeadTracker { PredictSeconds = 0 };
        for (int i = 0; i < 1800; i++) t.OnSample(Vector3.Zero, cimaNoCorpo, 0.001f);
        Assert.InRange(MathF.Abs(t.AnglesDeg().roll), 7f, 9f); // a inclinação de lado continua sendo da cabeça
    }
}

public class HeadTrackerVibracaoTests
{
    const float Grau = MathF.PI / 180f;

    static float YawDeg(Matrix4x4 m) => MathF.Atan2(m.M31, m.M33) / Grau;

    static HeadTracker Pronto()
    {
        var t = new HeadTracker(); // com a previsão ligada, como no programa
        for (int i = 0; i < 1600; i++) t.OnSample(Vector3.Zero, Vector3.UnitY, 0.001f);
        Assert.False(t.Calibrating);
        return t;
    }

    [Fact]
    public void SomDoAltoFalante_NaoTremeATela()
    {
        var t = Pronto();
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 1000; i++)
        {
            float s = MathF.Sin(2 * MathF.PI * 90f * i / 1000f); // grave de 90 Hz vibrando o sensor
            t.OnSample(new Vector3(0.5f, 1f, 0.3f) * (20f * Grau * s), Vector3.UnitY, 0.001f);
            if (i > 200 && i % 8 == 0) { float y = YawDeg(t.HeadRotation()); min = MathF.Min(min, y); max = MathF.Max(max, y); }
        }
        Assert.True(max - min < 0.03f, $"tremor de {max - min:0.000}°");
    }

    [Fact]
    public void GiroDeVerdade_ContinuaRapido()
    {
        var t = Pronto();
        for (int i = 0; i < 100; i++) t.OnSample(new Vector3(0, 60f * Grau, 0), Vector3.UnitY, 0.001f); // 60°/s por 0,1 s = 6°
        Assert.InRange(MathF.Abs(YawDeg(t.HeadRotation())), 5.4f, 7.2f);
    }
}

public class HeadTrackerCalibracaoSeguraTests
{
    const float Grau = MathF.PI / 180f;

    [Fact]
    public void GirandoDevagarNaCalibracao_NaoViraViesDoSensor()
    {
        var t = new HeadTracker { PredictSeconds = 0 };
        t.StartBias(new Vector3(0.05f, -0.02f, 0.03f) * Grau); // o que ficou guardado da última vez
        for (int i = 0; i < 12_000; i++) t.OnSample(new Vector3(0, 7f * Grau, 0), Vector3.UnitY, 0.001f); // virando 7°/s
        Assert.InRange(MathF.Abs(t.Bias.Y) / Grau, 0f, 0.5f);
    }

    [Fact]
    public void ViesGuardado_ValeDesdeOInicio()
    {
        var b = new Vector3(0.3f, -0.4f, 0.1f) * Grau;
        var t = new HeadTracker { PredictSeconds = 0 };
        t.StartBias(b);
        Assert.Equal(b, t.Bias);
    }
}
