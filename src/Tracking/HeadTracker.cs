// Orientação da cabeça a partir do giroscópio + acelerômetro (filtro de Mahony, sem magnetômetro).
// Referencial: X direita, Y cima, Z frente. Só giro (3DoF): o Air 2 não sabe a posição.
using System.Numerics;

namespace AirScreens;

public sealed class HeadTracker
{
    readonly object _lock = new();
    Quaternion _q = Quaternion.Identity;     // corpo -> mundo
    Quaternion _ref = Quaternion.Identity;   // "frente" escolhida no recentro
    bool _initialized;

    // viés do giroscópio: calibração por janelas de 0,5 s com pouco tremor (3 seguidas e parecidas = 1,5 s)
    Vector3 _bias;
    public bool Calibrating { get; private set; } = true;
    readonly List<Vector3> _calMeans = new();
    float _calT;
    static readonly float CalStd = 1.2f * MathF.PI / 180f, CalAgree = 0.5f * MathF.PI / 180f;
    static readonly float CalMaxBias = 3f * MathF.PI / 180f; // o sensor do Air 2 erra bem menos que isso: acima é a cabeça girando
    const float CalGiveUpSeconds = 10f;
    // viés lento (o giroscópio muda com a temperatura): média por janela de ~0,5 s com a cabeça quase parada
    Vector3 _winSum, _winSq; float _winT; int _winN; bool _winOk = true;
    const float WinSeconds = 0.5f, BiasTau = 10f;
    static readonly float MaxStd = 2f * MathF.PI / 180f, MaxOff = 1f * MathF.PI / 180f;
    public Vector3 Bias => _bias;
    /// <summary>Viés guardado da última vez: vale desde o começo, até a calibração achar um melhor.</summary>
    public void StartBias(Vector3 b) { lock (_lock) _bias = b; }

    public float Kp = 1.0f;          // correção do acelerômetro (inclinação)
    public bool FlipYaw, FlipPitch, FlipRoll;
    public float PredictSeconds = 0.012f; // previsão para compensar o atraso até a imagem
    Vector3 _lastGyro;
    // vibração do som nas hastes: corta acima de 35 Hz no giro e acima de 15 Hz na velocidade usada para prever
    readonly LowPass _gyroLp = new(35f), _predLp = new(15f);

    public Vector3 LastAccel, LastGyro;
    public float SampleRateHz;
    long _rateCount; long _rateT0 = Environment.TickCount64;

