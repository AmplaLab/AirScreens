// Casca do programa: ícone perto do relógio, menu, avisos e atalhos globais.
namespace AirScreens;

public sealed class TrayApp : ApplicationContext
{
    readonly NotifyIcon _icon;
    readonly SessionRunner _runner;
    readonly Form _msg = new(); // janela invisível só para receber os atalhos globais
    readonly HotKeys _hk;
    ToolStripMenuItem _startup;
    readonly System.Windows.Forms.Timer _status;
    readonly RearButton _rear = new();
    readonly RearListener _rearListener;
    bool _exiting;

    static string StartupLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "AirScreens.lnk");

    public TrayApp(bool openSettings = false)
    {
        _icon = new NotifyIcon { Icon = AppIcon.Get(SystemInformation.SmallIconSize.Width), Text = "AirScreens", Visible = true };
        _startup = BuildMenu();
        _icon.DoubleClick += (_, _) => OpenSettings();

        _current = this;
        _runner = new SessionRunner();
        _runner.Message += m => { Log.Write("aviso: " + m); Balloon(m, ToolTipIcon.Info); };
        _runner.Fatal += m => { Log.Write("fatal: " + m); Balloon(m, ToolTipIcon.Error); MessageBox.Show(m, "AirScreens", MessageBoxButtons.OK, MessageBoxIcon.Error); Exit(); };

        _ = _msg.Handle; // cria a janela sem mostrar
        _hk = new HotKeys(_msg.Handle);
        _hk.Add(1, Keys.D0); _hk.Add(2, Keys.M); _hk.Add(3, Keys.Q);
        _hk.Add(4, Keys.Up); _hk.Add(5, Keys.Down); _hk.Add(6, Keys.Right); _hk.Add(7, Keys.Left); _hk.Add(8, Keys.P);
        Application.AddMessageFilter(new HotKeyFilter(id =>
        {
            switch (id)
            {
                case 1: _runner.Recenter(); break;
                case 2: _runner.PointerToLooked(); break;
                case 3: Exit(); break;
                case 4: _runner.ChangeArc(a => a.Bigger()); break;
                case 5: _runner.ChangeArc(a => a.Smaller()); break;
                case 6: _runner.ChangeArc(a => a.Apart()); break;
                case 7: _runner.ChangeArc(a => a.Together()); break;
                case 8: _runner.Snapshot(); break;
            }
        }));

        // controle (ROG Ally ou outro XInput): segurar View + Menu e apertar A, B ou o direcional
        _rearListener = new RearListener(_rear);
        var chords = new GamepadChords();
        var picker = new ModePicker();
        bool rearBefore = false;
        var pad = new System.Windows.Forms.Timer { Interval = 33 };
        pad.Tick += (_, _) =>
        {
            try
            {
                if (_exiting) return;
                bool rear = _rear.Active(Environment.TickCount64);
                if (rear && !rearBefore) Log.Write("botão de trás: atalho armado");
                rearBefore = rear;
                var acts = chords.Update(XInput.Buttons(), rear).ToList();
                if (rear) foreach (var a in acts) _rear.Used(a, Environment.TickCount64);
                if (_rear.Take() is PadAction own) acts.Add(own);
                foreach (var act in acts)
                {
                    Log.Write("controle: " + act);
                    switch (act)
                    {
                        case PadAction.OnlyGlasses:
                            _runner.OnlyGlasses = !_runner.OnlyGlasses;
                            Balloon(_runner.OnlyGlasses ? L.T("Só o óculos: ligado.", "Glasses only: on.") : L.T("Só o óculos: desligado.", "Glasses only: off."), ToolTipIcon.Info);
                            break;
                        case PadAction.Snapshot: _runner.Snapshot(); break;
                        case PadAction.PreviousMode: picker.Press(-1, _runner.Mode, Environment.TickCount64); break;
                        case PadAction.NextMode: picker.Press(+1, _runner.Mode, Environment.TickCount64); break;
                        case PadAction.Lower: _runner.ChangeArc(x => x.Lower()); break;
                        case PadAction.Higher: _runner.ChangeArc(x => x.Higher()); break;
                        case PadAction.Curve: _runner.ChangeArc(x => x.NextCurve()); break;
                        case PadAction.Exit: Exit(); return;
                        case PadAction.Recenter: _runner.Recenter(); break;
                        case PadAction.PointerToLooked: _runner.PointerToLooked(); break;
                        case PadAction.Bigger: _runner.ChangeArc(x => x.Bigger()); break;
                        case PadAction.Smaller: _runner.ChangeArc(x => x.Smaller()); break;
                        case PadAction.Apart: _runner.ChangeArc(x => x.Apart()); break;
                        case PadAction.Together: _runner.ChangeArc(x => x.Together()); break;
                    }
                }
                if (picker.Due(Environment.TickCount64) is ScreenMode mode) _runner.ChangeMode(mode);
            }
            catch (Exception ex) { Log.Write("controle: " + ex.Message); }
        };
        pad.Start();

        _status = new System.Windows.Forms.Timer { Interval = 1000 };
        _status.Tick += (_, _) => _icon.Text = Trim("AirScreens — " + _runner.Status);
        _status.Start();

        Microsoft.Win32.SystemEvents.SessionEnding += OnSessionEnding; // desligar/sair do Windows: restaura antes

        Balloon(L.T("Ponha o óculos: as telas aparecem sozinhas.", "Put the glasses on: the screens appear by themselves."), ToolTipIcon.Info);
        // começa só depois que o laço de mensagens estiver rodando (um erro logo no início precisa conseguir fechar)
        var go = new System.Windows.Forms.Timer { Interval = 100 };
        go.Tick += (_, _) => { go.Stop(); go.Dispose(); _runner.Start(); if (openSettings) OpenSettings(); };
        go.Start();
    }

    ToolStripMenuItem BuildMenu()
    {
        var startup = new ToolStripMenuItem(L.T("Iniciar com o Windows", "Start with Windows"), null, (_, _) => ToggleStartup()) { Checked = File.Exists(StartupLink) };
        var menu = new ContextMenuStrip();
        var cfg = menu.Items.Add(L.T("Configurações…", "Settings…"), null, (_, _) => OpenSettings());
        cfg.Font = new Font(cfg.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Recentralizar (Ctrl+Alt+0)", "Recenter (Ctrl+Alt+0)"), null, (_, _) => _runner?.Recenter());
        menu.Items.Add(L.T("Mouse na tela olhada (Ctrl+Alt+M)", "Mouse to the screen you look at (Ctrl+Alt+M)"), null, (_, _) => _runner?.PointerToLooked());
        menu.Items.Add(L.T("Foto do óculos (Ctrl+Alt+P)", "Glasses snapshot (Ctrl+Alt+P)"), null, (_, _) => _runner?.Snapshot());
        var telas = new ToolStripMenuItem(L.T("Telas", "Screens"));
        telas.DropDownItems.Add(L.T("Mais perto / maiores (Ctrl+Alt+↑)", "Closer / bigger (Ctrl+Alt+↑)"), null, (_, _) => _runner?.ChangeArc(a => a.Bigger()));
        telas.DropDownItems.Add(L.T("Mais longe / menores (Ctrl+Alt+↓)", "Farther / smaller (Ctrl+Alt+↓)"), null, (_, _) => _runner?.ChangeArc(a => a.Smaller()));
        telas.DropDownItems.Add(L.T("Afastar uma da outra (Ctrl+Alt+→)", "Spread apart (Ctrl+Alt+→)"), null, (_, _) => _runner?.ChangeArc(a => a.Apart()));
        telas.DropDownItems.Add(L.T("Juntar uma com a outra (Ctrl+Alt+←)", "Bring together (Ctrl+Alt+←)"), null, (_, _) => _runner?.ChangeArc(a => a.Together()));
        telas.DropDownItems.Add(L.T("Voltar ao padrão", "Reset to default"), null, (_, _) => _runner?.ChangeArc(_ => new ArcSettings()));
        menu.Items.Add(telas);
        var only = new ToolStripMenuItem(L.T("Usar só o óculos", "Glasses only"), null, (_, _) => { if (_runner != null) _runner.OnlyGlasses = !_runner.OnlyGlasses; });
        menu.Opening += (_, _) => only.Checked = _runner?.OnlyGlasses ?? false;
        menu.Items.Add(only);
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Atalhos…", "Shortcuts…"), null, (_, _) => MessageBox.Show(SettingsForm.ShortcutsText,
            L.T("AirScreens — atalhos", "AirScreens — shortcuts"), MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.Add(L.T("Sobre…", "About…"), null, (_, _) => About.Show());
        menu.Items.Add(L.T("Sair (Ctrl+Alt+Q)", "Exit (Ctrl+Alt+Q)"), null, (_, _) => Exit());
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = menu;
        old?.Dispose();
        return startup;
    }

    /// <summary>Troca o idioma (auto, pt ou en): guarda, refaz o menu e reabre a janela de configurações.</summary>
    void ChangeLanguage(string choice)
    {
        _runner.Language = choice;
        L.Set(choice);
        _startup = BuildMenu();
        if (_settings != null && !_settings.IsDisposed) { _settings.Close(); _settings = null; OpenSettings(); }
    }

    static TrayApp? _current;
    /// <summary>Limpeza de emergência (erro não tratado): restaura os monitores.</summary>
    public static void Emergency() { try { _current?._runner.Dispose(); } catch { } }

    void OnSessionEnding(object? sender, Microsoft.Win32.SessionEndingEventArgs e) => Exit();

    static string Trim(string s) => s.Length > 63 ? s[..63] : s; // limite do texto do ícone

    void Balloon(string text, ToolTipIcon kind)
    {
        _icon.BalloonTipTitle = "AirScreens";
        _icon.BalloonTipText = text;
        _icon.BalloonTipIcon = kind;
        _icon.ShowBalloonTip(5000);
    }

    SettingsForm? _settings;
    void OpenSettings()
    {
        if (_settings == null || _settings.IsDisposed)
        {
            _settings = new SettingsForm(_runner, () => File.Exists(StartupLink), ToggleStartup, ChangeLanguage);
            _settings.Show();
        }
        if (_settings.WindowState == FormWindowState.Minimized) _settings.WindowState = FormWindowState.Normal;
        _settings.Activate();
    }

    void ToggleStartup()
    {
        try
        {
            if (File.Exists(StartupLink)) File.Delete(StartupLink);
            else
            {
                var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
                dynamic lnk = ((dynamic)shell).CreateShortcut(StartupLink);
                lnk.TargetPath = Environment.ProcessPath;
                lnk.WorkingDirectory = AppContext.BaseDirectory;
                lnk.Description = L.T("AirScreens — telas no óculos XREAL Air 2", "AirScreens — screens in the XREAL Air 2 glasses");
                lnk.Save();
            }
        }
        catch (Exception ex) { Balloon(L.T("Não consegui mudar a inicialização: ", "Could not change the startup setting: ") + ex.Message, ToolTipIcon.Warning); }
        _startup.Checked = File.Exists(StartupLink);
    }

    void Exit()
    {
        if (_exiting) return;
        _exiting = true;
        Log.Write("saindo");
        Microsoft.Win32.SystemEvents.SessionEnding -= OnSessionEnding;
        _status.Stop();
        _hk.Dispose();
        _rearListener.Dispose();
        _runner.Dispose(); // para o desenho, remove as telas, restaura monitores e taxa
        _icon.Visible = false;
        _icon.Dispose();
        _msg.Dispose();
        ExitThread();
    }
}
