// Leitura do sensor de movimento (IMU) do XREAL Air / Air 2 pelo USB (HID).
// Protocolo tirado do driver aberto xrealAirLinuxDriver (thejackimonster, licença MIT):
// interface 3 do dispositivo 3318:0428, comando 0x19 liga/desliga o fluxo, pacotes de 64 bytes a ~1000 Hz.
using System.Numerics;
using HidSharp;

namespace AirScreens;

public sealed class AirImu : IDisposable
{
    public const int VendorId = 0x3318;
    static readonly int[] ProductIds = { 0x0424, 0x0428, 0x0432 }; // Air, Air 2, Air 2 Pro

    HidStream? _stream;
    Thread? _thread;
    volatile bool _running;
    readonly int _inLen, _outLen;
    readonly HidDevice _dev;

    public string Name { get; }
    /// <summary>Chamado a cada amostra: giroscópio em rad/s e acelerômetro em g, já no referencial
    /// (X direita, Y cima, Z frente), e o intervalo em segundos.</summary>
    public event Action<Vector3, Vector3, float>? Sample;

    public long Samples;
    public long BadPackets, OtherPackets, Timeouts, Restarts;
    public volatile string LastEvent = "";
    readonly object _writeLock = new();

    AirImu(HidDevice dev)
    {
        _dev = dev;
        Name = $"{dev.GetProductName()} (0x{dev.ProductID:X4})";
        _inLen = dev.GetMaxInputReportLength();
        _outLen = dev.GetMaxOutputReportLength();
    }

    public static AirImu? Find(out string info)
    {
        var all = DeviceList.Local.GetHidDevices(VendorId).ToList();
        var lines = all.Select(d => $"  {d.ProductID:X4} in={d.GetMaxInputReportLength()} out={d.GetMaxOutputReportLength()} {d.DevicePath}");
        info = "Dispositivos XREAL HID:\n" + string.Join("\n", lines);
        var dev = all.FirstOrDefault(d => ProductIds.Contains(d.ProductID)
                                          && d.DevicePath.Contains("mi_03", StringComparison.OrdinalIgnoreCase));
        return dev == null ? null : new AirImu(dev);
    }

    public void Start()
    {
        if (!_dev.TryOpen(out _stream)) throw new InvalidOperationException(L.T("Não abriu a interface do sensor do óculos.", "Could not open the glasses sensor interface."));
        _stream.ReadTimeout = 500;
        _stream.WriteTimeout = 500;
        SendCommand(0x19, 0x00);   // para o fluxo (pode já estar ligado)
        Drain(200);
        SendCommand(0x19, 0x01);   // liga o fluxo
        _running = true;
        _thread = new Thread(ReadLoop) { IsBackground = true, Name = "AirImu", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    void Drain(int ms)
    {
        var buf = new byte[_inLen];
        var end = Environment.TickCount64 + ms;
        _stream!.ReadTimeout = 50;
        while (Environment.TickCount64 < end)
        {
            try { _stream.Read(buf, 0, buf.Length); } catch (TimeoutException) { }
        }
        _stream.ReadTimeout = 500;
    }

    void SendCommand(byte msgId, byte arg)
    {
        var pkt = AirProtocol.ImuCommand(msgId, new[] { arg });
        var report = new byte[Math.Max(_outLen, pkt.Length + 1)];
        report[0] = 0; // report id
        Array.Copy(pkt, 0, report, 1, pkt.Length);
        lock (_writeLock) _stream!.Write(report, 0, report.Length);
    }

    ulong _lastTs;

    void ReadLoop()
    {
        var buf = new byte[_inLen];
        long lastData = Environment.TickCount64;
        while (_running)
        {
            // vigia: sensor mudo por meio segundo -> manda ligar de novo
            if (Environment.TickCount64 - lastData > 500)
            {
                Restarts++;
                LastEvent = $"sensor mudo, religando ({Restarts}x)";
                try { SendCommand(0x19, 0x01); } catch (Exception ex) { LastEvent = "religar falhou: " + ex.Message; }
                lastData = Environment.TickCount64;
            }
            int n;
            try { n = _stream!.Read(buf, 0, buf.Length); }
            catch (TimeoutException) { Timeouts++; continue; }
            catch (Exception ex) { if (!_running) break; LastEvent = "erro de leitura: " + ex.Message; Thread.Sleep(200); continue; }
            if (n < 65) { BadPackets++; continue; }
            var p = buf.AsSpan(1, 64); // pula o report id
            if (!AirProtocol.TryParseImu(p, out var smp))
            {
                OtherPackets++;
                LastEvent = $"pacote {p[0]:X2} {p[1]:X2} msg {p[7]:X2}";
                continue; // respostas de comando e pacote de início
            }
            lastData = Environment.TickCount64;

            float dt = _lastTs == 0 ? 0.001f : (float)((smp.TimestampNs - _lastTs) / 1e9);
            _lastTs = smp.TimestampNs;
            if (dt <= 0 || dt > 0.1f) dt = 0.001f;
            Samples++;
            Sample?.Invoke(smp.GyroRad, smp.AccelG, dt);
        }
    }

    public void Dispose()
    {
        _running = false;
        try { SendCommand(0x19, 0x00); } catch { }
        _thread?.Join(1000);
        _stream?.Dispose();
    }
}
