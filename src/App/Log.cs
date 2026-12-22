// Registro simples em %LOCALAPPDATA%\AirScreens\airscreens.log, para entender o que aconteceu quando algo falha.
namespace AirScreens;

public static class Log
{
    static readonly object Lock = new();
    public static string PathFile => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirScreens", "airscreens.log");

    public static void Write(string text)
    {
        try
        {
            lock (Lock)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PathFile)!);
                File.AppendAllText(PathFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {text}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
