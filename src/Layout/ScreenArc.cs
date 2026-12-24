// Geometria das telas em arco: onde cada tela virtual fica em volta da cabeça e que ponto do Windows cai em qual tela.
using System.Drawing;
using System.Numerics;

namespace AirScreens;

public sealed record ArcPanel(int Index, float YawDeg, float WidthDeg, Rectangle DesktopRect, float PitchDeg = 0f);

public sealed class ScreenArc
{
    public IReadOnlyList<ArcPanel> Panels { get; }
    public float DistanceM { get; }
    public float CurvaturePct { get; }

    /// <param name="virtualRectsLeftToRight">Retângulos das telas virtuais no Windows, da esquerda para a direita.</param>
    public ScreenArc(IReadOnlyList<Rectangle> virtualRectsLeftToRight, float spacingDeg = 44f, float widthDeg = 38.5f, float distanceM = 2f)
        : this(virtualRectsLeftToRight, new ArcSettings { WidthDeg = widthDeg, GapDeg = spacingDeg - widthDeg }, distanceM) { }

    /// <summary>Cada tela mede o tamanho escolhido por 1920 pixels de largura (a tela larga, 3840, mede o dobro);
    /// as telas ficam lado a lado com o espaço entre elas, centradas na frente, todas na mesma altura.</summary>
    public ScreenArc(IReadOnlyList<Rectangle> virtualRectsLeftToRight, ArcSettings s, float distanceM = 2f)
    {
        DistanceM = distanceM;
        CurvaturePct = s.CurvaturePct;
        var widths = virtualRectsLeftToRight.Select(r => s.WidthDeg * r.Width / 1920f).ToList();
        float total = widths.Sum() + s.GapDeg * Math.Max(0, widths.Count - 1);
        float x = -total / 2f;
        var panels = new List<ArcPanel>();
        for (int i = 0; i < widths.Count; i++)
        {
            panels.Add(new ArcPanel(i, x + widths[i] / 2f, widths[i], virtualRectsLeftToRight[i], s.HeightDeg));
            x += widths[i] + s.GapDeg;
        }
        Panels = panels;
    }

    /// <summary>Giro que leva a tela (já na distância, olhando para a cabeça) para o lugar dela: primeiro para o lado,
    /// depois o conjunto todo sobe ou desce junto (assim as telas coladas continuam emendadas).</summary>
    public static Matrix4x4 Place(float yawDeg, float pitchDeg) =>
        Matrix4x4.CreateRotationY(yawDeg * MathF.PI / 180f) * Matrix4x4.CreateRotationX(-pitchDeg * MathF.PI / 180f);

    /// <summary>Matriz da tela (quadrado de 1×1 centrado na origem) até a posição dela em volta da cabeça.</summary>
    public static Matrix4x4 PanelWorld(float widthM, float heightM, float distanceM, float yawDeg, float pitchDeg) =>
        Matrix4x4.CreateScale(widthM, heightM, 1)
        * Matrix4x4.CreateTranslation(0, 0, distanceM)
        * Place(yawDeg, pitchDeg);

    public float WidthM(ArcPanel p) => 2f * DistanceM * MathF.Tan(p.WidthDeg * MathF.PI / 360f);

    /// <summary>Tela que contém o ponto (bordas direita/inferior exclusivas) e a posição dele na tela, de 0 a 1.</summary>
    public (ArcPanel panel, Vector2 uv)? Locate(Point desktopPoint)
    {
        foreach (var p in Panels)
        {
            var r = p.DesktopRect;
            if (r.Contains(desktopPoint))
                return (p, new Vector2((desktopPoint.X - r.Left) / (float)r.Width, (desktopPoint.Y - r.Top) / (float)r.Height));
        }
        return null;
    }

    /// <summary>Tela cujo centro está mais perto da direção da cabeça.</summary>
    public ArcPanel LookedAt(float headYawDeg) => Panels.MinBy(p => MathF.Abs(p.YawDeg - headYawDeg))!;

    public Point CenterOf(ArcPanel p) =>
        new(p.DesktopRect.Left + p.DesktopRect.Width / 2, p.DesktopRect.Top + p.DesktopRect.Height / 2);
}

/// <summary>Tamanho das telas (largura aparente, em graus) e espaço entre elas; os atalhos mudam de 2 em 2 graus.</summary>
public sealed record ArcSettings
{
    public const float Step = 2f;
    public float WidthDeg { get; init; } = 38.5f;
    public float GapDeg { get; init; } = 5.5f;
    public float HeightDeg { get; init; } = 0f;
    /// <summary>0 = tela plana, 100 = curva acompanhando o giro da cabeça.</summary>
    public float CurvaturePct { get; init; } = 0f;
    public float SpacingDeg => WidthDeg + GapDeg;

    public ArcSettings Bigger() => this with { WidthDeg = Math.Clamp(WidthDeg + Step, 20f, 70f) };
    public ArcSettings Smaller() => this with { WidthDeg = Math.Clamp(WidthDeg - Step, 20f, 70f) };
    public ArcSettings Apart() => this with { GapDeg = Math.Clamp(GapDeg + Step, 0f, 30f) };
    public ArcSettings Together() => this with { GapDeg = Math.Clamp(GapDeg - Step, 0f, 30f) };
    public ArcSettings Higher() => this with { HeightDeg = Math.Clamp(HeightDeg + Step, -20f, 20f) };
    public ArcSettings Lower() => this with { HeightDeg = Math.Clamp(HeightDeg - Step, -20f, 20f) };
    /// <summary>Plana, curva (100%), bem curva (200%) e plana de novo.</summary>
    public ArcSettings NextCurve() => this with { CurvaturePct = CurvaturePct < 100f ? 100f : CurvaturePct < 200f ? 200f : 0f };
    public ArcSettings Clamped() => this with
    {
        WidthDeg = Math.Clamp(WidthDeg, 20f, 70f), GapDeg = Math.Clamp(GapDeg, 0f, 30f), HeightDeg = Math.Clamp(HeightDeg, -20f, 20f), CurvaturePct = Math.Clamp(CurvaturePct, 0f, 200f),
    };
}
