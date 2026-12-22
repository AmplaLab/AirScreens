// Impede o ponteiro de entrar na tela do próprio óculos: lá só existe a janela de desenho, e o clique não faria nada.
using System.Drawing;
using System.Runtime.InteropServices;

namespace AirScreens;

public sealed class MouseGuard : IDisposable
{
    readonly Rectangle _forbidden;
    readonly Func<Point, Point> _nearestAllowed;
    readonly HookProc _proc; // mantém o delegado vivo enquanto o gancho existir
    readonly IntPtr _hook;

    /// <summary>Precisa ser criado numa thread com laço de mensagens (a thread da janela).</summary>
    public MouseGuard(Rectangle glassesRect, Func<Point, Point> nearestAllowed)
    {
        _forbidden = glassesRect;
        _nearestAllowed = nearestAllowed;
        _proc = Hook;
        _hook = SetWindowsHookExW(WH_MOUSE_LL, _proc, GetModuleHandleW(null), 0);
    }

    /// <summary>Ponto permitido mais perto de <paramref name="p"/>, se ele estiver na área proibida; senão o próprio ponto.</summary>
    public static Point ClampOut(Point p, Rectangle forbidden, IReadOnlyList<Rectangle> allowed)
    {
        if (!forbidden.Contains(p) || allowed.Count == 0) return p;
        Point best = p; long bestD = long.MaxValue;
        foreach (var r in allowed)
        {
            var q = new Point(Math.Clamp(p.X, r.Left, r.Right - 1), Math.Clamp(p.Y, r.Top, r.Bottom - 1));
            long d = (long)(q.X - p.X) * (q.X - p.X) + (long)(q.Y - p.Y) * (q.Y - p.Y);
            if (d < bestD) { bestD = d; best = q; }
        }
        return best;
    }

    IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && wParam == WM_MOUSEMOVE)
        {
            var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var p = new Point(info.x, info.y);
            if (_forbidden.Contains(p))
            {
                var q = _nearestAllowed(p);
                SetCursorPos(q.X, q.Y);
                return 1; // descarta o movimento que entraria no óculos
            }
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose() { if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook); }

    const int WH_MOUSE_LL = 14;
    static readonly IntPtr WM_MOUSEMOVE = 0x200;
    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct MSLLHOOKSTRUCT { public int x, y; public uint mouseData, flags, time; public IntPtr extra; }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookExW(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string? name);
}
