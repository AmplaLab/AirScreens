// Desenha as telas no óculos com Direct3D 11. As telas do Windows são copiadas pela Desktop Duplication
// (só as que estão na mesma placa de vídeo do óculos, neste protótipo).
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace AirScreens;

public sealed class Panel
{
    public string Name = "";
    public IDXGIOutputDuplication? Dup;
    public IDXGIOutput1? Output;
    // lado da captura (aparelho próprio): textura compartilhada com trava
    public ID3D11Texture2D? CapShared;
    public IDXGIKeyedMutex? CapMutex;
    // lado do desenho: a mesma textura aberta aqui + cópia local que o desenho usa
    public ID3D11Texture2D? RenShared;
    public IDXGIKeyedMutex? RenMutex;
    public ID3D11Texture2D? Tex;
    public ID3D11ShaderResourceView? Srv;
    public volatile bool Dirty;
    public int W = 1920, H = 1080;
    public int Mode; // 0 = tela capturada, 1 = padrão de teste
    public float YawDeg;
    public float PitchDeg;
    public PanelCurve Curve;
    public float WidthM = 1.30f;
    public long Frames;
    public System.Drawing.Rectangle Desktop; // posição da tela no Windows
}

public sealed class Renderer : IDisposable
{
    const string Hlsl = @"
cbuffer C : register(b0) { row_major float4x4 wvp; float mode; float time; float bend; float halfArc; float4 geo; };
Texture2D tex : register(t0);
SamplerState smp : register(s0);
struct VSIn { float3 pos : POSITION; float2 uv : TEXCOORD; };
struct PSIn { float4 pos : SV_POSITION; float2 uv : TEXCOORD; };
PSIn VS(VSIn i) {
    PSIn o; float3 p = i.pos;
    // tela curva: geo = largura, altura, distância, raio (metros); a matriz só gira para o lugar da tela
    if (bend > 0.5) { float a = i.pos.x * 2 * halfArc; p = float3(geo.w * sin(a), i.pos.y * geo.y, geo.z - geo.w + geo.w * cos(a)); }
    o.pos = mul(float4(p, 1), wvp); o.uv = i.uv; return o;
}
float4 PS(PSIn i) : SV_Target {
    if (mode > 1.5) return tex.Sample(smp, i.uv);
    if (mode < 0.5) return float4(tex.Sample(smp, i.uv).rgb, 1);
    float2 g = floor(i.uv * float2(16, 9));
    float c = fmod(g.x + g.y, 2) * 0.12 + 0.08;
    float3 col = float3(c, c, c * 1.4);
    float bar = abs(frac(time * 0.5) - i.uv.x) < 0.006 ? 1 : 0;
    float barH = abs(frac(time * 0.37) - i.uv.y) < 0.01 ? 1 : 0;
    float border = (i.uv.x < 0.004 || i.uv.x > 0.996 || i.uv.y < 0.007 || i.uv.y > 0.993) ? 1 : 0;
    col = max(col, bar.xxx);
    col = max(col, float3(barH, barH * 0.6, 0));
    col = max(col, float3(0, border * 0.8, border));
    return float4(col, 1);
}";

    [StructLayout(LayoutKind.Sequential)]
    struct Consts { public Matrix4x4 Wvp; public float Mode, Time, Bend, HalfArc; public Vector4 Geo; }
    const int Strips = 48; // a tela é desenhada em 48 faixas na largura (para poder curvar)

    readonly ID3D11Device _dev;
    readonly ID3D11DeviceContext _ctx;
    readonly IDXGISwapChain1 _swap;
    ID3D11RenderTargetView _rtv;
    readonly ID3D11VertexShader _vs;
    readonly ID3D11PixelShader _ps;
    readonly ID3D11InputLayout _layout;
    readonly ID3D11Buffer _vb, _cb;
    readonly ID3D11SamplerState _smp;
    readonly ID3D11RasterizerState _rs;
    readonly int _w, _h;
    public readonly List<Panel> Panels = new();
    readonly IDXGIAdapter1 _adapter;
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    public float HFovDeg = 40.6f, VFovDeg = 23.5f; // Air 2: ~46° na diagonal
    public float DistanceM = 2.0f;
    public long Presented;

    /// <summary>Posiciona as telas capturadas (na ordem esquerda→direita) conforme o arco.</summary>
    string? _snapPath;
    /// <summary>Pede uma foto do próximo quadro do óculos (PNG); o aviso vem por SnapshotSaved.</summary>
    public void RequestSnapshot(string path) => _snapPath = path;
    public event Action<string, Exception?>? SnapshotSaved;

