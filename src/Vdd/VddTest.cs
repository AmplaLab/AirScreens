// Modo --teste-vdd: cria uma tela virtual da Parsec na placa do óculos e diz onde ela apareceu.
using Vortice.DXGI;

namespace AirScreens;

public static class VddTest
{
    /// <summary>Devolve o driver aberto com uma tela criada (índice em <paramref name="index"/>), ou nulo se não deu.</summary>
    public static ParsecVdd? Prepare(out int index, out VddKeepAlive? keep)
    {
        index = -1; keep = null;
        var st = ParsecVdd.QueryStatus();
        Console.WriteLine(ParsecVdd.StatusText(st));
        if (st != VddStatus.Ok) return null;

        var codes = Displays.GlassesPnpCodes();
        long? luid = null; string? gpu = null;
        using (var f = DXGI.CreateDXGIFactory1<IDXGIFactory1>())
            for (uint ai = 0; f.EnumAdapters1(ai, out var ad).Success; ai++)
                using (ad)
                    for (uint oi = 0; ad.EnumOutputs(oi, out var o).Success; oi++)
                        using (o)
                            if (codes.Contains(Displays.MonitorPnp(o.Description.DeviceName) ?? "") && luid == null)
                            {
                                var l = ad.Description1.Luid;
                                luid = ParsecVdd.LuidToInt64(l.LowPart, l.HighPart);
                                gpu = ad.Description1.Description;
                            }
        if (luid == null) { Console.WriteLine("Óculos não encontrado: ligue e ponha no rosto antes do teste."); return null; }

        var vdd = ParsecVdd.Open();
        Console.WriteLine($"Driver da Parsec versão 0.{vdd.Version()}. Pondo as telas virtuais na placa '{gpu}'.");
        vdd.SetRenderAdapter(luid.Value);
        var before = Outputs.List().Select(o => o.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        index = vdd.AddDisplay();
        keep = new VddKeepAlive(vdd);
        Console.WriteLine($"Tela virtual criada (índice {index}). Esperando o Windows mostrar...");

        for (int i = 0; i < 20; i++)
        {
            Thread.Sleep(500);
            var nova = Outputs.List().FirstOrDefault(o => !before.Contains(o.DeviceName));
            if (nova == null) continue;
            int ext = Displays.ExtendAll();
            Console.WriteLine($"Telas estendidas (código {ext}).");
            Thread.Sleep(1500);
            bool same = nova.AdapterLuid == luid.Value;
            Console.WriteLine($"Tela virtual = {nova.DeviceName} (monitor {nova.Pnp}) na placa '{nova.AdapterName}' " +
                              (same ? "(MESMA placa do óculos: ok)" : "(OUTRA placa: problema)"));
            return vdd;
        }
        Console.WriteLine("A tela virtual não apareceu no Windows em 10 s.");
        return vdd;
    }
}