    public void OnSample(Vector3 gyro, Vector3 acc, float dt)
    {
        LastAccel = acc; LastGyro = gyro;
        _rateCount++;
        var now = Environment.TickCount64;
        if (now - _rateT0 >= 1000) { SampleRateHz = _rateCount * 1000f / (now - _rateT0); _rateCount = 0; _rateT0 = now; }

        if (!_initialized && acc.LengthSquared() > 0.25f)
        {
            lock (_lock) { _q = FromUp(Vector3.Normalize(acc)); _initialized = true; }
        }

        var w = _gyroLp.Step(gyro - _bias, dt); // durante a calibração segue com o viés que já tinha
        var wPred = _predLp.Step(w, dt);

        // viés lento: a cabeça no rosto treme, então olha a janela inteira (média e espalhamento), não amostra a amostra
        _winSum += gyro; _winSq += gyro * gyro; _winN++; _winT += dt;
        if (MathF.Abs(acc.Length() - 1f) > 0.05f) _winOk = false;
        if (_winT >= WinSeconds - 1e-4f)
        {
            var m = _winSum / _winN;
            var v = _winSq / _winN - m * m;
            float k = _winT / BiasTau;
            // eixo por eixo: um eixo com viés muito errado não trava a correção do giro
            if (Calibrating) Calibrate(m, v, _winOk);
            else if (_winOk)
                _bias = new Vector3(Adapt(_bias.X, m.X, v.X, k), Adapt(_bias.Y, m.Y, v.Y, k), Adapt(_bias.Z, m.Z, v.Z, k));
            _winSum = _winSq = default; _winN = 0; _winT = 0; _winOk = true;
        }

        lock (_lock)
        {
            // Mahony: direção "cima" estimada no corpo x medida pelo acelerômetro
            float an = acc.Length();
            if (an > 0.8f && an < 1.2f)
            {
                var a = acc / an;
                var v = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(_q)); // cima do mundo visto do corpo
                var e = Vector3.Cross(a, v);
                w += Kp * e;
            }
            var dq = new Quaternion(w * (0.5f * dt), 0);
            _q = Quaternion.Normalize(_q + _q * dq);
            _lastGyro = wPred;
        }
    }

    void Calibrate(Vector3 mean, Vector3 var, bool accOk)
    {
        _calT += _winT;
        float std = MathF.Sqrt(MathF.Max(0f, MathF.Max(var.X, MathF.Max(var.Y, var.Z))));
        bool still = accOk && std < CalStd && MaxAbs(mean) < CalMaxBias;
        bool good = still && (_calMeans.Count == 0 || MaxAbs(mean - _calMeans[0]) < CalAgree);
        if (good) _calMeans.Add(mean); else { _calMeans.Clear(); if (still) _calMeans.Add(mean); }
        if (_calMeans.Count >= 3) Finish(_calMeans.Aggregate(Vector3.Zero, (a, b) => a + b) / _calMeans.Count);
        else if (_calT >= CalGiveUpSeconds) Finish(_bias); // nunca ficou parado: fica com o viés guardado e a correção lenta acerta
    }

    void Finish(Vector3 bias)
    {
        _bias = bias;
        Calibrating = false;
        Recenter();
    }

    static float MaxAbs(Vector3 v) => MathF.Max(MathF.Abs(v.X), MathF.Max(MathF.Abs(v.Y), MathF.Abs(v.Z)));

    static float Adapt(float b, float mean, float var, float k) =>
        MathF.Sqrt(MathF.Max(0f, var)) < MaxStd && MathF.Abs(mean - b) < MaxOff ? b + (mean - b) * k : b;

    static Quaternion FromUp(Vector3 upInBody)
    {
        // rotação que leva o "cima" medido no corpo para o Y do mundo
        var axis = Vector3.Cross(upInBody, Vector3.UnitY);
        float s = axis.Length();
        float c = Vector3.Dot(upInBody, Vector3.UnitY);
        if (s < 1e-6f) return c > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
        return Quaternion.CreateFromAxisAngle(axis / s, MathF.Atan2(s, c));
    }

    /// <summary>Recomeça a calibração do giroscópio (óculos voltou ao rosto: o viés pode ter mudado com a temperatura).</summary>
    public void ResetCalibration()
    {
        lock (_lock)
        {
            _initialized = false; _winSum = _winSq = default; _winN = 0; _winT = 0; _winOk = true;
            _calMeans.Clear(); _calT = 0; Calibrating = true;
            _gyroLp.Reset(); _predLp.Reset();
        }
    }

    /// <summary>Faz a direção atual da cabeça (para os lados e para cima/baixo; de lado só se deitado) virar "frente".</summary>
    public void Recenter()
    {
        lock (_lock)
        {
            var (yaw, pitch, roll) = Ypr(_q);
            if (MathF.Abs(roll) < 30f * MathF.PI / 180f) roll = 0f; // cabeça um pouco torta sentado: não entorta as telas
            _ref = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
        }
    }

    /// <summary>Matriz de rotação da cabeça (corpo -> mundo), com previsão e inversões de eixo.</summary>
    public Matrix4x4 HeadRotation()
    {
        Quaternion q; Vector3 w;
        lock (_lock) { q = _q; w = _lastGyro; }
        // previsão: integra a velocidade atual pelo tempo de atraso estimado
        if (PredictSeconds > 0 && w.LengthSquared() > 1e-8f)
        {
            float ang = w.Length() * PredictSeconds;
            q = Quaternion.Normalize(q * Quaternion.CreateFromAxisAngle(Vector3.Normalize(w), ang));
        }
        var rel = Quaternion.Conjugate(_ref) * q;
        var (yaw, pitch, roll) = Ypr(rel);
        if (FlipYaw) yaw = -yaw;
        if (FlipPitch) pitch = -pitch;
        if (FlipRoll) roll = -roll;
        return Matrix4x4.CreateFromYawPitchRoll(yaw, pitch, roll);
    }

    public (float yaw, float pitch, float roll) AnglesDeg()
    {
        Quaternion q; lock (_lock) q = Quaternion.Conjugate(_ref) * _q;
        var (y, p, r) = Ypr(q);
        const float k = 180f / MathF.PI;
        return (y * k, p * k, r * k);
    }

    // Decomposição compatível com Matrix4x4.CreateFromYawPitchRoll (vetores-linha do System.Numerics)
    static (float yaw, float pitch, float roll) Ypr(Quaternion q)
    {
        var m = Matrix4x4.CreateFromQuaternion(q);
        var f = new Vector3(m.M31, m.M32, m.M33); // frente do corpo no mundo
        float yaw = MathF.Atan2(f.X, f.Z);
        float pitch = -MathF.Asin(Math.Clamp(f.Y, -1f, 1f));
        float roll = MathF.Atan2(m.M12, m.M22);   // componente Y da direita / da cima
        return (yaw, pitch, roll);
    }
}
