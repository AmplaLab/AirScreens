using AirScreens;

namespace AirScreens.Tests;

public class DpiScaleTests
{
    [Theory]
    [InlineData(-2, 0, 150)]   // recomendado 150%, está no recomendado
    [InlineData(-2, -2, 100)]
    [InlineData(0, 0, 100)]
    [InlineData(-1, 1, 150)]
    public void Percentual(int min, int cur, int pct) => Assert.Equal(pct, DpiScale.Percent(min, cur));

    [Fact]
    public void CemPorCento_EOMinimo() => Assert.Equal(100, DpiScale.Percent(-2, DpiScale.RelFor100(-2)));
}
