// Quantas telas virtuais e de que tamanho, para cada escolha da janela de configurações.
using System.Drawing;

namespace AirScreens;

public enum ScreenMode { Uma, Duas, Tres, Larga }

public static class ScreenModes
{
    public static int Count(ScreenMode m) => m switch { ScreenMode.Duas => 2, ScreenMode.Tres => 3, _ => 1 };
    public static Size Resolution(ScreenMode m) => m == ScreenMode.Larga ? new Size(3840, 1080) : new Size(1920, 1080);
    public static string Name(ScreenMode m) => m switch
    {
        ScreenMode.Uma => L.T("1 tela", "1 screen"), ScreenMode.Duas => L.T("2 telas", "2 screens"), ScreenMode.Tres => L.T("3 telas", "3 screens"), _ => L.T("Tela larga", "Ultrawide"),
    };
}
