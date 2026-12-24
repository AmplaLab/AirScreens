// Janela "Sobre": o que o programa faz e a versão. A versão vem do AirScreens.csproj (o instalador lê do mesmo lugar).
using System.Reflection;

namespace AirScreens;

public static class About
{
    public const string Site = "https://github.com/AmplaLab/AirScreens";

    public static string Version =>
        typeof(About).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

    public static string Title => L.T("Sobre o AirScreens", "About AirScreens");

    public static string Text => L.T(
        $"AirScreens\nVersão {Version}\n\n" +
        "Mostra telas virtuais do Windows paradas em volta da sua cabeça no óculos XREAL Air 2: você vira a cabeça e vê a outra tela.\n\n" +
        "•  1, 2 ou 3 telas, ou uma tela larga\n" +
        "•  tamanho, distância, altura e curvatura ajustáveis\n" +
        "•  pode apagar as outras telas e usar só o óculos\n" +
        "•  atalhos no teclado, no controle e no botão de trás do ROG Ally\n\n" +
        "Ao sair, o Windows volta a ficar como estava antes.\n\n" +
        $"Programa livre e gratuito (licença MIT). Projeto independente, sem ligação com a XREAL.\n{Site}",
        $"AirScreens\nVersion {Version}\n\n" +
        "Shows virtual Windows screens that stay still around your head in the XREAL Air 2 glasses: turn your head to see the other screen.\n\n" +
        "•  1, 2 or 3 screens, or one ultrawide screen\n" +
        "•  adjustable size, gap, height and curvature\n" +
        "•  can turn the other screens off and use only the glasses\n" +
        "•  shortcuts on the keyboard, the controller and the ROG Ally back button\n\n" +
        "When you exit, Windows goes back to how it was before.\n\n" +
        $"Free and open source (MIT license). Independent project, not affiliated with XREAL.\n{Site}");

    public static void Show(IWin32Window? owner = null) =>
        MessageBox.Show(owner, Text, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
}