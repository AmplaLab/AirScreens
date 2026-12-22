// Controle do driver de monitor virtual da Parsec (Parsec VDD 0.45).
// Códigos e GUIDs do projeto aberto nomi-san/parsec-vdd (core/parsec-vdd.h, licença MIT).
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AirScreens;

public enum VddStatus { Ok, NaoInstalado, Desabilitado, ReiniciarPc, Erro }

public sealed class ParsecVdd : IDisposable
{
    const uint IoctlAdd = 0x0022e004, IoctlRemove = 0x0022a008, IoctlUpdate = 0x0022a00c,
               IoctlVersion = 0x0022e010, IoctlSetRenderAdapter = 0x0022a014;

    static readonly Guid AdapterGuid = new("00b41627-04c4-429e-a26e-0265cf50c8fa");
    static readonly Guid ClassGuid = new("4d36e968-e325-11ce-bfc1-08002be10318");
    const string HardwareId = @"Root\Parsec\VDA";

    readonly SafeFileHandle _h;
    readonly object _lock = new();

    ParsecVdd(SafeFileHandle h) => _h = h;

    // ---------- partes puras ----------

    /// <summary>Índice da tela em 16 bits, byte mais significativo primeiro.</summary>
    public static byte[] RemoveBuffer(int index) => new[] { (byte)((index >> 8) & 0xFF), (byte)(index & 0xFF) };

    /// <summary>Byte 0 = 0, bytes 1–8 = LUID da placa de vídeo (little-endian).</summary>
    public static byte[] RenderAdapterBuffer(long luid)
    {
        var b = new byte[9];
        BitConverter.TryWriteBytes(b.AsSpan(1), luid);
        return b;
    }

    public static long LuidToInt64(uint lowPart, int highPart) => ((long)highPart << 32) | lowPart;

    // ---------- driver ----------

