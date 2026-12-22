// AirScreens — teste rápido: telas do Windows em volta da cabeça no XREAL Air 2.
// Atalhos (funcionam com qualquer janela em foco):
//   Ctrl+Alt+0  recentralizar        Ctrl+Alt+Q  sair
//   Ctrl+Alt+1/2/3  inverter giro horizontal / vertical / inclinação (se a tela andar para o lado errado)
//   Ctrl+Alt+P  liga/desliga a previsão de movimento
//   Ctrl+Alt+Seta cima/baixo  telas mais longe / mais perto
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Vortice.DXGI;

namespace AirScreens;

static class Program
{
    internal sealed class Config
    {
        public bool FlipYaw { get; set; }
        public bool FlipPitch { get; set; }
        public bool FlipRoll { get; set; }
        public float Distance { get; set; } = 2.0f;
        public bool Predict { get; set; } = true;
        /// <summary>Largura aparente de cada tela (graus) e espaço entre elas (graus).</summary>
        public float TamanhoGraus { get; set; } = 38.5f;
        public float EspacoGraus { get; set; } = 5.5f;
        /// <summary>Arranjo escolhido pelo usuário: posição de cada monitor físico em relação à tela virtual do centro.</summary>
        public Dictionary<string, int[]>? Posicoes { get; set; }
        /// <summary>Escolha da janela de configurações: Uma, Duas, Tres ou Larga.</summary>
        public string Modo { get; set; } = nameof(ScreenMode.Tres);
        public float AlturaGraus { get; set; }
        /// <summary>0 = telas planas, 100 = curvas acompanhando o giro da cabeça.</summary>
        public float CurvaturaPct { get; set; }
        /// <summary>Idioma: "auto" (o do Windows), "pt" ou "en".</summary>
        public string Idioma { get; set; } = "auto";
        /// <summary>Apaga as outras telas (notebook, tela do portátil) enquanto o óculos está em uso.</summary>
        public bool SoOculos { get; set; }
        /// <summary>Erro do giroscópio medido da última vez (°/s em X, Y, Z): ponto de partida da próxima.</summary>
        public float[]? ViesGiro { get; set; }
        [System.Text.Json.Serialization.JsonIgnore] public ScreenMode Mode => Enum.TryParse<ScreenMode>(Modo, out var m) ? m : ScreenMode.Tres;
    }

    static readonly string CfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirScreens", "config.json");

