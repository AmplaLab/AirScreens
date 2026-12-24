using AirScreens;

namespace AirScreens.Tests;

public class OnlyGlassesSettlingTests
{
    [Fact]
    public void SumicoLogoDepoisDeApagar_ComSensorNoUsb_Espera()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(10_000);
        Assert.True(g.Settling(11_500, sensorOnUsb: true)); // visto no ROG Ally: some 1 a 2 s depois de apagar
    }

    [Fact]
    public void SumicoQueNaoPassa_ViraQueda()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(10_000);
        Assert.False(g.Settling(10_000 + OnlyGlassesGuard.SettleMs, sensorOnUsb: true));
        Assert.True(g.Lost(16_000)); // continua contando como 1ª queda rápida
    }

    [Fact]
    public void SensorSaiuDoUsb_NaoEspera()
    {
        var g = new OnlyGlassesGuard();
        g.TurnedOff(10_000);
        Assert.False(g.Settling(11_000, sensorOnUsb: false));
    }

    [Fact]
    public void SemTerApagadoNada_NaoEspera()
    {
        var g = new OnlyGlassesGuard();
        Assert.False(g.Settling(1_000, sensorOnUsb: true));
    }
}

public class RetryTests
{
    [Fact]
    public void AceitaDePrimeira_NaoEspera()
    {
        var sonos = new List<int>();
        Assert.True(Retry.Until(_ => true, sonos.Add, tries: 4, stepMs: 1000));
        Assert.Empty(sonos);
    }

    [Fact]
    public void RecusaDuasVezesEDepoisAceita()
    {
        var sonos = new List<int>();
        Assert.True(Retry.Until(i => i == 2, sonos.Add, tries: 4, stepMs: 1000));
        Assert.Equal(new[] { 1000, 1000 }, sonos);
    }

    [Fact]
    public void RecusaSempre_DesisteNoLimite()
    {
        int n = 0;
        Assert.False(Retry.Until(_ => { n++; return false; }, _ => { }, tries: 4, stepMs: 1000));
        Assert.Equal(4, n);
    }
}