    public static VddStatus QueryStatus()
    {
        var set = SetupDiGetClassDevsW(ClassGuid, null, IntPtr.Zero, DIGCF_PRESENT);
        if (set == new IntPtr(-1)) return VddStatus.Erro;
        try
        {
            var info = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            var buf = new byte[1024];
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                if (!SetupDiGetDeviceRegistryPropertyW(set, ref info, SPDRP_HARDWAREID, out _, buf, (uint)buf.Length, out uint size)) continue;
                var ids = System.Text.Encoding.Unicode.GetString(buf, 0, (int)size).Split('\0', StringSplitOptions.RemoveEmptyEntries);
                if (!ids.Any(x => x.Equals(HardwareId, StringComparison.OrdinalIgnoreCase))) continue;
                if (CM_Get_DevNode_Status(out uint st, out uint prob, info.DevInst, 0) != 0) return VddStatus.Erro;
                if ((st & (DN_DRIVER_LOADED | DN_STARTED)) != 0) return VddStatus.Ok;
                if ((st & DN_HAS_PROBLEM) != 0)
                    return prob switch
                    {
                        CM_PROB_NEED_RESTART => VddStatus.ReiniciarPc,
                        CM_PROB_DISABLED or CM_PROB_HARDWARE_DISABLED or CM_PROB_DISABLED_SERVICE => VddStatus.Desabilitado,
                        _ => VddStatus.Erro,
                    };
                return VddStatus.Erro;
            }
            return VddStatus.NaoInstalado;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    public static string StatusText(VddStatus s) => s switch
    {
        VddStatus.Ok => "Driver de monitor virtual pronto.",
        VddStatus.NaoInstalado => L.T("O driver de monitor virtual da Parsec não está instalado (parsec-vdd-0.45.0.0.exe).", "The Parsec Virtual Display Driver is not installed (parsec-vdd-0.45.0.0.exe)."),
        VddStatus.Desabilitado => L.T("O driver de monitor virtual da Parsec está desabilitado no Gerenciador de Dispositivos.", "The Parsec Virtual Display Driver is disabled in Device Manager."),
        VddStatus.ReiniciarPc => L.T("Reinicie o computador para terminar a instalação do driver da Parsec.", "Restart the computer to finish installing the Parsec driver."),
        _ => L.T("O driver de monitor virtual da Parsec está com erro.", "The Parsec Virtual Display Driver reports an error."),
    };

    public static ParsecVdd Open()
    {
        var set = SetupDiGetClassDevsW(AdapterGuid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) throw new Win32Exception();
        try
        {
            var itf = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
            for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, AdapterGuid, i, ref itf); i++)
            {
                SetupDiGetDeviceInterfaceDetailW(set, ref itf, IntPtr.Zero, 0, out uint need, IntPtr.Zero);
                var detail = Marshal.AllocHGlobal((int)need);
                try
                {
                    Marshal.WriteInt32(detail, 8); // cbSize de SP_DEVICE_INTERFACE_DETAIL_DATA_W em 64 bits
                    if (!SetupDiGetDeviceInterfaceDetailW(set, ref itf, detail, need, out _, IntPtr.Zero)) continue;
                    var path = Marshal.PtrToStringUni(detail + 4)!;
                    var h = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero,
                        OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL | FILE_FLAG_NO_BUFFERING | FILE_FLAG_OVERLAPPED | FILE_FLAG_WRITE_THROUGH, IntPtr.Zero);
                    if (!h.IsInvalid) return new ParsecVdd(h);
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        throw new InvalidOperationException(L.T("Não consegui abrir o driver de monitor virtual da Parsec.", "Could not open the Parsec Virtual Display Driver."));
    }

    int Io(uint code, byte[]? data, uint timeoutMs = 1000)
    {
        lock (_lock)
        {
            var input = new byte[32];
            data?.AsSpan(0, Math.Min(data.Length, 32)).CopyTo(input);
            var output = new byte[4];
            using var ev = new ManualResetEvent(false);
            var ov = new NativeOverlapped { EventHandle = ev.SafeWaitHandle.DangerousGetHandle() };
            unsafe
            {
                fixed (byte* pin = input, pout = output)
                {
                    if (!DeviceIoControl(_h, code, pin, (uint)input.Length, pout, (uint)output.Length, IntPtr.Zero, &ov)
                        && Marshal.GetLastWin32Error() != ERROR_IO_PENDING) return -1;
                    if (!GetOverlappedResultEx(_h, &ov, out _, timeoutMs, false))
                    {
                        // não deixa a operação viva apontando para memória que vai ser liberada
                        CancelIoEx(_h, &ov);
                        GetOverlappedResult(_h, &ov, out _, true);
                        return -1;
                    }
                }
            }
            return BitConverter.ToInt32(output, 0);
        }
    }

    public int Version() => Io(IoctlVersion, null);
    public void Ping() => Io(IoctlUpdate, null);
    // criar/remover tela demora (o Windows reorganiza as telas): espera até 5 s
    public int AddDisplay() { int i = Io(IoctlAdd, null, 5000); Ping(); return i; }
    public void RemoveDisplay(int index) { Io(IoctlRemove, RemoveBuffer(index), 5000); Ping(); }
    public void SetRenderAdapter(long luid) => Io(IoctlSetRenderAdapter, RenderAdapterBuffer(luid));

    public void Dispose() => _h.Dispose();

    // ---------- Win32 ----------
    const uint DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10, SPDRP_HARDWAREID = 0x1;
    const uint DN_DRIVER_LOADED = 0x2, DN_STARTED = 0x8, DN_HAS_PROBLEM = 0x400;
    const uint CM_PROB_NEED_RESTART = 0x0E, CM_PROB_DISABLED = 0x16, CM_PROB_HARDWARE_DISABLED = 0x1D, CM_PROB_DISABLED_SERVICE = 0x20;
    const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
    const uint FILE_ATTRIBUTE_NORMAL = 0x80, FILE_FLAG_NO_BUFFERING = 0x20000000, FILE_FLAG_OVERLAPPED = 0x40000000, FILE_FLAG_WRITE_THROUGH = 0x80000000;

    [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevsW(in Guid classGuid, string? enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref SP_DEVINFO_DATA data, uint prop, out uint regType, byte[] buf, uint size, out uint required);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, in Guid guid, uint index, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint size, out uint required, IntPtr devInfo);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool DeviceIoControl(SafeFileHandle h, uint code, byte* inBuf, uint inSize, byte* outBuf, uint outSize, IntPtr returned, NativeOverlapped* ov);
    const int ERROR_IO_PENDING = 997;
    [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool CancelIoEx(SafeFileHandle h, NativeOverlapped* ov);
    [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool GetOverlappedResult(SafeFileHandle h, NativeOverlapped* ov, out uint transferred, bool wait);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool GetOverlappedResultEx(SafeFileHandle h, NativeOverlapped* ov, out uint transferred, uint ms, bool alertable);
}

/// <summary>Mantém as telas virtuais vivas: o driver remove tudo se ficar ~1 s sem ping.</summary>
public sealed class VddKeepAlive : IDisposable
{
    readonly System.Threading.Timer _t;
    public VddKeepAlive(ParsecVdd vdd) => _t = new System.Threading.Timer(_ => { try { vdd.Ping(); } catch { } }, null, 0, 500);
    public void Dispose() => _t.Dispose();
}
