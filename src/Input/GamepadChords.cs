// Atalhos no controle (ROG Ally ou qualquer controle XInput): segurar View + Menu, ou tocar no botão de trás do Ally
// (RearButton), e apertar um botão.
using System.Runtime.InteropServices;

namespace AirScreens;

public enum PadAction { Recenter, PointerToLooked, Bigger, Smaller, Apart, Together, OnlyGlasses, Snapshot, PreviousMode, NextMode, Lower, Higher, Curve, Exit }

/// <summary>Lê os botões de cada quadro e devolve a ação só no toque (borda de subida) com View + Menu seguros.</summary>
public sealed class GamepadChords
{
    const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Menu = 0x0010, View = 0x0020, L3 = 0x0040, R3 = 0x0080,
        LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
    /// <summary>Gatilhos como botões, em dois bits que o XInput não usa.</summary>
    public const ushort LT = 0x0400, RT = 0x0800;
    const ushort Combo = View | Menu;
    static readonly (ushort Button, PadAction Action)[] Map =
    {
        (A, PadAction.Recenter), (B, PadAction.PointerToLooked),
        (Up, PadAction.Bigger), (Down, PadAction.Smaller), (Right, PadAction.Apart), (Left, PadAction.Together),
        (X, PadAction.OnlyGlasses), (Y, PadAction.Snapshot), (LB, PadAction.PreviousMode), (RB, PadAction.NextMode),
        (LT, PadAction.Lower), (RT, PadAction.Higher), (L3, PadAction.Curve), (R3, PadAction.Exit),
    };
    public static IEnumerable<PadAction> Actions => Map.Select(m => m.Action);

    /// <summary>Gatilho apertado além da metade conta como botão.</summary>
    public static ushort Triggers(byte lt, byte rt) => (ushort)((lt > 127 ? LT : 0) | (rt > 127 ? RT : 0));

    ushort _prev;
    bool _heldBefore;

    public IEnumerable<PadAction> Update(ushort buttons, bool rear = false)
    {
        var acts = new List<PadAction>();
        bool held = rear || (buttons & Combo) == Combo;
        if (held && _heldBefore)
            foreach (var (b, a) in Map)
                if ((buttons & b) != 0 && (_prev & b) == 0) acts.Add(a);
        _prev = buttons;
        _heldBefore = held;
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
                if (XInputGetState(i, out var s) == 0) all |= (ushort)(s.Buttons & ~(GamepadChords.LT | GamepadChords.RT) | GamepadChords.Triggers(s.LT, s.RT));
                else _retryAt[i] = now + 2000;
            }
            catch (DllNotFoundException) { _retryAt[i] = long.MaxValue; }
        }
        return all;
    }
}
