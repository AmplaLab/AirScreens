// Liga a sessão (Session) às peças reais: driver da Parsec, arranjo dos monitores, sensor, desenho, mouse e janelas.
// Roda na thread da interface (Windows Forms); o desenho roda numa thread própria.
using System.Drawing;
using System.Numerics;
using HidSharp;

namespace AirScreens;

public sealed class SessionRunner : IDisposable
{
    int _vCount = 3;
    int VirtualCount => _vCount;

    readonly Session _session;
    readonly System.Windows.Forms.Timer _timer;
    readonly Program.Config _cfg = Program.LoadCfg();
    readonly HeadTracker _tracker = new();

    /// <summary>Avisos para o usuário (bandeja ou console).</summary>
    public event Action<string>? Message;
    /// <summary>Erro que impede continuar: quem usa o runner deve fechar o programa.</summary>
    public event Action<string>? Fatal;

    // telas virtuais
    ParsecVdd? _vdd;
    VddKeepAlive? _keep;
    readonly List<int> _vIdx = new();
    List<string> _vNames = new();
    DisplayState? _prior;
    long _glassLuid;
    HashSet<string> _glassCodes = new(StringComparer.OrdinalIgnoreCase);

    // desenho
    AirImu? _imu;
    Form? _form;
    Renderer? _renderer;
    Thread? _rt;
    volatile bool _rendering;
    MouseGuard? _mouseGuard;
    WindowGuard? _winGuard;
    string? _glassDev;
    int _rateBefore;
    bool _broken;

    public SessionState State => _session.State;
    public string Status { get; private set; } = L.T("Esperando o óculos.", "Waiting for the glasses.");

    public SessionRunner()
    {
        _tracker.FlipYaw = _cfg.FlipYaw; _tracker.FlipPitch = _cfg.FlipPitch; _tracker.FlipRoll = _cfg.FlipRoll;
        _tracker.PredictSeconds = _cfg.Predict ? 0.012f : 0f;

        _session = new Session(() => DateTime.Now, TimeSpan.FromMinutes(2));
        _session.CreateScreens += () => Guard(CreateScreens);
        _session.StartRendering += () => Guard(StartRenderingOrRetry);
        _session.StopRendering += () => Guard(() =>
        {
            StopRendering();
            GlassesLost();
            _keptOnByUser.Clear();
        });
        _session.RemoveScreens += () => Guard(() =>
        {
            RemoveScreens();
            Message?.Invoke(L.T("Telas removidas: óculos fora há 2 minutos. As janelas voltaram para as telas normais.", "Screens removed: glasses off for 2 minutes. Your windows went back to the normal screens."));
        });

        _timer = new System.Windows.Forms.Timer { Interval = 500 };
        _timer.Tick += (_, _) => Poll();
    }

    public void Start() { Poll(); _timer.Start(); }

    void Guard(Action a)
    {
        if (_broken) return;
        try { a(); }
        catch (Exception ex)
        {
            Log.Write("ERRO: " + ex);
            _broken = true;
            _timer.Stop();
            try { StopRendering(); } catch { }
            try { RemoveScreens(); } catch { }
            Fatal?.Invoke(ex.Message);
        }
    }

    // ---------- presença do óculos ----------

    /// <summary>O óculos caiu: religa as outras telas e, se caiu duas vezes logo depois de apagá-las, para de apagar.</summary>
    void GlassesLost()
    {
        if (_turnedOff.Count > 0 && !_onlyGuard.Lost(Environment.TickCount64))
        {
            Log.Write("só o óculos: o óculos caiu duas vezes logo depois de apagar as telas; parei de apagar");
            Message?.Invoke(L.T("Apagar as outras telas está derrubando o óculos neste computador. Deixei as telas ligadas.", "Turning the other screens off is dropping the glasses on this computer. The screens stay on."));
        }
        TurnOthersOn();
    }

    void Poll()
    {
        if (_broken) return;
        Guard(() =>
        {
            bool present = GlassesPresent();
            if (!present && _session.State == SessionState.Ativo && _turnedOff.Count > 0
                && _onlyGuard.Settling(Environment.TickCount64, sensorOnUsb: _presence == NoOutput))
                return; // o Windows ainda está rearrumando as telas: não mexe em nada até acabar o prazo
            _session.GlassesPresent(present);
            _session.Tick();
            Watch();
            LogBias();
        });
        Status = _session.State switch
        {
            SessionState.Esperando => L.T("Esperando o óculos.", "Waiting for the glasses."),
            SessionState.Ativo => _tracker.Calibrating ? L.T("Calibrando: fique parado olhando para frente.", "Calibrating: hold still and look straight ahead.") : L.T("Em uso.", "In use."),
            SessionState.Ausente => L.T("Óculos fora do rosto: as telas ficam por 2 minutos.", "Glasses off your face: the screens stay for 2 minutes."),
            _ => L.T("Telas removidas. Ponha o óculos para voltar.", "Screens removed. Put the glasses on to bring them back."),
        };
    }

