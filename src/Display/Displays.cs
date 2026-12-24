// Acha qual monitor do Windows é o óculos e ajusta a taxa de atualização (temporária, volta ao sair).
using System.Management;
using System.Runtime.InteropServices;

namespace AirScreens;

public static class Displays
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string name, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern bool EnumDisplayDevicesW(string? name, int i, ref DISPLAY_DEVICE dd, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int ChangeDisplaySettingsExW(string name, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int ChangeDisplaySettingsExW(string? name, IntPtr dm, IntPtr hwnd, int flags, IntPtr lParam);

    const int ENUM_CURRENT_SETTINGS = -1;
    const int DM_DISPLAYFREQUENCY = 0x400000;

    /// <summary>Códigos PnP (ex. "MRG3131") dos monitores cujo nome contém "Air" ou "XREAL".</summary>
    public static HashSet<string> GlassesPnpCodes()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, UserFriendlyName FROM WmiMonitorID");
            foreach (ManagementObject mo in s.Get())
            {
                var inst = (string)mo["InstanceName"];
                var raw = mo["UserFriendlyName"] as ushort[];
                var name = raw == null ? "" : new string(raw.TakeWhile(c => c != 0).Select(c => (char)c).ToArray());
                if (name.Contains("Air", StringComparison.OrdinalIgnoreCase) || name.Contains("XREAL", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Nreal", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = inst.Split('\\');
                    if (parts.Length > 1) set.Add(parts[1]);
                }
            }
        }
        catch { }
        return set;
    }

    /// <summary>Código PnP do monitor ligado a \\.\DISPLAYn.</summary>
    public static string? MonitorPnp(string displayName)
    {
        return PickMonitor(MonitorsOf(displayName));
    }

    /// <summary>Uma saída pode listar mais de um monitor (um deles desligado): vale o ativo; sem ativo, o primeiro.</summary>
    public static string? PickMonitor(IReadOnlyList<(string Pnp, bool Active)> monitors) =>
        monitors.Count == 0 ? null : monitors.FirstOrDefault(m => m.Active, monitors[0]).Pnp;

    static List<(string Pnp, bool Active)> MonitorsOf(string displayName)
    {
        const int DISPLAY_DEVICE_ACTIVE = 0x1;
        var list = new List<(string, bool)>();
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (int i = 0; EnumDisplayDevicesW(displayName, i, ref dd, 0); i++, dd.cb = Marshal.SizeOf<DISPLAY_DEVICE>())
        {
            var p = dd.DeviceID.Split('\\'); // MONITOR\MRG3131\{...}\0001
            if (p.Length > 1) list.Add((p[1], (dd.StateFlags & DISPLAY_DEVICE_ACTIVE) != 0));
        }
        return list;
    }

    public static DEVMODE Current(string displayName)
    {
        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        EnumDisplaySettingsW(displayName, ENUM_CURRENT_SETTINGS, ref dm);
        return dm;
    }

    public static List<int> RatesAtCurrentResolution(string displayName)
    {
        var cur = Current(displayName);
        var rates = new SortedSet<int>();
        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettingsW(displayName, i, ref dm); i++)
            if (dm.dmPelsWidth == cur.dmPelsWidth && dm.dmPelsHeight == cur.dmPelsHeight) rates.Add(dm.dmDisplayFrequency);
        return rates.ToList();
    }

    /// <summary>Muda a taxa só nesta sessão (sem gravar no registro). Devolve o código do Windows (0 = ok).</summary>
    public static int SetRate(string displayName, int hz)
    {
        var dm = Current(displayName);
        dm.dmDisplayFrequency = hz;
        dm.dmFields = DM_DISPLAYFREQUENCY;
        return ChangeDisplaySettingsExW(displayName, ref dm, IntPtr.Zero, 0, IntPtr.Zero);
    }

    /// <summary>Muda a resolução e, se hz > 0, a taxa (telas virtuais); grava no registro para valer até remover a tela.</summary>
    public static int SetResolution(string displayName, int width, int height, int hz = 0)
    {
        var dm = Current(displayName);
        if (dm.dmPelsWidth == width && dm.dmPelsHeight == height && (hz <= 0 || dm.dmDisplayFrequency == hz)) return 0;
        dm.dmPelsWidth = width; dm.dmPelsHeight = height;
        dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT;
        if (hz > 0) { dm.dmDisplayFrequency = hz; dm.dmFields |= DM_DISPLAYFREQUENCY; }
        return ChangeDisplaySettingsExW(displayName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
    }

    /// <summary>Taxas que o monitor aceita numa resolução.</summary>
    public static List<int> Rates(string displayName, int width, int height)
    {
        var rates = new SortedSet<int>();
        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettingsW(displayName, i, ref dm); i++)
            if (dm.dmPelsWidth == width && dm.dmPelsHeight == height) rates.Add(dm.dmDisplayFrequency);
        return rates.ToList();
    }

    const int DM_POSITION = 0x20, DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000;
    const int CDS_UPDATEREGISTRY = 0x1, CDS_NORESET = 0x10000000, DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;

    /// <summary>A saída existe e tem monitor ligado (mesmo apagada).</summary>
    public static bool HasMonitor(string displayName)
    {
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        return EnumDisplayDevicesW(displayName, 0, ref dd, 0);
    }

    /// <summary>Nome da placa de uma saída (ex. "Parsec Virtual Display Adapter").</summary>
    public static string AdapterName(string displayName)
    {
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (int i = 0; EnumDisplayDevicesW(null, i, ref dd, 0); i++, dd.cb = Marshal.SizeOf<DISPLAY_DEVICE>())
            if (dd.DeviceName.Equals(displayName, StringComparison.OrdinalIgnoreCase)) return dd.DeviceString;
        return "";
    }

    /// <summary>Que monitor está em cada saída ligada, para o registro (ex. "\\.\DISPLAY2=MRG3134").</summary>
    public static string Map() => string.Join(", ", DisplayState.Capture().Monitors.Select(m => $"{m.DeviceName}={string.Join("+", MonitorsOf(m.DeviceName).Select(x => x.Pnp + (x.Active ? "" : "(inativo)")))}"));

    /// <summary>A tela faz parte da área de trabalho (não está apagada).</summary>
    public static bool IsAttached(string displayName)
    {
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (int i = 0; EnumDisplayDevicesW(null, i, ref dd, 0); i++, dd.cb = Marshal.SizeOf<DISPLAY_DEVICE>())
            if (dd.DeviceName.Equals(displayName, StringComparison.OrdinalIgnoreCase)) return (dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
        return false;
    }

    /// <summary>Tira as telas da área de trabalho (ficam apagadas, como no Win+P). Não serve para a principal.</summary>
    public static bool Detach(IEnumerable<string> names)
    {
        foreach (var n in names)
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>(), dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT };
            ChangeDisplaySettingsExW(n, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
        }
        return ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0;
    }

    /// <summary>
    /// Religa telas apagadas, cada uma no tamanho e posição dados. Se o Windows não religar alguma, manda "Estender"
    /// (liga todas) e põe as posições de novo. Verdadeiro se todas voltaram.
    /// </summary>
    public static bool Attach(IReadOnlyDictionary<string, System.Drawing.Rectangle> rects)
    {
        if (rects.Count == 0) return true;
        void Put()
        {
            foreach (var (n, r) in rects)
            {
                var dm = new DEVMODE
                {
                    dmSize = (short)Marshal.SizeOf<DEVMODE>(), dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT,
                    dmPositionX = r.X, dmPositionY = r.Y, dmPelsWidth = r.Width, dmPelsHeight = r.Height,
                };
                ChangeDisplaySettingsExW(n, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
            }
            ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }
        Put();
        Thread.Sleep(500);
        if (rects.Keys.All(IsAttached)) return true;
        ExtendAll();
        Thread.Sleep(1500);
        Put();
        Thread.Sleep(500);
        return rects.Keys.All(IsAttached);
    }

    /// <summary>Religa uma tela só, sem mexer nas outras (não usa Estender). Devolve o código do Windows (0 = ok).</summary>
    public static int AttachOnly(string name, System.Drawing.Rectangle r)
    {
        var dm = new DEVMODE
        {
            dmSize = (short)Marshal.SizeOf<DEVMODE>(), dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT,
            dmPositionX = r.X, dmPositionY = r.Y, dmPelsWidth = r.Width, dmPelsHeight = r.Height,
        };
        int code = ChangeDisplaySettingsExW(name, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
        int apply = ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        return code != 0 ? code : apply;
    }

    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint numPaths, IntPtr paths, uint numModes, IntPtr modes, uint flags);
    const uint SDC_TOPOLOGY_EXTEND = 0x4, SDC_APPLY = 0x80;

    /// <summary>
    /// Põe o Windows em "Estender" com todas as telas. Quando uma tela nova (virtual) aparece, o Windows pode
    /// passar a duplicar o notebook no óculos (visto em 22/12/2026); isto desfaz. Devolve o código do Windows (0 = ok).
    /// </summary>
    public static int ExtendAll() => SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_TOPOLOGY_EXTEND | SDC_APPLY);

    /// <summary>Volta todos os monitores ao que está gravado no registro.</summary>
    public static void RestoreAll() => ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
}
