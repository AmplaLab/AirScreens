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
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        if (!EnumDisplayDevicesW(displayName, 0, ref dd, 0)) return null;
        var p = dd.DeviceID.Split('\\'); // MONITOR\MRG3131\{...}\0001
        return p.Length > 1 ? p[1] : null;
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

    /// <summary>Muda a resolução (tela virtual larga); grava no registro para valer até remover a tela.</summary>
    public static int SetResolution(string displayName, int width, int height)
    {
        var dm = Current(displayName);
        if (dm.dmPelsWidth == width && dm.dmPelsHeight == height) return 0;
        dm.dmPelsWidth = width; dm.dmPelsHeight = height;
        dm.dmFields = 0x00080000 | 0x00100000; // DM_PELSWIDTH | DM_PELSHEIGHT
        return ChangeDisplaySettingsExW(displayName, ref dm, IntPtr.Zero, 0x1 /* CDS_UPDATEREGISTRY */, IntPtr.Zero);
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