    bool _justCreated;
    volatile bool _renderFailed;
    string _layoutKey = "";

    void StartRenderingOrRetry()
    {
        bool first = _justCreated;
        _justCreated = false;
        try { StartRendering(); }
        catch (Exception ex)
        {
            Log.Write("desenho não começou: " + ex);
            try { StopRendering(); } catch { }
            bool dropped = _turnedOff.Count > 0 && FindGlassesOutput() == null;
            if (dropped) GlassesLost(); // não deixa o usuário sem tela nenhuma
            if (first && !dropped) throw; // na primeira vez, falha = erro de verdade
            Message?.Invoke(L.T("O óculos voltou mas o desenho não começou (", "The glasses are back but drawing did not start (") + ex.Message + L.T("). Tentando de novo.", "). Trying again."));
            _session.RenderingFailed();
        }
    }

    /// <summary>
    /// Enquanto as telas existem: se uma tela virtual sumiu (o Windows dormiu, o driver caiu), desfaz tudo; se o
    /// desenho falhou ou o Windows mexeu nas posições, recomeça o desenho.
    /// </summary>
    void Watch()
    {
        if (_vNames.Count == 0) return;
        var outs = Outputs.List();
        if (_vNames.Any(v => !outs.Any(o => o.DeviceName.Equals(v, StringComparison.OrdinalIgnoreCase))))
        {
            // o Windows ou o driver tirou as telas: desfaz o resto e espera o óculos para criar de novo
            long now = Environment.TickCount64;
            bool twice = now - _lostAt < 60_000;
            _lostAt = now;
            Log.Write("as telas virtuais sumiram por fora (estado " + _session.State + ")");
            bool wasActive = _session.State == SessionState.Ativo;
            StopRendering();
            RemoveScreens();
            if (twice && wasActive)
                throw new InvalidOperationException(L.T("As telas virtuais sumiram duas vezes em um minuto (o driver da Parsec parou?). Os monitores foram restaurados.", "The virtual screens disappeared twice in a minute (did the Parsec driver stop?). Your displays were restored."));
            _session.ScreensLost();
            if (wasActive) Message?.Invoke(L.T("As telas virtuais sumiram; criando de novo.", "The virtual screens disappeared; creating them again."));
            return;
        }
        if (_session.State != SessionState.Ativo) return;
        if (_renderFailed || LayoutKey(outs) != _layoutKey)
        {
            var back = MonitorArrangement.ReenabledByUser(_turnedOff.Keys, DisplayState.Capture().Monitors.Select(m => m.DeviceName));
            foreach (var n in back) { _turnedOff.Remove(n); _keptOnByUser.Add(n); Log.Write($"só o óculos: {n} foi religada por fora; fica ligada até tirar o óculos"); }
            if (LayoutKey(outs) != _layoutKey) RememberUserLayout(outs); // o usuário mexeu nas telas: guarda e respeita
            StopRendering();
            _session.RenderingFailed();
            _session.GlassesPresent(true); // tenta de novo já (sem criar telas)
        }
    }

    long _biasLogAt;
    void LogBias()
    {
        if (_session.State != SessionState.Ativo || _tracker.Calibrating) return;
        long now = Environment.TickCount64;
        if (now - _biasLogAt < 60_000) return;
        _biasLogAt = now;
        var b = _tracker.Bias * (180f / MathF.PI);
        var (y, p, _) = _tracker.AnglesDeg();
        Log.Write($"viés do giroscópio (°/s): {b.X:0.000} {b.Y:0.000} {b.Z:0.000}; olhando giro {y:0.0}° vert {p:0.0}°");
        if (MathF.Max(MathF.Abs(b.X), MathF.Max(MathF.Abs(b.Y), MathF.Abs(b.Z))) < 3f)
        {
            _cfg.ViesGiro = new[] { b.X, b.Y, b.Z };
            Program.SaveCfg(_cfg);
        }
    }

