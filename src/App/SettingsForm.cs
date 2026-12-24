// Janela de configurações (como a do Nebula): quantas telas, tamanho, espaço e altura, com vista de cima.
// Tudo vale na hora e fica guardado; os atalhos do teclado e do controle continuam iguais.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AirScreens;

public sealed class SettingsForm : Form
{
    public static string ShortcutsText => L.T(
        "Teclado:\n" +
        "Ctrl+Alt+0  recentralizar\nCtrl+Alt+M  mouse na tela olhada\nCtrl+Alt+↑ / ↓  telas mais perto / mais longe\n" +
        "Ctrl+Alt+→ / ←  afastar / juntar\nCtrl+Alt+P  foto do que o óculos mostra\nCtrl+Alt+Q  sair\n\n" +
        "ROG Ally (modo Gamepad): dois toques no botão de trás recentralizam. Para o resto, dê um toque no botão de trás, solte e aperte (nos ajustes, pode apertar várias vezes seguidas):\n(em outro controle de Xbox, segure View + Menu e aperte)\n" +
        "A  recentralizar\nB  mouse na tela olhada\n↑ / ↓  telas mais perto / mais longe\n→ / ←  afastar / juntar\nRT / LT  telas mais altas / mais baixas\nRB / LB  próximo modo / modo anterior (1, 2, 3 telas, tela larga)\n" +
        "Apertar o analógico esquerdo  curvatura\nX  usar só o óculos (liga / desliga)\nY  foto do óculos\nApertar o analógico direito  sair",
        "Keyboard:\n" +
        "Ctrl+Alt+0  recenter\nCtrl+Alt+M  mouse to the screen you look at\nCtrl+Alt+↑ / ↓  screens closer / farther\n" +
        "Ctrl+Alt+→ / ←  spread apart / bring together\nCtrl+Alt+P  snapshot of what the glasses show\nCtrl+Alt+Q  exit\n\n" +
        "ROG Ally (Gamepad mode): tap the back button twice to recenter. For the rest, tap the back button, let go and press (adjustments can be pressed several times in a row):\n(on any other Xbox controller, hold View + Menu and press)\n" +
        "A  recenter\nB  mouse to the screen you look at\n↑ / ↓  screens closer / farther\n→ / ←  spread apart / bring together\nRT / LT  screens higher / lower\nRB / LB  next / previous mode (1, 2, 3 screens, ultrawide)\n" +
        "Left stick click  curvature\nX  glasses only (on / off)\nY  snapshot\nRight stick click  exit");

    readonly SessionRunner _runner;
    readonly Label _status = new() { AutoSize = false, Height = 22, Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft };
    readonly Dictionary<ScreenMode, RadioButton> _modes = new();
    readonly TopView _view = new() { Height = 170, Dock = DockStyle.Top };
    readonly TrackBar _size = Bar(20, 70), _gap = Bar(0, 30), _height = Bar(-20, 20), _curve = Bar(0, 200);
    readonly Label _sizeV = Val(), _gapV = Val(), _heightV = Val(), _curveV = Val();
    readonly CheckBox _startup = new() { Text = L.T("Iniciar com o Windows", "Start with Windows"), AutoSize = true };
    readonly ComboBox _lang = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    readonly CheckBox _only = new() { Text = L.T("Usar só o óculos (apaga as outras telas durante o uso)", "Glasses only (turns the other screens off while in use)"), AutoSize = true };
    readonly System.Windows.Forms.Timer _sync = new() { Interval = 500 };
    bool _loading;

    public SettingsForm(SessionRunner runner, Func<bool> startupOn, Action toggleStartup, Action<string> changeLanguage)
    {
        _runner = runner;
        Text = L.T("AirScreens — configurações", "AirScreens — settings");
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 684);
        Padding = new Padding(16);
        Icon = AppIcon.Get(32);

