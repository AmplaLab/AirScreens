// Arranjo dos monitores enquanto o óculos está em uso (parte pura, sem Windows).
using System.Drawing;

namespace AirScreens;

public sealed record MonitorInfo(string DeviceName, Rectangle Bounds, bool Primary, int Hz);

public static class MonitorArrangement
{
    /// <summary>
    /// Posição (canto superior esquerdo) de cada monitor no arranjo novo: virtual do centro em (0,0) — a principal
    /// precisa estar na origem —, esquerda e direita ao lado; as físicas à esquerda de tudo, mantendo o desenho entre
    /// si; o óculos encostado só pelo canto inferior direito da virtual direita, para o mouse não atravessar.
    /// </summary>
    public static IReadOnlyDictionary<string, Point> Plan(IReadOnlyList<MonitorInfo> physical,
        IReadOnlyList<string> virtualLeftToRight, string glassesDevice,
        IReadOnlyDictionary<string, Point>? preferred = null)
    {
        var byName = physical.ToDictionary(m => m.DeviceName, StringComparer.OrdinalIgnoreCase);
        var r = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);

        int center = virtualLeftToRight.Count / 2;
        int x = 0;
        for (int i = center; i >= 0; i--)
        {
            var w = byName.TryGetValue(virtualLeftToRight[i], out var m) ? m.Bounds.Width : 1920;
            if (i < center) x -= w;
            r[virtualLeftToRight[i]] = new Point(x, 0);
        }
        int left = x;
        x = r[virtualLeftToRight[center]].X + Width(byName, virtualLeftToRight[center]);
        for (int i = center + 1; i < virtualLeftToRight.Count; i++)
        {
            r[virtualLeftToRight[i]] = new Point(x, 0);
            x += Width(byName, virtualLeftToRight[i]);
        }
        int right = x;
        int bottom = virtualLeftToRight.Max(v => byName.TryGetValue(v, out var m) ? m.Bounds.Height : 1080);

        var others = physical.Where(m => !r.ContainsKey(m.DeviceName)
                                         && !m.DeviceName.Equals(glassesDevice, StringComparison.OrdinalIgnoreCase)).ToList();
        // arranjo escolhido pelo usuário (posição em relação à tela do centro), se vale para todas as físicas de agora
        if (others.Count > 0 && preferred != null && others.All(m => preferred.ContainsKey(m.DeviceName)))
        {
            foreach (var m in others) r[m.DeviceName] = preferred[m.DeviceName];
        }
        else if (others.Count > 0)
        {
            int dx = left - others.Max(m => m.Bounds.Right);
            int dy = -others.Min(m => m.Bounds.Top);
            foreach (var m in others) r[m.DeviceName] = new Point(m.Bounds.X + dx, m.Bounds.Y + dy);
        }

        r[glassesDevice] = new Point(right, bottom);
        return r;
    }

    /// <summary>Canto inferior direito da tela virtual mais à direita: ali o óculos só encosta pela ponta.</summary>
    public static Point GlassesCorner(IReadOnlyList<Rectangle> virtualRects)
    {
        var right = virtualRects.MaxBy(r => r.Right);
        return new Point(right.Right, right.Bottom);
    }

    /// <summary>
    /// Telas físicas a apagar no modo "só o óculos": todas as ligadas menos o óculos, as virtuais desta sessão e as
    /// que 'keep' manda manter (outra tela virtual, outro monitor do óculos).
    /// </summary>
    public static List<string> ToTurnOff(IEnumerable<string> attached, IReadOnlyList<string> virtualNames, string glassesDevice,
        Func<string, bool>? keep = null) =>
        attached.Where(n => !n.Equals(glassesDevice, StringComparison.OrdinalIgnoreCase)
                            && !virtualNames.Contains(n, StringComparer.OrdinalIgnoreCase)
                            && !(keep?.Invoke(n) ?? false)).ToList();

    /// <summary>Telas que apagamos e que voltaram sem nós (o usuário deu Win+P → Estender): não apagar de novo.</summary>
    public static List<string> ReenabledByUser(IEnumerable<string> turnedOff, IEnumerable<string> attached)
    {
        var on = attached.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return turnedOff.Where(on.Contains).ToList();
    }

    /// <summary>Arranjo guardado do usuário: vale o que ele mexeu agora; tela apagada (fora de 'now') mantém a posição antiga.</summary>
    public static Dictionary<string, int[]> MergePositions(IReadOnlyDictionary<string, int[]>? before, IReadOnlyDictionary<string, int[]> now)
    {
        var r = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
        if (before != null) foreach (var (k, v) in before) r[k] = v;
        foreach (var (k, v) in now) r[k] = v;
        return r;
    }

    /// <summary>
    /// Taxa das telas virtuais: a menor que acompanha o óculos (>= a taxa dele); se nenhuma acompanha, a maior que houver.
    /// O driver da Parsec não tem 120 Hz em 1920x1080: com o óculos a 120, fica 144.
    /// </summary>
    public static int PickVirtualRate(IReadOnlyCollection<int> rates, int glassesHz)
    {
        if (rates.Count == 0) return 60;
        var up = rates.Where(r => r >= glassesHz).ToList();
        return up.Count > 0 ? up.Min() : rates.Max();
    }

    static int Width(Dictionary<string, MonitorInfo> byName, string name) => byName.TryGetValue(name, out var m) ? m.Bounds.Width : 1920;
}
