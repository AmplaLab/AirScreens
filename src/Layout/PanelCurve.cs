// Curvatura de uma tela: de plana (0) a curva acompanhando o giro da cabeça (1 = toda à mesma distância).
// As bordas continuam no mesmo ângulo da visão para qualquer curvatura; o meio fica à mesma distância.
using System.Numerics;

namespace AirScreens;

public readonly record struct PanelCurve(float WidthM, float DistanceM, float RadiusM, float HalfArcRad)
{
    public bool Bent => HalfArcRad > 0f;

    /// <summary>Meia largura da tela vista da cabeça, em graus.</summary>
    public float HalfArcDeg() { var e = Point(0.5f); return MathF.Atan2(e.X, e.Z) * 180f / MathF.PI; }

    public static PanelCurve For(float widthDeg, float distanceM, float curvature)
    {
        float alpha = widthDeg * MathF.PI / 360f; // meia largura vista da cabeça
        if (curvature < 0.001f) return new PanelCurve(2f * distanceM * MathF.Tan(alpha), distanceM, 0f, 0f);
        float r = distanceM / Math.Clamp(curvature, 0.001f, 1f); // centro da curva a r atrás da tela, na linha da cabeça
        // ângulo no centro da curva cuja borda é vista da cabeça a alpha (cresce com phi): bisseção
        float lo = 0f, hi = MathF.PI * 0.999f;
        for (int i = 0; i < 60; i++)
        {
            float mid = (lo + hi) / 2f;
            float a = MathF.Atan2(r * MathF.Sin(mid), distanceM - r + r * MathF.Cos(mid));
            if (a < alpha) lo = mid; else hi = mid;
        }
        float phi = (lo + hi) / 2f;
        return new PanelCurve(2f * r * phi, distanceM, r, phi);
    }

    /// <summary>Ponto da tela (u de −0,5 a 0,5 na largura) em metros, antes de girar para o lugar dela; y = 0.</summary>
    public Vector3 Point(float u)
    {
        if (!Bent) return new Vector3(u * WidthM, 0, DistanceM);
        float a = 2f * u * HalfArcRad;
        return new Vector3(RadiusM * MathF.Sin(a), 0, DistanceM - RadiusM + RadiusM * MathF.Cos(a));
    }

    /// <summary>Giro da superfície no ponto u (para o ponteiro ficar deitado na tela).</summary>
    public float AngleAt(float u) => Bent ? 2f * u * HalfArcRad : 0f;
}
