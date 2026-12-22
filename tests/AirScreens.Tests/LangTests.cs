using System.Globalization;
using AirScreens;

namespace AirScreens.Tests;

[Collection("idioma")]
public class LangTests
{
    [Theory]
    [InlineData("auto", "pt-BR", false)]
    [InlineData("auto", "pt-PT", false)]
    [InlineData("auto", "en-US", true)]
    [InlineData("auto", "es-ES", true)]
    [InlineData(null, "pt-BR", false)]
    [InlineData("en", "pt-BR", true)]
    [InlineData("pt", "en-US", false)]
    public void EscolheOIdioma(string? escolha, string windows, bool ingles)
    {
        L.Set(escolha, new CultureInfo(windows));
        Assert.Equal(ingles, L.En);
        Assert.Equal(ingles ? "Recenter" : "Recentralizar", L.T("Recentralizar", "Recenter"));
        L.Set("pt", CultureInfo.InvariantCulture);
    }
}

[CollectionDefinition("idioma", DisableParallelization = true)]
public class IdiomaCollection { }
