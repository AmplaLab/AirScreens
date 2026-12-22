// Telas virtuais da Parsec que sobraram de uma execução anterior (fechada à força): o driver as apaga sozinho
// alguns segundos depois. Esperar antes de criar as novas, senão as velhas são contadas como novas e somem logo.
using System.Runtime.InteropServices;

namespace AirScreens;

public static class StaleDisplays
{
    const uint FilterEnumerator = 0x1, FilterPresent = 0x100;
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint len, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] buffer, uint len, uint flags);

    public static int CountParsec(IEnumerable<string> monitorIds) =>
        monitorIds.Count(id => id.StartsWith(@"DISPLAY\PSCCDD0\", StringComparison.OrdinalIgnoreCase));

    /// <summary>Monitores presentes no Windows (DISPLAY\...), ligados ou não à área de trabalho.</summary>
    public static IReadOnlyList<string> PresentMonitors()
    {
        const uint flags = FilterEnumerator | FilterPresent;
        if (CM_Get_Device_ID_List_SizeW(out uint len, "DISPLAY", flags) != 0 || len == 0) return Array.Empty<string>();
        var buf = new char[len];
        if (CM_Get_Device_ID_ListW("DISPLAY", buf, len, flags) != 0) return Array.Empty<string>();
        return new string(buf).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    public static int CountPresent() => CountParsec(PresentMonitors());

    /// <summary>Espera a contagem chegar a zero ou o tempo acabar; devolve quantas ainda restam.</summary>
    public static int WaitGone(Func<int> count, Action<int> sleep, int timeoutMs, int stepMs)
    {
        int waited = 0, n = count();
        while (n > 0 && waited < timeoutMs) { sleep(stepMs); waited += stepMs; n = count(); }
        return n;
    }
}
