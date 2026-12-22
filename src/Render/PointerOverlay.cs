// Ponteiro do mouse para desenhar dentro do óculos (a cópia das telas do Windows não traz o ponteiro).
using System.Drawing;

namespace AirScreens;

public enum PointerShapeKind { Monochrome = 1, Color = 2, MaskedColor = 4 }

public sealed class PointerOverlay
{
    readonly object _lock = new();
    byte[]? _bgra;
    int _w, _h, _version;
    Point _hotspot;

    /// <summary>Converte a forma do ponteiro que o Windows entrega para BGRA com transparência.</summary>
    /// <param name="height">Para o monocromático é a altura das duas máscaras juntas (2× a do ponteiro).</param>
    public static byte[] ToBgra(PointerShapeKind kind, ReadOnlySpan<byte> shape, int width, int height, int pitch, out int w, out int h)
    {
        w = width;
        h = kind == PointerShapeKind.Monochrome ? height / 2 : height;
        var o = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int di = (y * w + x) * 4;
                if (kind == PointerShapeKind.Monochrome)
                {
                    int bit = 7 - (x & 7);
                    bool and = ((shape[y * pitch + x / 8] >> bit) & 1) != 0;
                    bool xor = ((shape[(y + h) * pitch + x / 8] >> bit) & 1) != 0;
                    if (and && !xor) continue; // transparente
                    byte c = (!and && xor) ? (byte)0xFF : (byte)0x00; // branco; preto (inclusive o "inverte")
                    o[di] = c; o[di + 1] = c; o[di + 2] = c; o[di + 3] = 0xFF;
                }
                else
                {
                    int si = y * pitch + x * 4;
                    byte b = shape[si], g = shape[si + 1], r = shape[si + 2], a = shape[si + 3];
                    if (kind == PointerShapeKind.MaskedColor)
                    {
                        if (a == 0xFF && b == 0 && g == 0 && r == 0) continue; // XOR com preto = não muda a tela
                        a = 0xFF;
                    }
                    o[di] = b; o[di + 1] = g; o[di + 2] = r; o[di + 3] = a;
                }
            }
        return o;
    }

    public void SetShape(byte[] bgra, int w, int h, Point hotspot)
    {
        lock (_lock) { _bgra = bgra; _w = w; _h = h; _hotspot = hotspot; _version++; }
    }

    /// <summary>Forma atual, se mudou desde <paramref name="lastVersion"/>.</summary>
    public bool TryTakeShape(ref int lastVersion, out byte[] bgra, out int w, out int h, out Point hotspot)
    {
        lock (_lock)
        {
            bgra = _bgra!; w = _w; h = _h; hotspot = _hotspot;
            if (_bgra == null || _version == lastVersion) return false;
            lastVersion = _version;
            return true;
        }
    }

    public Point Hotspot { get { lock (_lock) return _hotspot; } }
    public Size Size { get { lock (_lock) return new Size(_w, _h); } }
}
