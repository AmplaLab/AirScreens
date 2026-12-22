// Atalhos no controle (ROG Ally ou qualquer controle XInput): segurar View + Menu e apertar um botão.
using System.Runtime.InteropServices;

namespace AirScreens;

public enum PadAction { Recenter, PointerToLooked, Bigger, Smaller, Apart, Together }

/// <summary>Lê os botões de cada quadro e devolve a ação só no toque (borda de subida) com View + Menu seguros.</summary>
public sealed class GamepadChords
{
    const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Menu = 0x0010, View = 0x0020, A = 0x1000, B = 0x2000;
    const ushort Combo = View | Menu;
    static readonly (ushort Button, PadAction Action)[] Map =
    {
        (A, PadAction.Recenter), (B, PadAction.PointerToLooked),
        (Up, PadAction.Bigger), (Down, PadAction.Smaller), (Right, PadAction.Apart), (Left, PadAction.Together),
    };
    ushort _prev;

    public IEnumerable<PadAction> Update(ushort buttons)
    {
        var acts = new List<PadAction>();
        bool comboNow = (buttons & Combo) == Combo, comboBefore = (_prev & Combo) == Combo;
        if (comboNow && comboBefore)
            foreach (var (b, a) in Map)
                if ((buttons & b) != 0 && (_prev & b) == 0) acts.Add(a);
        _prev = buttons;
        return acts;
    }
}

/// <summary>Junta os botões de todos os controles XInput ligados (até 4).</summary>
public static class XInput
{
    [StructLayout(LayoutKind.Sequential)]
    struct State { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }

    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out State state);

    static readonly long[] _retryAt = new long[4];

    public static ushort Buttons()
    {
        ushort all = 0;
        long now = Environment.TickCount64;
        for (uint i = 0; i < 4; i++)
        {
            if (now < _retryAt[i]) continue; // controle ausente: só tenta de novo a cada 2 s (a consulta é lenta)
            try
            {
                if (XInputGetState(i, out var s) == 0) all |= s.Buttons;
                else _retryAt[i] = now + 2000;
            }
            catch (DllNotFoundException) { _retryAt[i] = long.MaxValue; }
        }
        return all;
    }
}
