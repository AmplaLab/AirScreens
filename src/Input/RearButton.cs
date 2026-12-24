// Botão de trás do ROG Ally (M1/M2) para os atalhos. O XInput não mostra esse botão, e enquanto ele está seguro o Ally
// não passa os outros botões (medido em 24/12/2026). Por isso: um toque nele "arma" o atalho por 3 segundos e o próximo
// botão vale; dois toques recentralizam. Se no Armoury Crate ele tiver uma tecla F1 a F24, também dá para segurar.
using System.Runtime.InteropServices;

namespace AirScreens;

/// <summary>Parte pura: recebe o que o botão de trás envia e diz se o atalho está valendo.</summary>
public sealed class RearButton
{
    public const long ArmMs = 3_000, DoubleMs = 500;
    const byte Press = 0xA5, Release = 0x00, WithA = 0xA0, WithB = 0x3E;

    bool _asusDown, _keyDown, _used, _double;
    long _armedUntil = long.MinValue, _tapAt = long.MinValue / 2;
    PadAction? _action;

    /// <summary>Código do relatório da ASUS (modo Gamepad).</summary>
    public void Asus(byte code, long now)
    {
        if (code == Press) { if (!_asusDown) { _asusDown = true; Pressed(now); } return; }
        if (!_asusDown) return;
        if (code == Release) { _asusDown = false; Released(now); return; }
        _used = true;
        if (code == WithA) _action = PadAction.Recenter;
        else if (code == WithB) _action = PadAction.PointerToLooked;
    }

    /// <summary>Tecla do teclado interno do Ally: só F1 a F24 contam como botão de trás.</summary>
    public void Key(int vk, bool down, long now)
    {
        if (vk < 0x70 || vk > 0x87 || down == _keyDown) return;
        _keyDown = down;
        if (down) Pressed(now); else Released(now);
    }

    void Pressed(long now)
    {
        _used = false;
        _double = now - _tapAt <= DoubleMs;
    }

    void Released(long now)
    {
        _tapAt = long.MinValue / 2;
        _armedUntil = long.MinValue;
        if (_used) return;
        if (_double) { _action = PadAction.Recenter; return; }
        _tapAt = now;
        _armedUntil = now + ArmMs;
    }

    public bool Active(long now) => _keyDown || now < _armedUntil;

    /// <summary>Ajustes que se aperta várias vezes seguidas (zoom, distância, altura, curvatura, modo).</summary>
    public static bool Repeats(PadAction a) => a is PadAction.Bigger or PadAction.Smaller or PadAction.Apart or PadAction.Together
        or PadAction.Higher or PadAction.Lower or PadAction.Curve or PadAction.NextMode or PadAction.PreviousMode;

    /// <summary>Um atalho foi usado: ajuste continua valendo por mais um prazo, sem novo toque atrás; o resto desarma.</summary>
    public void Used(PadAction a, long now)
    {
        _used = true;
        _tapAt = long.MinValue / 2;
        _armedUntil = Repeats(a) && !_keyDown ? now + ArmMs : long.MinValue;
    }

    /// <summary>Ação feita só com o botão de trás, uma vez.</summary>
    public PadAction? Take() { var a = _action; _action = null; return a; }
}
/// <summary>Escuta o teclado interno e os botões próprios do Ally (Raw Input, só leitura, também com um jogo na frente).</summary>
public sealed class RearListener : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct RID { public ushort Page, Usage; public uint Flags; public IntPtr Hwnd; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RID[] r, uint n, uint cb);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[]? b, ref uint n, uint header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")] static extern uint GetRawInputDeviceInfo(IntPtr h, uint cmd, char[]? b, ref uint n);
    const int WM_INPUT = 0xFF;
    const uint RID_INPUT = 0x10000003, RIDI_DEVICENAME = 0x20000007, RIDEV_INPUTSINK = 0x100;

    readonly RearButton _rear;
    readonly Dictionary<IntPtr, bool> _isAlly = new();

    public RearListener(RearButton rear)
    {
        _rear = rear;
        CreateHandle(new CreateParams());
        foreach (var (page, usage) in new (ushort, ushort)[] { (1, 6), (0xFF31, 0x76) }) // teclado; botões da ASUS
            if (!RegisterRawInputDevices(new[] { new RID { Page = page, Usage = usage, Flags = RIDEV_INPUTSINK, Hwnd = Handle } }, 1, (uint)Marshal.SizeOf<RID>()))
                Log.Write("botão de trás: o Windows recusou a escuta, erro " + Marshal.GetLastWin32Error());
    }

    bool IsAlly(IntPtr dev)
    {
        if (_isAlly.TryGetValue(dev, out var ok)) return ok;
        uint n = 0;
        GetRawInputDeviceInfo(dev, RIDI_DEVICENAME, null, ref n);
        var name = new char[n + 1];
        if (n > 0) GetRawInputDeviceInfo(dev, RIDI_DEVICENAME, name, ref n);
        return _isAlly[dev] = new string(name).Contains("VID_0B05", StringComparison.OrdinalIgnoreCase);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT)
        {
            // cabeçalho (tipo, tamanho, dispositivo, wParam); teclado: scan, flags, reservado, tecla; HID: tamanho, quantos, dados
            uint n = 0, header = (uint)(8 + 2 * IntPtr.Size);
            GetRawInputData(m.LParam, RID_INPUT, null, ref n, header);
            var b = new byte[n];
            if (n >= header + 8 && GetRawInputData(m.LParam, RID_INPUT, b, ref n, header) != uint.MaxValue
                && IsAlly(new IntPtr(BitConverter.ToInt64(b, 8))))
            {
                int type = BitConverter.ToInt32(b, 0), h = (int)header;
                long now = Environment.TickCount64;
                if (type == 1) _rear.Key(BitConverter.ToUInt16(b, h + 6), (BitConverter.ToUInt16(b, h + 2) & 1) == 0, now);
                else if (type == 2 && b.Length >= h + 10 && b[h + 8] == 0x5A) _rear.Asus(b[h + 9], now);
            }
        }
        base.WndProc(ref m);
    }

    public void Dispose() => DestroyHandle();
}