using System.Globalization;
using AirScreens;

namespace AirScreens.Tests;

[Collection("idioma")]
public class AboutTests
{
    [Fact]
    public void Versao_TresNumeros_SemCodigoDoCommit() => Assert.Matches(@"^\d+\.\d+\.\d+$", About.Version);

    [Theory]
    [InlineData("pt", "Versão ", "sem ligação com a XREAL")]
    [InlineData("en", "Version ", "not affiliated with XREAL")]
    public void Texto_TemVersaoEExplicacao(string idioma, string versao, string aviso)
    {
        L.Set(idioma, CultureInfo.InvariantCulture);
        var t = About.Text;
        L.Set("pt", CultureInfo.InvariantCulture);
        Assert.Contains(versao + About.Version, t);
        Assert.Contains(aviso, t);
        Assert.Contains(About.Site, t);
    }
}