    [STAThread]
    static int Main(string[] args)
    {
        // modos de teste com console: --prototipo (o teste rápido) e --teste-vdd (driver da Parsec)
        if (args.Contains("--prototipo") || args.Contains("--teste-vdd"))
        {
            AllocConsole();
            return RunPrototype(args);
        }

        Log.Write("abrindo " + string.Join(' ', args));
        using var mutex = new Mutex(true, "AirScreens", out bool first);
        if (!first) { MessageBox.Show("O AirScreens já está aberto (ícone perto do relógio).", "AirScreens"); return 0; }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Se a última execução caiu sem restaurar os monitores, restaura antes de qualquer coisa.
        if (DisplayState.RestoreLeftover(DisplayState.DefaultPath)) Log.Write("arranjo de antes restaurado (a última execução não fechou direito)");

        // Sem o driver da Parsec não mexe em nada: só avisa.
        var st = ParsecVdd.QueryStatus();
        Log.Write("driver: " + st);
        if (st != VddStatus.Ok)
        {
            MessageBox.Show(ParsecVdd.StatusText(st) + "\n\nInstale pelo endereço https://builds.parsec.app/vdd/parsec-vdd-0.45.0.0.exe e abra o AirScreens de novo.",
                "AirScreens", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 4;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Log.Write("ERRO não tratado: " + e.Exception);
            TrayApp.Emergency();
            MessageBox.Show("Erro inesperado: " + e.Exception.Message + "\nOs monitores foram restaurados e o AirScreens vai fechar.", "AirScreens");
            Environment.Exit(5);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { Log.Write("ERRO fatal: " + e.ExceptionObject); TrayApp.Emergency(); };

        L.Set(LoadCfg().Idioma);
        Application.Run(new TrayApp(openSettings: args.Contains("--configuracoes")));
        return 0;
    }

    [DllImport("kernel32.dll")] static extern bool AllocConsole();

    static int RunPrototype(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();

        // Se a última execução caiu sem restaurar os monitores, restaura antes de qualquer coisa.
        if (DisplayState.RestoreLeftover(DisplayState.DefaultPath))
            Console.WriteLine("Os monitores foram restaurados ao arranjo de antes (a última execução não fechou direito).");

        var cfg = LoadCfg();
        int? forceDisplay = ArgInt(args, "--display");
        int? wantHz = ArgInt(args, "--hz");
        bool noImu = args.Contains("--sem-sensor");

        // 0) teste do driver da Parsec: cria uma tela virtual antes de tudo (ela entra nas capturas abaixo)
        ParsecVdd? vdd = null; VddKeepAlive? vddKeep = null; int vddIndex = -1;
        if (args.Contains("--teste-vdd"))
        {
            vdd = VddTest.Prepare(out vddIndex, out vddKeep);
            if (vdd == null) return 3;
        }

        // 1) sensor
        var tracker = new HeadTracker { FlipYaw = cfg.FlipYaw, FlipPitch = cfg.FlipPitch, FlipRoll = cfg.FlipRoll,
                                        PredictSeconds = cfg.Predict ? 0.012f : 0f };
        AirImu? imu = null;
        if (!noImu)
        {
            imu = AirImu.Find(out var hidInfo);
            Console.WriteLine(hidInfo);
            if (imu == null) { Console.WriteLine("Sensor do óculos não encontrado (interface 3 do 3318:0428). Use --sem-sensor para testar só a imagem."); return 1; }
            imu.Sample += tracker.OnSample;
            imu.Start();
            Console.WriteLine($"Sensor ligado: {imu.Name}. Deixe o óculos PARADO por 2 segundos (calibrando)...");
        }

        // 2) acha o monitor do óculos e a placa de vídeo dele
        var codes = Displays.GlassesPnpCodes();
        Console.WriteLine("Monitores com nome de óculos: " + (codes.Count == 0 ? "(nenhum)" : string.Join(", ", codes)));
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        IDXGIAdapter1? glassAdapter = null; IDXGIOutput? glassOutput = null;
        var outputsByAdapter = new List<(IDXGIAdapter1 ad, IDXGIOutput o, OutputDescription d)>();
        for (uint ai = 0; factory.EnumAdapters1(ai, out var ad).Success; ai++)
        {
            Console.WriteLine($"Placa {ai}: {ad.Description1.Description}");
            for (uint oi = 0; ad.EnumOutputs(oi, out var o).Success; oi++)
            {
                var d = o.Description;
                var pnp = Displays.MonitorPnp(d.DeviceName) ?? "?";
                var hz = Displays.Current(d.DeviceName).dmDisplayFrequency;
                var r = d.DesktopCoordinates;
                Console.WriteLine($"   {d.DeviceName}  {r.Right - r.Left}x{r.Bottom - r.Top} @ {hz} Hz  monitor {pnp}  giro {d.Rotation}");
                outputsByAdapter.Add((ad, o, d));
                bool isGlass = forceDisplay.HasValue ? d.DeviceName.EndsWith("DISPLAY" + forceDisplay.Value) : codes.Contains(pnp);
                if (isGlass && glassOutput == null) { glassAdapter = ad; glassOutput = o; }
            }
        }
        if (glassOutput == null || glassAdapter == null)
        {
            Console.WriteLine("Não achei o óculos entre os monitores. Ligue o óculos, deixe o Windows em ESTENDER (Win+P) e tente de novo,");
            Console.WriteLine("ou indique o número: AirScreens --display N");
            imu?.Dispose(); return 2;
        }
        var gd = glassOutput.Description;
        var gr = gd.DesktopCoordinates;
        Console.WriteLine($"Óculos = {gd.DeviceName} na placa '{glassAdapter.Description1.Description}'");

        // 3) taxa de atualização: a maior disponível (só nesta sessão)
        var rates = Displays.RatesAtCurrentResolution(gd.DeviceName);
        int target = wantHz ?? rates.DefaultIfEmpty(60).Max();
        Console.WriteLine($"Taxas do óculos nessa resolução: {string.Join(", ", rates)} Hz; atual {Displays.Current(gd.DeviceName).dmDisplayFrequency} Hz");
        bool changedRate = false;
        if (Displays.Current(gd.DeviceName).dmDisplayFrequency != target)
        {
            int rc = Displays.SetRate(gd.DeviceName, target);
            changedRate = rc == 0;
            Console.WriteLine(rc == 0 ? $"Óculos passou para {target} Hz (volta ao sair)." : $"Não consegui mudar para {target} Hz (código {rc}).");
            Thread.Sleep(1500);
        }

        // 4) janela sem borda cobrindo o óculos
        var form = new Form
        {
            FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
            Bounds = new System.Drawing.Rectangle(gr.Left, gr.Top, gr.Right - gr.Left, gr.Bottom - gr.Top),
            TopMost = true, BackColor = System.Drawing.Color.Black, Text = "AirScreens", ShowInTaskbar = true,
        };
        form.Show();
        Application.DoEvents();

        var renderer = new Renderer(glassAdapter, form.Handle, gr.Right - gr.Left, gr.Bottom - gr.Top) { DistanceM = cfg.Distance };

        // 5) telas: as do Windows na mesma placa (menos o próprio óculos e as em pé), mais um padrão de teste
        var slots = new[] { 0f, -40f, 40f, -80f, 80f, -120f, 120f };
        int slot = 0;
        foreach (var (ad, o, d) in outputsByAdapter)
        {
            if (d.DeviceName == gd.DeviceName) continue;
            var p = new Panel { Name = d.DeviceName };
            bool sameAdapter = ad.Description1.Luid.Equals(glassAdapter.Description1.Luid);
            bool rotated = d.Rotation is ModeRotation.Rotate90 or ModeRotation.Rotate270;
            if (!sameAdapter || rotated)
            {
                Console.WriteLine($"   {d.DeviceName}: fica de fora no teste ({(rotated ? "monitor em pé" : "está em outra placa de vídeo")}).");
                continue;
            }
            if (renderer.TryAddCapture(o, p, out var err)) Console.WriteLine($"   {d.DeviceName}: capturando ({p.W}x{p.H}).");
            else { Console.WriteLine($"   {d.DeviceName}: captura falhou ({err})."); continue; }
            if (slot == 2) slot++; // reserva +40° para o padrão de teste
            p.YawDeg = slots[Math.Min(slot++, slots.Length - 1)];
            renderer.Panels.Add(p);
        }
        renderer.Panels.Add(new Panel { Name = "padrão de teste", Mode = 1, YawDeg = renderer.Panels.Count == 0 ? 0 : 40f });
        Console.WriteLine($"{renderer.Panels.Count} tela(s) em volta: " + string.Join(", ", renderer.Panels.Select(p => $"{p.Name} a {p.YawDeg:+0;-0;0}°")));
        Console.WriteLine("Atalhos: Ctrl+Alt+0 recentraliza | Ctrl+Alt+1/2/3 inverte eixo | Ctrl+Alt+P previsão | Ctrl+Alt+↑/↓ distância | Ctrl+Alt+Q sai");

        // 5b) mouse não entra na tela do próprio óculos (lá o clique não faria nada)
        var glassRect = System.Drawing.Rectangle.FromLTRB(gr.Left, gr.Top, gr.Right, gr.Bottom);
        var allowedRects = renderer.Panels.Where(x => x.Mode == 0).Select(x => x.Desktop).ToList();
        if (allowedRects.Count == 0) allowedRects = Screen.AllScreens.Select(x => x.Bounds).Where(b => !b.IntersectsWith(glassRect)).ToList();
        using var guard = new MouseGuard(glassRect, pt => MouseGuard.ClampOut(pt, glassRect, allowedRects));
        Console.WriteLine("Atalho novo: Ctrl+Alt+M leva o ponteiro para a tela que você está olhando.");

        // 5c) janela que for parar na tela do óculos vai para a tela do centro
        var centerRect = renderer.Panels.Where(x => x.Mode == 0).MinBy(x => MathF.Abs(x.YawDeg))?.Desktop ?? Screen.PrimaryScreen!.Bounds;
        var glassMon = HotKeys.MonitorFromPoint(new System.Drawing.Point(glassRect.Left + glassRect.Width / 2, glassRect.Top + glassRect.Height / 2), 0);
        using var winGuard = new WindowGuard(glassMon, centerRect, form.Handle);

        // leva o ponteiro para o meio da tela que você está olhando (Ctrl+Alt+M ou botão do óculos segurado)
        void pointerToLooked()
        {
            var yawNow = tracker.AnglesDeg().yaw;
            var alvo = renderer.Panels.Where(x => x.Mode == 0).MinBy(x => MathF.Abs(x.YawDeg - yawNow));
            if (alvo != null) Cursor.Position = new System.Drawing.Point(alvo.Desktop.Left + alvo.Desktop.Width / 2, alvo.Desktop.Top + alvo.Desktop.Height / 2);
        }

        // 6) atalhos globais
        var hk = new HotKeys(form.Handle);
        hk.Add(1, Keys.D0); hk.Add(2, Keys.Q); hk.Add(3, Keys.D1); hk.Add(4, Keys.D2); hk.Add(5, Keys.D3);
        hk.Add(6, Keys.P); hk.Add(7, Keys.Up); hk.Add(8, Keys.Down); hk.Add(9, Keys.M);
        bool running = true;
        Application.AddMessageFilter(new HotKeyFilter(id =>
        {
            switch (id)
            {
                case 1: tracker.Recenter(); Console.WriteLine("Recentralizado."); break;
                case 2: running = false; break;
                case 3: tracker.FlipYaw = cfg.FlipYaw = !cfg.FlipYaw; Console.WriteLine($"Giro horizontal invertido: {cfg.FlipYaw}"); break;
                case 4: tracker.FlipPitch = cfg.FlipPitch = !cfg.FlipPitch; Console.WriteLine($"Giro vertical invertido: {cfg.FlipPitch}"); break;
                case 5: tracker.FlipRoll = cfg.FlipRoll = !cfg.FlipRoll; Console.WriteLine($"Inclinação invertida: {cfg.FlipRoll}"); break;
                case 6: cfg.Predict = !cfg.Predict; tracker.PredictSeconds = cfg.Predict ? 0.012f : 0; Console.WriteLine($"Previsão: {cfg.Predict}"); break;
                case 7: renderer.DistanceM = cfg.Distance = MathF.Min(cfg.Distance + 0.25f, 6f); Console.WriteLine($"Distância {cfg.Distance:0.00} m"); break;
                case 9: pointerToLooked(); break;
                case 8: renderer.DistanceM = cfg.Distance = MathF.Max(cfg.Distance - 0.25f, 0.75f); Console.WriteLine($"Distância {cfg.Distance:0.00} m"); break;
            }
        }));
        form.FormClosed += (_, _) => running = false;

        renderer.StartCapture();

        // 7) desenho numa thread própria, sincronizado com o óculos (Present com espera da atualização)
        var renderThread = new Thread(() =>
        {
            while (running)
            {
                var head = noImu ? Matrix4x4.Identity : tracker.HeadRotation();
                renderer.CursorPos = Cursor.Position;
                try { renderer.Render(head); }
                catch (Exception ex) { Console.WriteLine("Erro no desenho: " + ex.Message); running = false; }
            }
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Render" };
        renderThread.Start();

        // 8) laço da janela + relatório a cada segundo
        long lastPresented = 0, lastImu = 0; var lastFrames = new long[renderer.Panels.Count];
        var sw = System.Diagnostics.Stopwatch.StartNew(); double lastT = 0;
        while (running)
        {
            Application.DoEvents();
            Thread.Sleep(10);
            if (sw.Elapsed.TotalSeconds - lastT >= 1)
            {
                double dt = sw.Elapsed.TotalSeconds - lastT; lastT = sw.Elapsed.TotalSeconds;
                long pr = renderer.Presented; long im = imu?.Samples ?? 0;
                var caps = string.Join(" ", renderer.Panels.Select((p, i) => { var f = p.Frames - lastFrames[i]; lastFrames[i] = p.Frames; return p.Mode == 0 ? $"{p.Name.Replace(@"\\.\", "")}:{f / dt:0}" : ""; }).Where(s => s != ""));
                var (y, pt, rl) = tracker.AnglesDeg();
                string state = noImu ? "sem sensor" : tracker.Calibrating ? "CALIBRANDO (parado)" : $"giro {y,6:0.0}° vert {pt,6:0.0}° incl {rl,6:0.0}° | acel ({tracker.LastAccel.X:0.00} {tracker.LastAccel.Y:0.00} {tracker.LastAccel.Z:0.00})";
                Console.Write($"\rquadros {(pr - lastPresented) / dt,5:0}/s | sensor {(im - lastImu) / dt,5:0}/s | {state} | capturas/s {caps} | religou {imu?.Restarts ?? 0} outros {imu?.OtherPackets ?? 0} {imu?.LastEvent}      ");
                lastPresented = pr; lastImu = im;
            }
        }

        Console.WriteLine("\nSaindo...");
        renderThread.Join(2000);
        hk.Dispose();
        renderer.Dispose();
        form.Close();
        imu?.Dispose();
        if (changedRate) Displays.RestoreAll();
        if (vdd != null)
        {
            vddKeep?.Dispose();
            try { vdd.RemoveDisplay(vddIndex); Console.WriteLine("Tela virtual removida."); } catch (Exception ex) { Console.WriteLine("Falha ao remover a tela virtual: " + ex.Message); }
            vdd.Dispose();
        }
        SaveCfg(cfg);
        return 0;
    }

    static int? ArgInt(string[] a, string name)
    {
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out var v) ? v : null;
    }

    internal static Config LoadCfg()
    {
        try { if (File.Exists(CfgPath)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(CfgPath)) ?? new(); } catch { }
        return new();
    }
    internal static void SaveCfg(Config c)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(CfgPath)!); File.WriteAllText(CfgPath, JsonSerializer.Serialize(c, new JsonSerializerOptions { WriteIndented = true })); } catch { }
    }
}

sealed class HotKeys : IDisposable
{
    [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(System.Drawing.Point p, uint flags);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
    readonly IntPtr _h; readonly List<int> _ids = new();
    public HotKeys(IntPtr h) => _h = h;
    public void Add(int id, Keys k)
    {
        if (RegisterHotKey(_h, id, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)k)) _ids.Add(id);
        else Console.WriteLine($"Atalho Ctrl+Alt+{k} já está em uso por outro programa.");
    }
    public void Dispose() { foreach (var id in _ids) UnregisterHotKey(_h, id); }
}

sealed class HotKeyFilter(Action<int> onHotKey) : IMessageFilter
{
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg == 0x0312) { onHotKey((int)m.WParam); return true; }
        return false;
    }
}
