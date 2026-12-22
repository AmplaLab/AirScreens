// Ícone do AirScreens (três telas em arco), embutido no programa.
namespace AirScreens;

public static class AppIcon
{
    /// <summary>O ícone no tamanho pedido (o Windows escolhe a imagem mais próxima do arquivo .ico).</summary>
    public static Icon Get(int size)
    {
        try
        {
            using var s = typeof(AppIcon).Assembly.GetManifestResourceStream("airscreens.ico");
            if (s != null) return new Icon(s, size, size);
        }
        catch { }
        return SystemIcons.Application;
    }
}
