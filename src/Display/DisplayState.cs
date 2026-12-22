// Estado dos monitores do Windows: captura, grava em disco, restaura e aplica um arranjo novo.
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace AirScreens;

public sealed class DisplayState
{
    public IReadOnlyList<MonitorInfo> Monitors { get; }

    public DisplayState(IReadOnlyList<MonitorInfo> monitors) => Monitors = monitors;

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirScreens", "estado-anterior.json");

    /// <summary>Mesmos monitores, nas mesmas posições, com a mesma principal (a taxa não conta).</summary>
    public bool SameLayout(DisplayState other)
    {
        var a = Monitors.ToDictionary(m => m.DeviceName, StringComparer.OrdinalIgnoreCase);
        if (other.Monitors.Count != a.Count) return false;
        foreach (var m in other.Monitors)
            if (!a.TryGetValue(m.DeviceName, out var x) || x.Bounds.Location != m.Bounds.Location || x.Primary != m.Primary) return false;
        return true;
    }

    // ---------- arquivo ----------

    record Dto(string Name, int X, int Y, int W, int H, bool Primary, int Hz);

    public void SaveTo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var dto = Monitors.Select(m => new Dto(m.DeviceName, m.Bounds.X, m.Bounds.Y, m.Bounds.Width, m.Bounds.Height, m.Primary, m.Hz)).ToList();
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, path, overwrite: true);
    }

    public static DisplayState? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var dto = JsonSerializer.Deserialize<List<Dto>>(File.ReadAllText(path));
            if (dto == null || dto.Count == 0) return null;
            return new DisplayState(dto.Select(d => new MonitorInfo(d.Name, new Rectangle(d.X, d.Y, d.W, d.H), d.Primary, d.Hz)).ToList());
        }
        catch (JsonException) { return null; }
    }

    // ---------- Windows ----------

    const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1, DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
    const int DM_POSITION = 0x20, DM_DISPLAYFREQUENCY = 0x400000;
    const int CDS_UPDATEREGISTRY = 0x1, CDS_SET_PRIMARY = 0x10, CDS_NORESET = 0x10000000;

    /// <summary>Posição, principal e taxa de todos os monitores ligados à área de trabalho.</summary>
    public static DisplayState Capture()
    {
        var list = new List<MonitorInfo>();
        var dd = new Displays.DISPLAY_DEVICE { cb = Marshal.SizeOf<Displays.DISPLAY_DEVICE>() };
        for (int i = 0; Displays.EnumDisplayDevicesW(null, i, ref dd, 0); i++, dd.cb = Marshal.SizeOf<Displays.DISPLAY_DEVICE>())
        {
            if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;
            var dm = Displays.Current(dd.DeviceName);
            list.Add(new MonitorInfo(dd.DeviceName, new Rectangle(dm.dmPositionX, dm.dmPositionY, dm.dmPelsWidth, dm.dmPelsHeight),
                (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0, dm.dmDisplayFrequency));
        }
        return new DisplayState(list);
    }

    /// <summary>Muda posições e a principal de uma vez (grava no registro do Windows). Falso se o Windows recusou algum monitor.</summary>
    public static bool Apply(IReadOnlyDictionary<string, Point> positions, string primaryDevice)
    {
        foreach (var (name, p) in positions)
        {
            var dm = Displays.Current(name);
            if (dm.dmPelsWidth == 0) continue; // monitor que sumiu
            dm.dmPositionX = p.X; dm.dmPositionY = p.Y; dm.dmFields = DM_POSITION;
            int flags = CDS_UPDATEREGISTRY | CDS_NORESET;
            if (name.Equals(primaryDevice, StringComparison.OrdinalIgnoreCase)) flags |= CDS_SET_PRIMARY;
            if (Displays.ChangeDisplaySettingsExW(name, ref dm, IntPtr.Zero, flags, IntPtr.Zero) != 0)
            {
                Displays.ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); // descarta o que ficou pendente
                return false;
            }
        }
        return Displays.ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0;
    }

    /// <summary>
    /// Volta posições, principal e taxas ao estado gravado (monitores que não existem mais são ignorados) e confere
    /// relendo o Windows. Verdadeiro só se o arranjo ficou igual ao gravado.
    /// </summary>
    public bool Restore()
    {
        // telas que o modo "só o óculos" apagou (ou que ficaram apagadas numa queda): religa primeiro
        var attached = Capture().Monitors.Select(m => m.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var off = Monitors.Where(m => !attached.Contains(m.DeviceName) && Displays.HasMonitor(m.DeviceName))
                          .ToDictionary(m => m.DeviceName, m => m.Bounds, StringComparer.OrdinalIgnoreCase);
        if (off.Count > 0) Displays.Attach(off);

        var now = Capture().Monitors.Select(m => m.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keep = Monitors.Where(m => now.Contains(m.DeviceName)).ToList();
        if (keep.Count == 0) return true;
        var primary = keep.FirstOrDefault(m => m.Primary)?.DeviceName ?? keep[0].DeviceName;
        Apply(keep.ToDictionary(m => m.DeviceName, m => m.Bounds.Location), primary);
        foreach (var m in keep)
            if (Displays.Current(m.DeviceName).dmDisplayFrequency != m.Hz) Displays.SetRate(m.DeviceName, m.Hz);

        var expected = new DisplayState(keep.Select(m => m with { Primary = m.DeviceName.Equals(primary, StringComparison.OrdinalIgnoreCase) }).ToList());
        return expected.SameLayout(Capture());
    }

    /// <summary>Se o programa caiu antes de restaurar, o arquivo ficou: restaura e apaga. Devolve verdadeiro se restaurou.</summary>
    public static bool RestoreLeftover(string path)
    {
        var s = Load(path);
        if (s == null) { if (File.Exists(path)) File.Delete(path); return false; }
        if (s.Restore() || s.Restore()) File.Delete(path); // se não conferiu, fica para a próxima abertura
        return true;
    }
}
