// Apaga telas dizendo ao Windows exatamente quais caminhos (placa -> monitor) ficam. Com ChangeDisplaySettings o Windows
// refaz a escolha sozinho, e no ROG Ally o óculos sumia junto com a tela do aparelho (24/12/2026).
using System.Runtime.InteropServices;

namespace AirScreens;

public static class DisplayPaths
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SourceName { public int Type, Size; public uint AdapterLow; public int AdapterHigh; public uint Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Gdi; }

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint nPaths, byte[] paths, ref uint nModes, byte[] modes, IntPtr topo);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName r);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint nPaths, byte[] paths, uint nModes, byte[] modes, uint flags);

    const uint QDC_ONLY_ACTIVE_PATHS = 0x2, SDC_USE_SUPPLIED = 0x20, SDC_VALIDATE = 0x40, SDC_APPLY = 0x80;
    const int PathSize = 72, ModeSize = 64;

    /// <summary>Tira essas telas e mantém todas as outras como estão. Devolve o código do Windows (0 = ok).</summary>
    public static int Remove(IReadOnlyCollection<string> names)
    {
        int r = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm);
        if (r != 0) return r;
        var paths = new byte[np * PathSize]; var modes = new byte[nm * ModeSize];
        r = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
        if (r != 0) return r;
        var keep = Enumerable.Range(0, (int)np).Select(i => paths.AsSpan(i * PathSize, PathSize).ToArray())
                             .Where(p => !names.Contains(Name(p), StringComparer.OrdinalIgnoreCase)).ToList();
        if (keep.Count == 0 || keep.Count == np) return -1;
        var left = keep.SelectMany(p => p).ToArray();
        r = SetDisplayConfig((uint)keep.Count, left, nm, modes, SDC_USE_SUPPLIED | SDC_VALIDATE);
        return r != 0 ? r : SetDisplayConfig((uint)keep.Count, left, nm, modes, SDC_USE_SUPPLIED | SDC_APPLY);
    }

    static string Name(byte[] path)
    {
        var s = new SourceName { Type = 1, Size = Marshal.SizeOf<SourceName>(), AdapterLow = BitConverter.ToUInt32(path, 0), AdapterHigh = BitConverter.ToInt32(path, 4), Id = BitConverter.ToUInt32(path, 8) };
        return DisplayConfigGetDeviceInfo(ref s) == 0 ? s.Gdi : "";
    }
}