    void RememberUserLayout(List<OutputRef> outs)
    {
        var center = outs.FirstOrDefault(o => o.DeviceName.Equals(_vNames[VirtualCount / 2], StringComparison.OrdinalIgnoreCase));
        if (center == null) return;
        var pos = outs.Where(o => !_vNames.Contains(o.DeviceName, StringComparer.OrdinalIgnoreCase)
                                  && !o.DeviceName.Equals(_glassDev, StringComparison.OrdinalIgnoreCase))
                      .ToDictionary(o => o.DeviceName, o => new[] { o.Desktop.X - center.Desktop.X, o.Desktop.Y - center.Desktop.Y });
        if (pos.Count == 0) return;
        _cfg.Posicoes = MonitorArrangement.MergePositions(_cfg.Posicoes, pos); // tela apagada mantém a posição
        Program.SaveCfg(_cfg);
        Log.Write("arranjo do usuário guardado: " + string.Join(", ", pos.Select(p => $"{p.Key}=({p.Value[0]},{p.Value[1]})")));
    }

    long _lostAt = -120_000;

    string LayoutKey(List<OutputRef> outs) => string.Join(";", outs
        .OrderBy(o => o.DeviceName).Select(o => $"{o.DeviceName}@{o.Desktop}"));

    /// <summary>O Air 2 some do USB quando sai do rosto: presente = sensor no USB e monitor do óculos no Windows.</summary>
    bool GlassesPresent()
    {
        bool hid = DeviceList.Local.GetHidDevices(AirImu.VendorId)
            .Any(d => d.ProductID == 0x0428 && d.DevicePath.Contains("mi_03", StringComparison.OrdinalIgnoreCase));
        var why = !hid ? "sem o sensor no USB" : FindGlassesOutput() == null ? NoOutput : "presente";
        if (why != _presence) { Log.Write("óculos: " + why); _presence = why; }
        return why == "presente";
    }
    string _presence = "";
    const string NoOutput = "sem a tela do óculos no Windows";

    OutputRef? FindGlassesOutput()
    {
        var outs = Outputs.List();
        if (_glassCodes.Count > 0)
        {
            var o = outs.FirstOrDefault(x => _glassCodes.Contains(x.Pnp));
            if (o != null) return o;
        }
        _glassCodes = Displays.GlassesPnpCodes(); // WMI: lento, só quando o código ainda não é conhecido
        return outs.FirstOrDefault(x => _glassCodes.Contains(x.Pnp));
    }

    // ---------- telas virtuais ----------