        var modes = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, WrapContents = false };
        foreach (var m in new[] { ScreenMode.Uma, ScreenMode.Duas, ScreenMode.Tres, ScreenMode.Larga })
        {
            var rb = new RadioButton
            {
                Text = ScreenModes.Name(m), Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(116, 36), Margin = new Padding(0, 0, 6, 0), FlatStyle = FlatStyle.System,
            };
            rb.CheckedChanged += (_, _) => { if (rb.Checked && !_loading) OnMode(m); };
            _modes[m] = rb;
            modes.Controls.Add(rb);
        }

        var sliders = new TableLayoutPanel { Dock = DockStyle.Top, Height = 200, ColumnCount = 3, RowCount = 4 };
        sliders.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        sliders.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sliders.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        AddRow(sliders, 0, L.T("Tamanho (zoom)", "Size (zoom)"), _size, _sizeV);
        AddRow(sliders, 1, L.T("Espaço entre telas", "Gap between screens"), _gap, _gapV);
        AddRow(sliders, 2, L.T("Altura", "Height"), _height, _heightV);
        AddRow(sliders, 3, L.T("Curvatura (plana ↔ curva)", "Curvature (flat ↔ curved)"), _curve, _curveV);
        _curve.LargeChange = 10;
        foreach (var b in new[] { _size, _gap, _height, _curve }) b.ValueChanged += (_, _) => { if (!_loading) OnSliders(); };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 84 };
        buttons.Controls.Add(Btn(L.T("Recentralizar", "Recenter"), () => _runner.Recenter()));
        buttons.Controls.Add(Btn(L.T("Voltar ao padrão", "Reset"), () => { _runner.ChangeArc(_ => new ArcSettings()); LoadValues(); }));
        buttons.Controls.Add(Btn(L.T("Foto do óculos", "Snapshot"), () => _runner.Snapshot()));
        buttons.Controls.Add(Btn(L.T("Atalhos", "Shortcuts"), () => MessageBox.Show(this, ShortcutsText, L.T("AirScreens — atalhos", "AirScreens — shortcuts"), MessageBoxButtons.OK, MessageBoxIcon.Information)));
        buttons.Controls.Add(Btn(L.T("Sobre", "About"), () => About.Show(this)));

        _startup.Checked = startupOn();
        _startup.CheckedChanged += (_, _) => { if (!_loading) { toggleStartup(); _startup.Checked = startupOn(); } };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34 };
        bottom.Controls.Add(_startup);
        var langCodes = new[] { "auto", "pt", "en" };
        _lang.Items.AddRange(new object[] { L.T("Idioma: automático", "Language: automatic"), "Idioma: Português", "Language: English" });
        _lang.SelectedIndex = Math.Max(0, Array.IndexOf(langCodes, runner.Language));
        _lang.Margin = new Padding(24, 2, 0, 0);
        _lang.SelectedIndexChanged += (_, _) => { if (!_loading && langCodes[_lang.SelectedIndex] != _runner.Language) BeginInvoke(() => changeLanguage(langCodes[_lang.SelectedIndex])); };
        bottom.Controls.Add(_lang);

        _only.CheckedChanged += (_, _) => { if (!_loading) _runner.OnlyGlasses = _only.Checked; };
        var onlyRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34 };
        onlyRow.Controls.Add(_only);

        // Dock = Top empilha de baixo para cima na ordem de inclusão: inclui do último para o primeiro
        Controls.Add(bottom);
        Controls.Add(onlyRow);
        Controls.Add(buttons);
        Controls.Add(sliders);
        Controls.Add(_view);
        Controls.Add(modes);
        Controls.Add(Caption(L.T("Telas", "Screens")));
        Controls.Add(_status);

        LoadValues();
        _sync.Tick += (_, _) => { _status.Text = _runner.Status; if (!Capture && !_size.Focused && !_gap.Focused && !_height.Focused && !_curve.Focused) LoadValues(); };
        _sync.Start();
        FormClosed += (_, _) => _sync.Dispose();
    }

    void LoadValues()
    {
        _loading = true;
        try
        {
            var a = _runner.Arc;
            _modes[_runner.Mode].Checked = true;
            _size.Value = (int)Math.Round(Math.Clamp(a.WidthDeg, 20, 70));
            _gap.Value = (int)Math.Round(Math.Clamp(a.GapDeg, 0, 30));
            _height.Value = (int)Math.Round(Math.Clamp(a.HeightDeg, -20, 20));
            _curve.Value = (int)Math.Round(Math.Clamp(a.CurvaturePct, 0, 200));
            _only.Checked = _runner.OnlyGlasses;
            ShowValues(a);
        }
        finally { _loading = false; }
    }

    void ShowValues(ArcSettings a)
    {
        _sizeV.Text = $"{a.WidthDeg:0.#}°"; _gapV.Text = $"{a.GapDeg:0.#}°"; _heightV.Text = $"{(a.HeightDeg > 0 ? "+" : "")}{a.HeightDeg:0.#}°";
        _curveV.Text = a.CurvaturePct < 0.5f ? L.T("plana", "flat") : $"{a.CurvaturePct:0}%";
        _view.Show(_runner.Mode, a);
    }

    void OnSliders()
    {
        var a = new ArcSettings { WidthDeg = _size.Value, GapDeg = _gap.Value, HeightDeg = _height.Value, CurvaturePct = _curve.Value };
        _runner.ChangeArc(_ => a);
        ShowValues(a);
    }

    void OnMode(ScreenMode m)
    {
        _status.Text = L.T($"Trocando para {ScreenModes.Name(m)}… (uns 15 segundos)", $"Switching to {ScreenModes.Name(m)}… (about 15 seconds)");
        _view.Show(m, _runner.Arc);
        UseWaitCursor = true; Enabled = false;
        Application.DoEvents();
        try { _runner.ChangeMode(m); }
        finally { UseWaitCursor = false; Enabled = true; LoadValues(); }
    }

    static TrackBar Bar(int min, int max) => new()
    {
        Minimum = min, Maximum = max, TickStyle = TickStyle.None, Dock = DockStyle.Fill, SmallChange = 1, LargeChange = 2,
    };
    static Label Val() => new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
    static Label Caption(string t) => new() { Text = t, Dock = DockStyle.Top, Height = 26, ForeColor = SystemColors.GrayText };
    static Button Btn(string t, Action a)
    {
        var b = new Button { Text = t, AutoSize = true, Height = 34, Margin = new Padding(0, 0, 8, 6), Padding = new Padding(8, 0, 8, 0) };
        b.Click += (_, _) => a();
        return b;
    }
    static void AddRow(TableLayoutPanel t, int row, string label, Control bar, Control val)
    {
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        t.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = SystemColors.GrayText }, 0, row);
        t.Controls.Add(bar, 1, row);
        t.Controls.Add(val, 2, row);
    }

    /// <summary>Vista de cima: a cabeça, a visão do óculos e as telas em arco.</summary>
    sealed class TopView : Control
    {
        ScreenMode _mode = ScreenMode.Tres;
        ArcSettings _arc = new();
        public TopView() { DoubleBuffered = true; }
        public void Show(ScreenMode m, ArcSettings a) { _mode = m; _arc = a; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float cx = Width / 2f, cy = Height - 14, r = Height - 34;
            var size = ScreenModes.Resolution(_mode);
            var rects = Enumerable.Range(0, ScreenModes.Count(_mode)).Select(i => new Rectangle(i * size.Width, 0, size.Width, size.Height)).ToList();
            var arc = new ScreenArc(rects, _arc);

            using var fov = new Pen(SystemColors.GrayText, 1) { DashStyle = DashStyle.Dash };
            foreach (var deg in new[] { -23f, 23f })
            {
                float a = (deg - 90) * MathF.PI / 180f;
                g.DrawLine(fov, cx, cy, cx + (r + 18) * MathF.Cos(a), cy + (r + 18) * MathF.Sin(a));
            }
            using var screen = new Pen(Color.FromArgb(0x53, 0x4A, 0xB7), 7) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
            foreach (var p in arc.Panels)
            {
                // a tela vista de cima: plana ou curva, girada para o lugar dela (distância 1 = r pixels)
                var curve = PanelCurve.For(p.WidthDeg, 1f, _arc.CurvaturePct / 100f);
                float yaw = p.YawDeg * MathF.PI / 180f;
                var pts = Enumerable.Range(0, 25).Select(k =>
                {
                    var q = curve.Point(k / 24f - 0.5f);
                    float x = q.X * MathF.Cos(yaw) + q.Z * MathF.Sin(yaw), z = -q.X * MathF.Sin(yaw) + q.Z * MathF.Cos(yaw);
                    return new PointF(cx + r * x, cy - r * z);
                }).ToArray();
                g.DrawLines(screen, pts);
            }
            using var head = new Pen(SystemColors.ControlText, 1.5f);
            g.DrawEllipse(head, cx - 9, cy - 9, 18, 18);
            using var txt = new SolidBrush(SystemColors.GrayText);
            g.DrawString(L.T("visão do óculos", "glasses view"), Font, txt, cx + 70, 4);
        }
    }
}
