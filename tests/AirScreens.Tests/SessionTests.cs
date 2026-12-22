using AirScreens;

namespace AirScreens.Tests;

public class SessionTests
{
    DateTime _now = new(2026, 12, 22, 10, 0, 0);
    readonly List<string> _log = new();

    Session Nova()
    {
        var s = new Session(() => _now, TimeSpan.FromMinutes(2));
        s.CreateScreens += () => _log.Add("criar");
        s.RemoveScreens += () => _log.Add("remover");
        s.StartRendering += () => _log.Add("ligar");
        s.StopRendering += () => _log.Add("parar");
        return s;
    }

    [Fact]
    public void TiraEPoeEm1Minuto_CriaUmaVezSo()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        _now = _now.AddMinutes(1); s.Tick();
        s.GlassesPresent(true);
        Assert.Equal(new[] { "criar", "ligar", "parar", "ligar" }, _log);
        Assert.Equal(SessionState.Ativo, s.State);
    }

    [Fact]
    public void Ausente2min01s_Remove()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        _now = _now.AddSeconds(121); s.Tick();
        Assert.Equal("remover", _log[^1]);
        Assert.Equal(SessionState.Removido, s.State);
    }

    [Fact]
    public void DepoisDeRemovido_PoeDeNovo_CriaOutraVez()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        _now = _now.AddSeconds(121); s.Tick();
        s.GlassesPresent(true);
        Assert.Equal(2, _log.Count(x => x == "criar"));
        Assert.Equal(SessionState.Ativo, s.State);
    }

    [Fact]
    public void CincoCiclosRapidos_UmaCriacaoSo()
    {
        var s = Nova();
        for (int i = 0; i < 5; i++)
        {
            s.GlassesPresent(true);
            _now = _now.AddSeconds(5); s.Tick();
            s.GlassesPresent(false);
            _now = _now.AddSeconds(5); s.Tick();
        }
        s.GlassesPresent(true);
        Assert.Equal(1, _log.Count(x => x == "criar"));
        Assert.Equal(0, _log.Count(x => x == "remover"));
    }

    [Fact]
    public void AvisoRepetido_NaoDuplica()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.GlassesPresent(true);
        Assert.Equal(new[] { "criar", "ligar" }, _log);
    }
}

public class SessionFalhaTests
{
    DateTime _now = new(2026, 12, 22, 10, 0, 0);

    [Fact]
    public void FalhaAoVoltar_FicaAusenteETentaDeNovo()
    {
        var log = new List<string>();
        var s = new Session(() => _now, TimeSpan.FromMinutes(2));
        s.CreateScreens += () => log.Add("criar");
        s.RemoveScreens += () => log.Add("remover");
        bool falhar = false;
        s.StartRendering += () => { log.Add("ligar"); if (falhar) s.RenderingFailed(); };
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        _now = _now.AddSeconds(60); s.Tick();
        falhar = true;
        s.GlassesPresent(true);
        Assert.Equal(SessionState.Ausente, s.State);
        falhar = false;
        s.GlassesPresent(true);
        Assert.Equal(SessionState.Ativo, s.State);
        Assert.Equal(1, log.Count(x => x == "criar"));
    }

    [Fact]
    public void FalhaAoVoltar_PrazoContaDaSaidaOriginal()
    {
        var log = new List<string>();
        var s = new Session(() => _now, TimeSpan.FromMinutes(2));
        s.RemoveScreens += () => log.Add("remover");
        s.StartRendering += () => { if (log.Contains("falhar")) s.RenderingFailed(); };
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        _now = _now.AddSeconds(100); s.Tick();
        log.Add("falhar");
        s.GlassesPresent(true);
        _now = _now.AddSeconds(21); s.Tick();
        Assert.Contains("remover", log);
    }
}

public class SessionTelasSumiramTests
{
    DateTime _now = new(2026, 12, 22, 17, 0, 0);
    readonly List<string> _log = new();

    Session Nova()
    {
        var s = new Session(() => _now, TimeSpan.FromMinutes(2));
        s.CreateScreens += () => _log.Add("criar");
        s.RemoveScreens += () => _log.Add("remover");
        s.StartRendering += () => _log.Add("ligar");
        s.StopRendering += () => _log.Add("parar");
        return s;
    }

    [Fact]
    public void SumiramComOculosFora_FicaRemovidoECriaQuandoVoltar()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.GlassesPresent(false);
        s.ScreensLost();
        Assert.Equal(SessionState.Removido, s.State);
        s.GlassesPresent(true);
        Assert.Equal(new[] { "criar", "ligar", "parar", "criar", "ligar" }, _log);
    }

    [Fact]
    public void SumiramComOculosNoRosto_CriaDeNovoNoProximoAviso()
    {
        var s = Nova();
        s.GlassesPresent(true);
        s.ScreensLost();
        s.GlassesPresent(true);
        Assert.Equal(new[] { "criar", "ligar", "criar", "ligar" }, _log);
        Assert.Equal(SessionState.Ativo, s.State);
    }
}