    void SaveTexture(ID3D11Texture2D back, string path)
    {
        try
        {
            var d = back.Description;
            d.Usage = ResourceUsage.Staging; d.BindFlags = BindFlags.None; d.CPUAccessFlags = CpuAccessFlags.Read; d.MiscFlags = ResourceOptionFlags.None;
            using var st = _dev.CreateTexture2D(d);
            _ctx.CopyResource(st, back);
            var map = _ctx.Map(st, 0, MapMode.Read);
            int w = (int)d.Width, h = (int)d.Height;
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++) Marshal.Copy(map.DataPointer + y * (int)map.RowPitch, px, y * w * 4, w * 4);
            _ctx.Unmap(st, 0);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    var bd = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
                    for (int y = 0; y < h; y++) Marshal.Copy(px, y * w * 4, bd.Scan0 + y * bd.Stride, w * 4);
                    bmp.UnlockBits(bd);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    SnapshotSaved?.Invoke(path, null);
                }
                catch (Exception ex) { SnapshotSaved?.Invoke(path, ex); }
            });
        }
        catch (Exception ex) { SnapshotSaved?.Invoke(path, ex); }
    }

    public void ApplyArc(ScreenArc arc, IReadOnlyList<Panel> leftToRight)
    {
        DistanceM = arc.DistanceM;
        for (int i = 0; i < leftToRight.Count && i < arc.Panels.Count; i++)
        {
            leftToRight[i].YawDeg = arc.Panels[i].YawDeg;
            leftToRight[i].PitchDeg = arc.Panels[i].PitchDeg;
            leftToRight[i].Curve = PanelCurve.For(arc.Panels[i].WidthDeg, arc.DistanceM, arc.CurvaturePct / 100f);
            leftToRight[i].WidthM = leftToRight[i].Curve.WidthM;
        }
    }

    public Renderer(IDXGIAdapter1 adapter, IntPtr hwnd, int w, int h)
    {
        _adapter = adapter; _w = w; _h = h;
        D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport,
            new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 }, out _dev!, out _ctx!).CheckError();

        using var factory = adapter.GetParent<IDXGIFactory2>();
        var desc = new SwapChainDescription1
        {
            Width = (uint)w, Height = (uint)h, Format = Format.B8G8R8A8_UNorm,
            BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.FlipDiscard, Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore,
        };
        _swap = factory.CreateSwapChainForHwnd(_dev, hwnd, desc);
        factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAltEnter);
        using (var dxgiDev = _dev.QueryInterface<IDXGIDevice1>()) dxgiDev.MaximumFrameLatency = 1;
        using (var back = _swap.GetBuffer<ID3D11Texture2D>(0)) _rtv = _dev.CreateRenderTargetView(back);

        var vsb = Compiler.Compile(Hlsl, "VS", "air.hlsl", "vs_5_0");
        var psb = Compiler.Compile(Hlsl, "PS", "air.hlsl", "ps_5_0");
        _vs = _dev.CreateVertexShader(vsb.Span);
        _ps = _dev.CreatePixelShader(psb.Span);
        _layout = _dev.CreateInputLayout(new[]
        {
            new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
            new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 12, 0),
        }, vsb.Span);

        // quadrado unitário (-0,5..0,5) em faixas verticais, dois triângulos por faixa
        var v = new List<float>();
        for (int k = 0; k < Strips; k++)
        {
            float u0 = k / (float)Strips, u1 = (k + 1) / (float)Strips, x0 = u0 - 0.5f, x1 = u1 - 0.5f;
            v.AddRange(new[] { x0, 0.5f, 0, u0, 0,  x1, 0.5f, 0, u1, 0,  x1, -0.5f, 0, u1, 1 });
            v.AddRange(new[] { x0, 0.5f, 0, u0, 0,  x1, -0.5f, 0, u1, 1,  x0, -0.5f, 0, u0, 1 });
        }
        _vb = _dev.CreateBuffer(v.ToArray(), BindFlags.VertexBuffer);
        _cb = _dev.CreateBuffer(new BufferDescription((uint)Marshal.SizeOf<Consts>(), BindFlags.ConstantBuffer));
        _smp = _dev.CreateSamplerState(new SamplerDescription(Filter.Anisotropic, TextureAddressMode.Clamp) { MaxAnisotropy = 8 });
        _rs = _dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid));
    }

    // A captura roda num aparelho Direct3D separado e numa thread separada: assim a espera pela tela do
    // Windows (que pode estar a 60 Hz) não segura o desenho do óculos (120 Hz).
    ID3D11Device? _capDev;
    ID3D11DeviceContext? _capCtx;
    Thread? _capThread;
    volatile bool _capRunning;

    /// <summary>Liga a captura de uma tela do Windows (tem de estar nesta mesma placa de vídeo).</summary>
    public bool TryAddCapture(IDXGIOutput output, Panel p, out string error)
    {
        error = "";
        try
        {
            if (_capDev == null)
                D3D11.D3D11CreateDevice(_adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport,
                    new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 }, out _capDev!, out _capCtx!).CheckError();
            p.Output = output.QueryInterface<IDXGIOutput1>();
            p.Dup = p.Output.DuplicateOutput(_capDev);
            var d = p.Dup.Description;
            p.W = (int)d.ModeDescription.Width; p.H = (int)d.ModeDescription.Height;
            var dc = output.Description.DesktopCoordinates;
            p.Desktop = System.Drawing.Rectangle.FromLTRB(dc.Left, dc.Top, dc.Right, dc.Bottom);
            var desc = new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1,
                BindFlags.ShaderResource | BindFlags.RenderTarget, ResourceUsage.Default, CpuAccessFlags.None, 1, 0,
                ResourceOptionFlags.SharedKeyedMutex);
            p.CapShared = _capDev.CreateTexture2D(desc);
            p.CapMutex = p.CapShared.QueryInterface<IDXGIKeyedMutex>();
            IntPtr handle;
            using (var r = p.CapShared.QueryInterface<IDXGIResource>()) handle = r.SharedHandle;
            p.RenShared = _dev.OpenSharedResource<ID3D11Texture2D>(handle);
            p.RenMutex = p.RenShared.QueryInterface<IDXGIKeyedMutex>();
            p.Tex = _dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)p.W, (uint)p.H, 1, 1,
                BindFlags.ShaderResource, ResourceUsage.Default));
            p.Srv = _dev.CreateShaderResourceView(p.Tex);
            p.Mode = 0;
            return true;
        }
        catch (Exception ex) { error = ex.Message; p.Mode = 1; return false; }
    }

    public void StartCapture()
    {
        if (_capDev == null) return;
        _capRunning = true;
        _capThread = new Thread(CaptureLoop) { IsBackground = true, Name = "Captura", Priority = ThreadPriority.AboveNormal };
        _capThread.Start();
    }

    void CaptureLoop()
    {
        var caps = Panels.Where(p => p.Dup != null).ToList();
        uint wait = caps.Count <= 1 ? 50u : 4u; // com uma tela só, espera o próximo quadro dela
        while (_capRunning)
        {
            foreach (var p in caps)
            {
                if (p.Dup == null)
                {
                    try { p.Dup = p.Output!.DuplicateOutput(_capDev!); } catch { Thread.Sleep(200); }
                    continue;
                }
                SharpGen.Runtime.Result r;
                OutduplFrameInfo info; IDXGIResource? res;
                try { r = p.Dup.AcquireNextFrame(wait, out info, out res); }
                catch { try { p.Dup.Dispose(); } catch { } p.Dup = null; continue; }
                if (r.Failure)
                {
                    if (r.Code == Vortice.DXGI.ResultCode.AccessLost.Code) { p.Dup.Dispose(); p.Dup = null; }
                    continue;
                }
                try
                {
                    if (info.PointerShapeBufferSize > 0) ReadPointerShape(p.Dup, info.PointerShapeBufferSize);
                    if (info.LastPresentTime != 0 || info.AccumulatedFrames > 0)
                    {
                        using var src = res!.QueryInterface<ID3D11Texture2D>();
                        // a trava só é segurada o tempo de enfileirar a cópia (microssegundos)
                        p.CapMutex!.AcquireSync(0, -1);
                        _capCtx!.CopyResource(p.CapShared!, src);
                        p.CapMutex.ReleaseSync(0);
                        p.Dirty = true;
                        p.Frames++;
                    }
                }
                catch { } // um quadro ruim não derruba a cópia: o próximo tenta de novo
                finally { res?.Dispose(); try { p.Dup?.ReleaseFrame(); } catch { } }
            }
        }
    }

    void ReadPointerShape(IDXGIOutputDuplication dup, uint size)
    {
        var buf = new byte[size];
        unsafe
        {
            fixed (byte* b = buf)
            {
                if (dup.GetFramePointerShape(size, (IntPtr)b, out _, out var si).Failure) return;
                var bgra = PointerOverlay.ToBgra((PointerShapeKind)si.Type, buf, (int)si.Width, (int)si.Height, (int)si.Pitch, out int w, out int h);
                Pointer.SetShape(bgra, w, h, new System.Drawing.Point(si.HotSpot.X, si.HotSpot.Y));
            }
        }
    }

    // ---------- ponteiro ----------
    public readonly PointerOverlay Pointer = new();
    /// <summary>Posição do ponteiro no Windows; quem chama atualiza a cada quadro.</summary>
    public System.Drawing.Point CursorPos;
    ID3D11Texture2D? _ptrTex;
    ID3D11ShaderResourceView? _ptrSrv;
    int _ptrVersion, _ptrW, _ptrH;
    ID3D11BlendState? _alpha;

    void UpdatePointerTexture()
    {
        if (!Pointer.TryTakeShape(ref _ptrVersion, out var bgra, out int w, out int h, out _)) return;
        _ptrSrv?.Dispose(); _ptrTex?.Dispose();
        _ptrTex = _dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1,
            BindFlags.ShaderResource, ResourceUsage.Default));
        _ctx.UpdateSubresource(bgra, _ptrTex, 0, (uint)(w * 4), 0);
        _ptrSrv = _dev.CreateShaderResourceView(_ptrTex);
        _ptrW = w; _ptrH = h;
    }

    void DrawPointer(Matrix4x4 view, Matrix4x4 proj, float t)
    {
        UpdatePointerTexture();
        if (_ptrSrv == null) return;
        var p = Panels.FirstOrDefault(x => x.Mode == 0 && x.Desktop.Contains(CursorPos));
        if (p == null) return;
        var hs = Pointer.Hotspot;
        float hM = p.WidthM * p.H / p.W;
        float u0 = (CursorPos.X - hs.X - p.Desktop.Left) / (float)p.Desktop.Width;
        float v0 = (CursorPos.Y - hs.Y - p.Desktop.Top) / (float)p.Desktop.Height;
        float sw = _ptrW / (float)p.Desktop.Width, sh = _ptrH / (float)p.Desktop.Height;
        // ponteiro deitado na tela (plana ou curva), 2 mm à frente dela
        float u = u0 + sw / 2 - 0.5f;
        var pt = p.Curve.WidthM > 0 ? p.Curve.Point(u) : new Vector3(u * p.WidthM, 0, DistanceM);
        float ang = p.Curve.AngleAt(u);
        var world = Matrix4x4.CreateScale(sw * p.WidthM, sh * hM, 1)
                    * Matrix4x4.CreateRotationY(ang)
                    * Matrix4x4.CreateTranslation(pt.X - MathF.Sin(ang) * 0.002f, (0.5f - v0 - sh / 2) * hM, pt.Z - MathF.Cos(ang) * 0.002f)
                    * ScreenArc.Place(p.YawDeg, p.PitchDeg);
        _alpha ??= _dev.CreateBlendState(BlendDescription.NonPremultiplied);
        _ctx.OMSetBlendState(_alpha);
        var c = new Consts { Wvp = world * view * proj, Mode = 2, Time = t };
        _ctx.UpdateSubresource(in c, _cb);
        _ctx.PSSetShaderResource(0, _ptrSrv);
        _ctx.Draw(6 * Strips, 0);
        _ctx.OMSetBlendState(null);
    }

    void UpdateCapture(Panel p)
    {
        if (!p.Dirty || p.RenMutex == null) return;
        p.Dirty = false;
        p.RenMutex.AcquireSync(0, -1);
        _ctx.CopyResource(p.Tex!, p.RenShared!);
        p.RenMutex.ReleaseSync(0);
    }

    Matrix4x4 Projection()
    {
        float zn = 0.05f, zf = 100f;
        float xs = 1f / MathF.Tan(HFovDeg * MathF.PI / 360f);
        float ys = 1f / MathF.Tan(VFovDeg * MathF.PI / 360f);
        return new Matrix4x4(xs, 0, 0, 0, 0, ys, 0, 0, 0, 0, zf / (zf - zn), 1, 0, 0, -zn * zf / (zf - zn), 0);
    }

    public void Render(Matrix4x4 headRotation)
    {
        foreach (var p in Panels) UpdateCapture(p);

        Matrix4x4.Invert(headRotation, out var view); // rotação pura: inversa = transposta
        float t = (float)_clock.Elapsed.TotalSeconds;
        DrawScene(_rtv, _w, _h, view, Projection(), t);
        if (Interlocked.Exchange(ref _snapPath, null) is { } snap)
        {
            using (var back = _swap.GetBuffer<ID3D11Texture2D>(0)) SaveTexture(back, snap.Replace(".png", L.T("-visao.png", "-view.png")));
            SaveOverview(snap.Replace(".png", L.T("-telas.png", "-screens.png")), t);
        }
        var hr = _swap.Present(1, PresentFlags.None);
        if (hr.Failure) throw new InvalidOperationException(L.T($"A placa de vídeo recusou o quadro (0x{hr.Code:X8}).", $"The graphics card rejected the frame (0x{hr.Code:X8})."));
        Presented++;
    }

    void DrawScene(ID3D11RenderTargetView rtv, int w, int h, Matrix4x4 view, Matrix4x4 proj, float t)
    {
        _ctx.OMSetRenderTargets(rtv);
        _ctx.ClearRenderTargetView(rtv, new Color4(0, 0, 0, 1)); // preto = transparente no óculos
        _ctx.RSSetViewport(new Viewport(0, 0, w, h));
        _ctx.RSSetState(_rs);
        _ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _ctx.IASetInputLayout(_layout);
        _ctx.IASetVertexBuffer(0, _vb, 20);
        _ctx.VSSetShader(_vs);
        _ctx.PSSetShader(_ps);
        _ctx.VSSetConstantBuffer(0, _cb);
        _ctx.PSSetConstantBuffer(0, _cb);
        _ctx.PSSetSampler(0, _smp);

        foreach (var p in Panels)
        {
            float hM = p.WidthM * p.H / p.W;
            Consts c;
            if (p.Curve.Bent)
            {
                var rot = ScreenArc.Place(p.YawDeg, p.PitchDeg);
                c = new Consts
                {
                    Wvp = rot * view * proj, Mode = p.Mode, Time = t, Bend = 1, HalfArc = p.Curve.HalfArcRad,
                    Geo = new Vector4(p.WidthM, hM, p.Curve.DistanceM, p.Curve.RadiusM),
                };
            }
            else
            {
                var world = ScreenArc.PanelWorld(p.WidthM, hM, DistanceM, p.YawDeg, p.PitchDeg);
                c = new Consts { Wvp = world * view * proj, Mode = p.Mode, Time = t };
            }
            _ctx.UpdateSubresource(in c, _cb);
            if (p.Mode == 0 && p.Srv != null) _ctx.PSSetShaderResource(0, p.Srv);
            _ctx.Draw(6 * Strips, 0);
        }
        DrawPointer(view, proj, t);
    }

    /// <summary>Foto de todas as telas vistas do centro, de frente para o conjunto (não depende de para onde a cabeça olha).</summary>
    void SaveOverview(string path, float t)
    {
        try
        {
            if (Panels.Count == 0) return;
            float minYaw = Panels.Min(p => p.YawDeg - p.Curve.HalfArcDeg()), maxYaw = Panels.Max(p => p.YawDeg + p.Curve.HalfArcDeg());
            float hfov = MathF.Min(150f, maxYaw - minYaw + 16f);
            float midYaw = (minYaw + maxYaw) / 2f, pitch = Panels[0].PitchDeg;
            const int W = 3200, H = 1200;
            float xs = 1f / MathF.Tan(hfov * MathF.PI / 360f), ys = xs * W / H;
            float zn = 0.05f, zf = 100f;
            var proj = new Matrix4x4(xs, 0, 0, 0, 0, ys, 0, 0, 0, 0, zf / (zf - zn), 1, 0, 0, -zn * zf / (zf - zn), 0);
            Matrix4x4.Invert(ScreenArc.Place(midYaw, pitch), out var view);
            using var tex = _dev.CreateTexture2D(new Texture2DDescription
            {
                Width = W, Height = H, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget,
            });
            using var rtv = _dev.CreateRenderTargetView(tex);
            DrawScene(rtv, W, H, view, proj, t);
            SaveTexture(tex, path);
        }
        catch (Exception ex) { SnapshotSaved?.Invoke(path, ex); }
    }

    public void Dispose()
    {
        _capRunning = false;
        _capThread?.Join(1000);
        foreach (var p in Panels)
        {
            p.Srv?.Dispose(); p.Tex?.Dispose(); p.RenMutex?.Dispose(); p.RenShared?.Dispose();
            p.CapMutex?.Dispose(); p.CapShared?.Dispose(); p.Dup?.Dispose(); p.Output?.Dispose();
        }
        _capCtx?.Dispose(); _capDev?.Dispose();
        _rtv.Dispose(); _swap.Dispose(); _vs.Dispose(); _ps.Dispose(); _layout.Dispose();
        _vb.Dispose(); _cb.Dispose(); _smp.Dispose(); _rs.Dispose(); _ctx.Dispose(); _dev.Dispose();
    }
}
