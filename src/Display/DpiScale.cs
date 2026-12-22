// Escala (zoom do Windows) de um monitor. O Windows põe 150% na tela virtual larga (3840x1080) e tudo fica enorme
// e borrado no óculos; aqui as telas virtuais vão para 100%. Usa a mesma chamada da página Configurações > Tela
// (DisplayConfigGetDeviceInfo/SetDeviceInfo com os tipos -3 e -4, não documentados mas estáveis desde o Windows 10).
using System.Runtime.InteropServices;

namespace AirScreens;

public static class DpiScale
{
    [StructLayout(LayoutKind.Sequential)] struct Luid { public uint Low; public int High; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public int Type; public int Size; public Luid Adapter; public uint Id; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SourceName { public Header H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Gdi; }
    [StructLayout(LayoutKind.Sequential)] struct GetDpi { public Header H; public int Min, Cur, Max; }
    [StructLayout(LayoutKind.Sequential)] struct SetDpi { public Header H; public int Rel; }

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint nPaths, byte[] paths, ref uint nModes, byte[] modes, IntPtr topo);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName r);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref GetDpi r);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref SetDpi r);

    const uint QDC_ONLY_ACTIVE_PATHS = 0x2;
    const int PathSize = 72, ModeSize = 64;
    static readonly int[] Percents = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

    /// <summary>Escala atual em % (0 se não achou o monitor).</summary>
    public static int Get(string gdiName) => Find(gdiName) is { } src && Read(src) is { } d ? Percent(d.Min, d.Cur) : 0;

    /// <summary>Põe o monitor em 100%. Verdadeiro se já estava ou se ficou.</summary>
    public static bool SetTo100(string gdiName)
    {
        if (Find(gdiName) is not { } src || Read(src) is not { } d) return false;
        if (Percent(d.Min, d.Cur) == 100) return true;
        var set = new SetDpi { H = new Header { Type = -4, Size = Marshal.SizeOf<SetDpi>(), Adapter = src.Adapter, Id = src.Id }, Rel = RelFor100(d.Min) };
        return DisplayConfigSetDeviceInfo(ref set) == 0;
    }

    /// <summary>"Relativo" que dá 100%: a lista começa no recomendado − |min|, então 100% é o próprio mínimo.</summary>
    public static int RelFor100(int minRel) => minRel;

    public static int Percent(int minRel, int curRel)
    {
        int i = Math.Abs(minRel) + curRel;
        return i >= 0 && i < Percents.Length ? Percents[i] : 0;
    }

    static GetDpi? Read(Header src)
    {
        var g = new GetDpi { H = new Header { Type = -3, Size = Marshal.SizeOf<GetDpi>(), Adapter = src.Adapter, Id = src.Id } };
        return DisplayConfigGetDeviceInfo(ref g) == 0 ? g : null;
    }

    static Header? Find(string gdiName)
    {
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm) != 0) return null;
        var paths = new byte[np * PathSize]; var modes = new byte[nm * ModeSize];
        if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return null;
        for (int i = 0; i < np; i++)
        {
            int o = i * PathSize; // sourceInfo: LUID (8) + id (4) no começo de cada caminho
            var luid = new Luid { Low = BitConverter.ToUInt32(paths, o), High = BitConverter.ToInt32(paths, o + 4) };
            uint id = BitConverter.ToUInt32(paths, o + 8);
            var sn = new SourceName { H = new Header { Type = 1, Size = Marshal.SizeOf<SourceName>(), Adapter = luid, Id = id } };
            if (DisplayConfigGetDeviceInfo(ref sn) == 0 && string.Equals(sn.Gdi, gdiName, StringComparison.OrdinalIgnoreCase))
                return new Header { Adapter = luid, Id = id };
        }
        return null;
    }
}
