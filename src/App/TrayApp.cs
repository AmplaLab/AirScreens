// Casca do programa: ícone perto do relógio, menu, avisos e atalhos globais.
namespace AirScreens;

public sealed class TrayApp : ApplicationContext
{
    readonly NotifyIcon _icon;
    readonly SessionRunner _runner;
    readonly Form _msg = new(); // janela invisível só para receber os atalhos globais
    readonly HotKeys _hk;
    readonly ToolStripMenuItem _startup;
    readonly System.Windows.Forms.Timer _status;
    bool _exiting;

    static string StartupLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "AirScreens.lnk");

    public TrayApp(bool openSettings = false)
    {
        _startup = new ToolStripMenuItem("Iniciar com o Windows", null, (_, _) => ToggleStartup()) { Checked = File.Exists(StartupLink) };
        var menu = new ContextMenuStrip();
        var cfg = menu.Items.Add("Configurações…", null, (_, _) => OpenSettings());
        cfg.Font = new Font(cfg.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Recentralizar (Ctrl+Alt+0)", null, (_, _) => _runner?.Recenter());
        menu.Items.Add("Mouse na tela olhada (Ctrl+Alt+M)", null, (_, _) => _runner?.PointerToLooked());
        menu.Items.Add("Foto do óculos (Ctrl+Alt+P)", null, (_, _) => _runner?.Snapshot());
        var telas = new ToolStripMenuItem("Telas");
        telas.DropDownItems.Add("Mais perto / maiores (Ctrl+Alt+↑)", null, (_, _) => _runner?.ChangeArc(a => a.Bigger()));
        telas.DropDownItems.Add("Mais longe / menores (Ctrl+Alt+↓)", null, (_, _) => _runner?.ChangeArc(a => a.Smaller()));
        telas.DropDownItems.Add("Afastar uma da outra (Ctrl+Alt+→)", null, (_, _) => _runner?.ChangeArc(a => a.Apart()));
        telas.DropDownItems.Add("Juntar uma com a outra (Ctrl+Alt+←)", null, (_, _) => _runner?.ChangeArc(a => a.Together()));
        telas.DropDownItems.Add("Voltar ao padrão", null, (_, _) => _runner?.ChangeArc(_ => new ArcSettings()));
        menu.Items.Add(telas);
        menu.Items.Add(_startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Atalhos…", null, (_, _) => MessageBox.Show(SettingsForm.ShortcutsText,
            "AirScreens — atalhos", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.Add("Sair (Ctrl+Alt+Q)", null, (_, _) => Exit());

        _icon = new NotifyIcon { Icon = AppIcon.Get(SystemInformation.SmallIconSize.Width), Text = "AirScreens", ContextMenuStrip = menu, Visible = true };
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
        var chords = new GamepadChords();
        var pad = new System.Windows.Forms.Timer { Interval = 33 };
        pad.Tick += (_, _) =>
        {
            try
            {
                foreach (var act in chords.Update(XInput.Buttons()))
                    switch (act)
                    {
                        case PadAction.Recenter: _runner.Recenter(); break;
                        case PadAction.PointerToLooked: _runner.PointerToLooked(); break;
                        case PadAction.Bigger: _runner.ChangeArc(x => x.Bigger()); break;
                        case PadAction.Smaller: _runner.ChangeArc(x => x.Smaller()); break;
                        case PadAction.Apart: _runner.ChangeArc(x => x.Apart()); break;
                        case PadAction.Together: _runner.ChangeArc(x => x.Together()); break;
                    }
            }
            catch (Exception ex) { Log.Write("controle: " + ex.Message); }
        };
        pad.Start();

        _status = new System.Windows.Forms.Timer { Interval = 1000 };
        _status.Tick += (_, _) => _icon.Text = Trim("AirScreens — " + _runner.Status);
        _status.Start();

        Microsoft.Win32.SystemEvents.SessionEnding += OnSessionEnding; // desligar/sair do Windows: restaura antes

        Balloon("Ponha o óculos: as três telas aparecem sozinhas.", ToolTipIcon.Info);
        // começa só depois que o laço de mensagens estiver rodando (um erro logo no início precisa conseguir fechar)
        var go = new System.Windows.Forms.Timer { Interval = 100 };
        go.Tick += (_, _) => { go.Stop(); go.Dispose(); _runner.Start(); if (openSettings) OpenSettings(); };
        go.Start();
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
            _settings = new SettingsForm(_runner, () => File.Exists(StartupLink), ToggleStartup);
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
                lnk.Description = "AirScreens — telas no óculos XREAL Air 2";
                lnk.Save();
            }
        }
        catch (Exception ex) { Balloon("Não consegui mudar a inicialização: " + ex.Message, ToolTipIcon.Warning); }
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
        _runner.Dispose(); // para o desenho, remove as telas, restaura monitores e taxa
        _icon.Visible = false;
        _icon.Dispose();
        _msg.Dispose();
        ExitThread();
    }
}