    void CreateScreens()
    {
        _vCount = ScreenModes.Count(_cfg.Mode);
        Log.Write($"criando as telas ({ScreenModes.Name(_cfg.Mode)})");
        var st = ParsecVdd.QueryStatus();
        if (st != VddStatus.Ok) throw new InvalidOperationException(ParsecVdd.StatusText(st));

        var glass = FindGlassesOutput() ?? throw new InvalidOperationException(L.T("O monitor do óculos não apareceu no Windows.", "Windows does not show the glasses as a display."));
        _glassLuid = glass.AdapterLuid;

        _prior = DisplayState.Capture();
        _prior.SaveTo(DisplayState.DefaultPath); // antes de qualquer mudança

        int stale = StaleDisplays.CountPresent();
        if (stale > 0)
        {
            Log.Write($"esperando {stale} tela(s) virtual(is) da execução anterior sumir(em)");
            stale = StaleDisplays.WaitGone(StaleDisplays.CountPresent, Thread.Sleep, timeoutMs: 15_000, stepMs: 500);
            if (stale > 0) Log.Write($"ainda há {stale} tela(s) virtual(is) de outro programa; seguindo");
        }

        var before = Outputs.List().Select(o => o.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _vdd = ParsecVdd.Open();
        _vdd.SetRenderAdapter(_glassLuid);
        _keep = new VddKeepAlive(_vdd);
        for (int i = 0; i < VirtualCount; i++)
        {
            int idx = _vdd.AddDisplay();
            Log.Write($"tela virtual pedida: índice {idx}");
            if (idx >= 0) _vIdx.Add(idx);
            Thread.Sleep(700); // dá tempo de o Windows ligar uma antes da próxima
        }

        var end = Environment.TickCount64 + 10_000;
        List<OutputRef> news;
        long nextExtend = 0;
        do
        {
            Thread.Sleep(300);
            // tela nova pode entrar duplicada (não aparece como saída própria): manda estender de novo
            if (Environment.TickCount64 >= nextExtend) { Displays.ExtendAll(); nextExtend = Environment.TickCount64 + 1500; }
            news = Outputs.List().Where(o => !before.Contains(o.DeviceName)).ToList();
            Log.Write($"telas virtuais no Windows: {news.Count}");
        } while (news.Count < VirtualCount && Environment.TickCount64 < end);
        if (news.Count < VirtualCount) throw new InvalidOperationException(L.T($"Só {news.Count} de {VirtualCount} telas virtuais apareceram no Windows.", $"Only {news.Count} of {VirtualCount} virtual screens showed up in Windows."));
        var wrong = news.FirstOrDefault(o => o.AdapterLuid != _glassLuid);
        if (wrong != null) throw new InvalidOperationException(L.T($"A tela virtual ficou na placa '{wrong.AdapterName}', não na do óculos.", $"The virtual screen landed on the '{wrong.AdapterName}' graphics card, not the one driving the glasses."));

        // o Windows pode ter passado a duplicar o notebook no óculos: estende tudo e confere de novo
        Displays.ExtendAll();
        Thread.Sleep(1500);
        glass = FindGlassesOutput() ?? throw new InvalidOperationException(L.T("O óculos sumiu como tela própria depois de criar as telas virtuais.", "The glasses stopped being a separate display after the virtual screens were created."));
        news = Outputs.List().Where(o => !before.Contains(o.DeviceName)).ToList();

        _vNames = news.OrderBy(o => o.DeviceName.Length).ThenBy(o => o.DeviceName, StringComparer.OrdinalIgnoreCase)
                      .Take(VirtualCount).Select(o => o.DeviceName).ToList();
        var res = ScreenModes.Resolution(_cfg.Mode);
        int glassHz = Displays.RatesAtCurrentResolution(glass.DeviceName).DefaultIfEmpty(60).Max();
        foreach (var v in _vNames)
        {
            int hz = MonitorArrangement.PickVirtualRate(Displays.Rates(v, res.Width, res.Height), glassHz);
            if (Displays.SetResolution(v, res.Width, res.Height, hz) != 0) Log.Write($"o Windows recusou {res.Width}x{res.Height} a {hz} Hz em {v}");
        }
        Thread.Sleep(1000);
        foreach (var v in _vNames) // o Windows põe 150% na tela larga: no óculos tudo fica enorme e borrado
            if (!DpiScale.SetTo100(v)) Log.Write($"não consegui pôr {v} em 100%");
            else Log.Write($"{v}: {res.Width}x{res.Height} a {Displays.Current(v).dmDisplayFrequency} Hz, escala {DpiScale.Get(v)}%");
        Arrange(glass.DeviceName);
        _justCreated = true;
        Message?.Invoke(_cfg.Mode switch
        {
            ScreenMode.Uma => L.T("Uma tela criada. Ela é a principal enquanto o óculos estiver em uso.", "One screen created. It is the main display while the glasses are in use."),
            ScreenMode.Larga => L.T("Tela larga criada. Ela é a principal enquanto o óculos estiver em uso.", "Ultrawide screen created. It is the main display while the glasses are in use."),
            ScreenMode.Duas => L.T("Duas telas criadas. A da direita é a principal enquanto o óculos estiver em uso.", "Two screens created. The right one is the main display while the glasses are in use."),
            _ => L.T("Três telas criadas. A do centro é a principal enquanto o óculos estiver em uso.", "Three screens created. The center one is the main display while the glasses are in use."),
        });
    }

    void GlassesToCorner(string glassDevice)
    {
        var outs = Outputs.List();
        var virt = outs.Where(o => _vNames.Contains(o.DeviceName, StringComparer.OrdinalIgnoreCase)).Select(o => o.Desktop).ToList();
        if (virt.Count == 0) return;
        var corner = MonitorArrangement.GlassesCorner(virt);
        var g = outs.FirstOrDefault(o => o.DeviceName.Equals(glassDevice, StringComparison.OrdinalIgnoreCase));
        if (g == null || g.Desktop.Location == corner) return;
        DisplayState.Apply(new Dictionary<string, Point> { [glassDevice] = corner }, _vNames[VirtualCount / 2]);
    }

    // ---------- só o óculos ----------

    readonly Dictionary<string, Rectangle> _turnedOff = new(StringComparer.OrdinalIgnoreCase);
    readonly OnlyGlassesGuard _onlyGuard = new();
    readonly HashSet<string> _keptOnByUser = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Apaga as outras telas (notebook, tela do portátil) se a opção estiver ligada e o óculos em uso.</summary>
    void TurnOthersOff()
    {
        if (!_cfg.SoOculos || _vNames.Count == 0 || _glassDev == null || _onlyGuard.GaveUp) return;
        var now = DisplayState.Capture().Monitors;
        // nunca apaga outra tela virtual (sobra de outra execução) nem um monitor do óculos
        bool Keep(string n) => Displays.AdapterName(n).Contains("Parsec", StringComparison.OrdinalIgnoreCase)
                               || _glassCodes.Contains(Displays.MonitorPnp(n) ?? "")
                               || _keptOnByUser.Contains(n);
        var names = MonitorArrangement.ToTurnOff(now.Select(m => m.DeviceName), _vNames, _glassDev, Keep);
        if (names.Count == 0) return;
        foreach (var n in names) Log.Write($"só o óculos: vou apagar {n} (placa {Displays.AdapterName(n)}, monitor {Displays.MonitorPnp(n)}); óculos = {_glassDev}");
        foreach (var m in now.Where(m => names.Contains(m.DeviceName, StringComparer.OrdinalIgnoreCase))) _turnedOff[m.DeviceName] = m.Bounds;
        int code = DisplayPaths.Remove(names);
        if (code != 0) Log.Write($"só o óculos: o Windows recusou apagar pelo caminho (código {code}); usando o jeito antigo");
        bool ok = code == 0 || Displays.Detach(names);
        Log.Write($"só o óculos: apaguei {string.Join(", ", names)} ({(ok ? "ok" : "o Windows recusou")})");
        _onlyGuard.TurnedOff(Environment.TickCount64);
        Thread.Sleep(800);
        Log.Write("só o óculos: telas agora: " + Displays.Map());
        KeepGlassesOn(now.FirstOrDefault(m => m.DeviceName.Equals(_glassDev, StringComparison.OrdinalIgnoreCase))?.Bounds);
    }

    /// <summary>
    /// No ROG Ally o Windows desliga também o óculos quando a tela do aparelho apaga, e ele só volta quando ela acende
    /// (registro de 24/12/2026). Religa só o óculos; se não der, devolve as outras telas para ninguém ficar no escuro.
    /// </summary>
    void KeepGlassesOn(Rectangle? bounds)
    {
        if (_glassDev == null || bounds is not { Width: > 0 } r || FindGlassesOutput() != null) return;
        bool back = Retry.Until(i =>
        {
            Log.Write($"só o óculos: {_glassDev} sumiu junto (na área de trabalho: {Displays.IsAttached(_glassDev)}, monitor ligado: {Displays.HasMonitor(_glassDev)})");
            int code = Displays.AttachOnly(_glassDev, r);
            Thread.Sleep(700);
            // voltar com a tela do aparelho acesa não serve: conta como falha
            bool ok = FindGlassesOutput() != null && !_turnedOff.Keys.Any(Displays.IsAttached);
            Log.Write($"só o óculos: religar o óculos, tentativa {i + 1}: código {code}, {(ok ? "voltou" : "não voltou sozinho")}; telas: {Displays.Map()}");
            return ok;
        }, Thread.Sleep, tries: 3, stepMs: 300);
        if (_rendering) _renderFailed = true; // a imagem do óculos caiu: recomeça o desenho
        if (!back) GlassesLost();
    }

    /// <summary>Religa as telas que o modo "só o óculos" apagou.</summary>
    void TurnOthersOn()
    {
        if (_turnedOff.Count == 0) return;
        var rects = _turnedOff.Where(kv => Displays.HasMonitor(kv.Key)) // tela que saiu de vez não tem o que religar
                              .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        _turnedOff.Clear();
        if (rects.Count == 0) return;
        bool ok = Displays.Attach(rects);
        Log.Write($"só o óculos: religuei {string.Join(", ", rects.Keys)} ({(ok ? "ok" : "alguma não voltou")})");
        if (!ok) Message?.Invoke(L.T("Não consegui religar todas as telas. Use Win+P → Estender.", "Could not turn every screen back on. Use Win+P → Extend."));
    }

    /// <summary>Opção "usar só o óculos": vale na hora se o óculos está em uso, e fica guardada.</summary>
    public bool OnlyGlasses
    {
        get => _cfg.SoOculos;
        set
        {
            if (value == _cfg.SoOculos) return;
            _cfg.SoOculos = value;
            Program.SaveCfg(_cfg);
            _onlyGuard.Reset();
            _keptOnByUser.Clear(); // marcou de novo: vale para todas as telas
            Log.Write("só o óculos: " + (value ? "ligado" : "desligado"));
            if (_session.State != SessionState.Ativo || !_rendering) return;
            Guard(() =>
            {
                if (value) TurnOthersOff(); else TurnOthersOn();
                _layoutKey = LayoutKey(Outputs.List()); // mudança nossa: não é para recomeçar o desenho
            });
        }
    }

    void Arrange(string glassDevice)
    {
        var pref = _cfg.Posicoes?.ToDictionary(p => p.Key, p => new Point(p.Value[0], p.Value[1]), StringComparer.OrdinalIgnoreCase);
        // logo depois de ligar o óculos o Windows ainda está mexendo nas telas e pode recusar: relê tudo e tenta de novo
        bool ok = Retry.Until(i =>
        {
            if (i > 0) { Displays.ExtendAll(); Thread.Sleep(500); glassDevice = FindGlassesOutput()?.DeviceName ?? glassDevice; }
            var now = DisplayState.Capture().Monitors;
            bool done = _vNames.All(v => now.Any(m => m.DeviceName.Equals(v, StringComparison.OrdinalIgnoreCase)))
                        && DisplayState.Apply(MonitorArrangement.Plan(now, _vNames, glassDevice, pref), _vNames[VirtualCount / 2]);
            if (!done) Log.Write($"arranjo recusado (tentativa {i + 1}); telas: {string.Join(", ", now.Select(m => $"{m.DeviceName}={m.Bounds}"))}");
            else if (i > 0)
            {
                Log.Write($"arranjo aceito na tentativa {i + 1}");
                foreach (var v in _vNames) if (!DpiScale.SetTo100(v)) Log.Write($"não consegui pôr {v} em 100%");
            }
            return done;
        }, Thread.Sleep, tries: 4, stepMs: 1500);
        if (!ok)
            throw new InvalidOperationException(L.T("O Windows recusou o arranjo das telas.", "Windows rejected the screen arrangement."));
    }

    void RemoveScreens()
    {
        Log.Write("removendo as telas");
        TurnOthersOn();
        if (_vdd != null)
        {
            _keep?.Dispose(); _keep = null;
            foreach (var i in _vIdx) { try { _vdd.RemoveDisplay(i); } catch { } }
            _vIdx.Clear();
            _vdd.Dispose(); _vdd = null;
            var end = Environment.TickCount64 + 10_000; // espera o Windows tirar as telas virtuais
            while (Environment.TickCount64 < end &&
                   Outputs.List().Any(o => _vNames.Contains(o.DeviceName, StringComparer.OrdinalIgnoreCase))) Thread.Sleep(300);
            Thread.Sleep(500);
        }
        _vNames.Clear();
        if (_prior != null)
        {
            bool ok = _prior.Restore() || _prior.Restore(); // confere e tenta mais uma vez
            _prior = null;
            if (!ok)
            {
                Message?.Invoke(L.T("Não consegui deixar os monitores exatamente como antes. Na próxima vez que abrir, o AirScreens tenta de novo.", "Could not put the displays back exactly as before. AirScreens will try again the next time it starts."));
                return; // mantém o arquivo para a próxima abertura
            }
        }
        try { File.Delete(DisplayState.DefaultPath); } catch { }
    }

    // ---------- desenho ----------

    void StartRendering()
    {
        Log.Write("começando o desenho");
        var glass = FindGlassesOutput() ?? throw new InvalidOperationException(L.T("O monitor do óculos não apareceu no Windows.", "Windows does not show the glasses as a display."));
        _glassDev = glass.DeviceName;
        GlassesToCorner(_glassDev); // o Windows pode ter mudado o óculos de lugar; o resto fica como o usuário deixou
        TurnOthersOff();
        // apagar as outras telas pode fazer a do óculos sumir por 1 ou 2 segundos: espera ela voltar
        OutputRef? again = null;
        long t0 = Environment.TickCount64;
        if (!Retry.Until(_ => (again = FindGlassesOutput()) != null, Thread.Sleep, tries: OnlyGlassesGuard.SettleMs / 250, stepMs: 250))
            throw new InvalidOperationException(L.T("O monitor do óculos não apareceu no Windows.", "Windows does not show the glasses as a display."));
        if (Environment.TickCount64 - t0 >= 250) Log.Write($"a tela do óculos voltou depois de {Environment.TickCount64 - t0} ms");
        glass = again!;
        _glassDev = glass.DeviceName;

        // taxa máxima no óculos, só nesta sessão
        _rateBefore = Displays.Current(_glassDev).dmDisplayFrequency;
        int max = Displays.RatesAtCurrentResolution(_glassDev).DefaultIfEmpty(60).Max();
        if (max != _rateBefore && Displays.SetRate(_glassDev, max) == 0) Thread.Sleep(1000);

        // sensor (pode levar um instante para aparecer depois que o óculos volta ao rosto)
        var end = Environment.TickCount64 + 3000;
        while ((_imu = AirImu.Find(out _)) == null && Environment.TickCount64 < end) Thread.Sleep(200);
        if (_imu == null) throw new InvalidOperationException(L.T("O sensor do óculos não respondeu.", "The glasses motion sensor did not respond."));
        _tracker.ResetCalibration();
        if (_cfg.ViesGiro is { Length: 3 } vg && _tracker.Bias == System.Numerics.Vector3.Zero)
            _tracker.StartBias(new System.Numerics.Vector3(vg[0], vg[1], vg[2]) * (MathF.PI / 180f));
        _imu.Sample += _tracker.OnSample;
        _imu.Start();

        // janela sem borda cobrindo o óculos
        var gr = glass.Desktop;
        _form = new Form
        {
            FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = gr,
            TopMost = true, BackColor = Color.Black, Text = "AirScreens", ShowInTaskbar = false,
        };
        _form.Show();

        if (!Outputs.TryOpen(_glassDev, out var adapter, out var gOut)) throw new InvalidOperationException(L.T("Não abri a saída de vídeo do óculos.", "Could not open the glasses video output."));
        gOut.Dispose();
        _renderer = new Renderer(adapter, _form.Handle, gr.Width, gr.Height) { DistanceM = _cfg.Distance };
        _renderer.SnapshotSaved += (path, ex) =>
        {
            Log.Write(ex == null ? "foto do óculos: " + path : "foto do óculos falhou: " + ex.Message);
            _form?.BeginInvoke(() => Message?.Invoke(ex == null ? L.T("Foto do óculos salva em ", "Glasses snapshot saved to ") + path : L.T("Não consegui salvar a foto: ", "Could not save the snapshot: ") + ex.Message));
        };

        // as três telas virtuais, da esquerda para a direita
        var vOuts = Outputs.List().Where(o => _vNames.Contains(o.DeviceName, StringComparer.OrdinalIgnoreCase))
                                  .OrderBy(o => o.Desktop.X).ToList();
        var panels = new List<Panel>();
        foreach (var v in vOuts)
        {
            if (!Outputs.TryOpen(v.DeviceName, out var ad, out var o)) continue;
            ad.Dispose();
            var p = new Panel { Name = v.DeviceName };
            if (!_renderer.TryAddCapture(o, p, out var err)) throw new InvalidOperationException(L.T($"Não consegui copiar a tela {v.DeviceName}: {err}", $"Could not capture screen {v.DeviceName}: {err}"));
            o.Dispose();
            panels.Add(p);
            _renderer.Panels.Add(p);
        }
        _arcRects = vOuts.Select(o => o.Desktop).ToList();
        _arcPanels = panels;
        ApplyArcSettings();

        // mouse e janelas fora da tela do óculos
        var allowed = vOuts.Select(o => o.Desktop).ToList();
        if (allowed.Count == 0) throw new InvalidOperationException(L.T("As telas virtuais não estão no Windows.", "The virtual screens are not in Windows."));
        _mouseGuard = new MouseGuard(gr, pt => MouseGuard.ClampOut(pt, gr, allowed));
        var glassMon = HotKeys.MonitorFromPoint(new Point(gr.Left + gr.Width / 2, gr.Top + gr.Height / 2), 0);
        _winGuard = new WindowGuard(glassMon, allowed[allowed.Count / 2], _form.Handle);

        _layoutKey = LayoutKey(Outputs.List());
        _renderFailed = false;
        _renderer.StartCapture();
        _rendering = true;
        var r = _renderer;
        _rt = new Thread(() =>
        {
            while (_rendering)
            {
                r.CursorPos = Cursor.Position;
                try { r.Render(_tracker.HeadRotation()); }
                catch { _rendering = false; _renderFailed = true; }
            }
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Render" };
        _rt.Start();
    }

    void StopRendering()
    {
        _rendering = false;
        _rt?.Join(2000); _rt = null;
        _mouseGuard?.Dispose(); _mouseGuard = null;
        _winGuard?.Dispose(); _winGuard = null;
        _renderer?.Dispose(); _renderer = null;
        _form?.Close(); _form?.Dispose(); _form = null;
        if (_imu != null) { _imu.Sample -= _tracker.OnSample; _imu.Dispose(); _imu = null; }
        // se o óculos ainda está ligado (saída pelo menu), volta a taxa de antes
        if (_glassDev != null && _rateBefore > 0 && Displays.Current(_glassDev).dmDisplayFrequency is int hz && hz > 0 && hz != _rateBefore)
            Displays.SetRate(_glassDev, _rateBefore);
    }

    // ---------- atalhos ----------

    public void Recenter() => _tracker.Recenter();

    List<Rectangle> _arcRects = new();
    List<Panel> _arcPanels = new();

    ArcSettings CurrentArc => new() { WidthDeg = _cfg.TamanhoGraus, GapDeg = _cfg.EspacoGraus, HeightDeg = _cfg.AlturaGraus, CurvaturePct = _cfg.CurvaturaPct };
    public ArcSettings Arc => CurrentArc;
    public ScreenMode Mode => _cfg.Mode;

    void ApplyArcSettings()
    {
        var s = CurrentArc;
        var arc = new ScreenArc(_arcRects, s, _cfg.Distance);
        _renderer?.ApplyArc(arc, _arcPanels);
    }

    /// <summary>Muda o tamanho das telas ou o espaço entre elas, na hora, e guarda para as próximas vezes.</summary>
    /// <summary>Troca 1/2/3 telas ou tela larga: remove e cria de novo as telas virtuais (leva uns 15 s).</summary>
    public void ChangeMode(ScreenMode m)
    {
        if (m == _cfg.Mode) return;
        _cfg.Modo = m.ToString();
        Program.SaveCfg(_cfg);
        Log.Write("modo escolhido: " + ScreenModes.Name(m));
        if (_vNames.Count == 0) { Status = ScreenModes.Name(m) + L.T(": vale quando o óculos estiver no rosto.", ": applies when the glasses are on."); return; }
        bool wasActive = _session.State == SessionState.Ativo;
        Guard(() =>
        {
            StopRendering();
            RemoveScreens();
            CreateScreens();
            if (wasActive) StartRenderingOrRetry();
        });
    }

    /// <summary>Foto do que o óculos está mostrando, em Imagens\AirScreens.</summary>
    public void Snapshot()
    {
        if (_renderer == null) { Message?.Invoke(L.T("Ponha o óculos: a foto é do que ele está mostrando.", "Put the glasses on: the snapshot is of what they show.")); return; }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "AirScreens");
        _renderer.RequestSnapshot(Path.Combine(dir, $"{L.T("oculos", "glasses")}-{DateTime.Now:yyyyMMdd-HHmmss}.png"));
    }

    /// <summary>Idioma guardado: "auto", "pt" ou "en".</summary>
    public string Language
    {
        get => _cfg.Idioma ?? "auto";
        set { _cfg.Idioma = value; Program.SaveCfg(_cfg); }
    }

    public void ChangeArc(Func<ArcSettings, ArcSettings> change)
    {
        var s = change(CurrentArc).Clamped();
        _cfg.TamanhoGraus = s.WidthDeg;
        _cfg.EspacoGraus = s.GapDeg;
        _cfg.AlturaGraus = s.HeightDeg;
        _cfg.CurvaturaPct = s.CurvaturePct;
        Program.SaveCfg(_cfg);
        ApplyArcSettings();
        Status = L.T($"Telas: tamanho {s.WidthDeg:0.#}°, espaço {s.GapDeg:0.#}°.", $"Screens: size {s.WidthDeg:0.#}°, gap {s.GapDeg:0.#}°.");
    }

    /// <summary>Leva o ponteiro para o meio da tela que você está olhando.</summary>
    public void PointerToLooked()
    {
        var r = _renderer;
        if (r == null) return;
        var yaw = _tracker.AnglesDeg().yaw;
        var p = r.Panels.Where(x => x.Mode == 0).MinBy(x => MathF.Abs(x.YawDeg - yaw));
        if (p != null) Cursor.Position = new Point(p.Desktop.Left + p.Desktop.Width / 2, p.Desktop.Top + p.Desktop.Height / 2);
    }

    /// <summary>Desfaz tudo: para o desenho, remove as telas e restaura os monitores.</summary>
    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
        try { StopRendering(); } catch { }
        try { RemoveScreens(); } catch { }
    }
}
