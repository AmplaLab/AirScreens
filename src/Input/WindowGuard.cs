// Nenhuma janela fica na tela do próprio óculos: lá ela ficaria escondida atrás do desenho. Leva para a tela do centro.
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace AirScreens;

public sealed class WindowGuard : IDisposable
{
    readonly IntPtr _glassesMonitor, _own;
    readonly Rectangle _center;
    readonly System.Threading.Timer _timer;
    int _busy;

    public int Moved { get; private set; }

    public WindowGuard(IntPtr glassesMonitor, Rectangle centerRect, IntPtr ownWindow)
    {
        _glassesMonitor = glassesMonitor; _center = centerRect; _own = ownWindow;
        _timer = new System.Threading.Timer(_ => Sweep(), null, 500, 500);
    }

    /// <summary>Mesmo tamanho (limitado ao da tela), centrada em <paramref name="target"/>.</summary>
    public static Rectangle Recenter(Rectangle window, Rectangle target)
    {
        int w = Math.Min(window.Width, target.Width), h = Math.Min(window.Height, target.Height);
        return new Rectangle(target.Left + (target.Width - w) / 2, target.Top + (target.Height - h) / 2, w, h);
    }

    static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
        { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    void Sweep()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            var found = new List<IntPtr>();
            EnumWindows((h, _) =>
            {
                if (h == _own || !IsWindowVisible(h) || IsIconic(h)) return true;
                if (MonitorFromWindow(h, MONITOR_DEFAULTTONULL) != _glassesMonitor) return true;
                long ex = GetWindowLongPtrW(h, GWL_EXSTYLE).ToInt64();
                if ((ex & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                var cls = new StringBuilder(64); GetClassNameW(h, cls, cls.Capacity);
                if (ShellClasses.Contains(cls.ToString())) return true;
                found.Add(h);
                return true;
            }, IntPtr.Zero);

            foreach (var h in found)
            {
                bool max = IsZoomed(h);
                if (max) ShowWindow(h, SW_RESTORE);
                if (!GetWindowRect(h, out var r)) continue;
                var n = Recenter(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), _center);
                SetWindowPos(h, IntPtr.Zero, n.X, n.Y, n.Width, n.Height, SWP_NOZORDER | SWP_NOACTIVATE);
                if (max) ShowWindow(h, SW_MAXIMIZE);
                Moved++;
            }
        }
        catch { }
        finally { Volatile.Write(ref _busy, 0); }
    }

    public void Dispose() => _timer.Dispose();

    const int GWL_EXSTYLE = -20, DWMWA_CLOAKED = 14, SW_RESTORE = 9, SW_MAXIMIZE = 3;
    const long WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    const uint MONITOR_DEFAULTTONULL = 0, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
}
