// Saídas de vídeo (monitores) vistas pelo DXGI, com a placa de cada uma.
using System.Drawing;
using Vortice.DXGI;

namespace AirScreens;

public sealed record OutputRef(string DeviceName, long AdapterLuid, string AdapterName, Rectangle Desktop, string Pnp);

public static class Outputs
{
    public static List<OutputRef> List()
    {
        var r = new List<OutputRef>();
        using var f = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint ai = 0; f.EnumAdapters1(ai, out var ad).Success; ai++)
            using (ad)
            {
                var l = ad.Description1.Luid;
                long luid = ParsecVdd.LuidToInt64(l.LowPart, l.HighPart);
                for (uint oi = 0; ad.EnumOutputs(oi, out var o).Success; oi++)
                    using (o)
                    {
                        var d = o.Description; var c = d.DesktopCoordinates;
                        r.Add(new OutputRef(d.DeviceName, luid, ad.Description1.Description,
                            Rectangle.FromLTRB(c.Left, c.Top, c.Right, c.Bottom), Displays.MonitorPnp(d.DeviceName) ?? ""));
                    }
            }
        return r;
    }

    /// <summary>Abre a placa e a saída de um monitor pelo nome (\\.\DISPLAYn). Quem chama libera as duas.</summary>
    public static bool TryOpen(string deviceName, out IDXGIAdapter1 adapter, out IDXGIOutput output)
    {
        adapter = null!; output = null!;
        using var f = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint ai = 0; f.EnumAdapters1(ai, out var ad).Success; ai++)
        {
            for (uint oi = 0; ad.EnumOutputs(oi, out var o).Success; oi++)
            {
                if (o.Description.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase)) { adapter = ad; output = o; return true; }
                o.Dispose();
            }
            ad.Dispose();
        }
        return false;
    }
}
