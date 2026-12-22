// Filtro passa-baixa de 2ª ordem (Butterworth, fórmulas do "Audio EQ Cookbook") nos três eixos do giroscópio.
// O som dos alto-falantes nas hastes do Air 2 vibra o sensor (dezenas a centenas de Hz); a cabeça gira bem abaixo disso.
using System.Numerics;

namespace AirScreens;

public sealed class LowPass
{
    readonly float _cutHz;
    float _fs, _b0, _b1, _b2, _a1, _a2;
    Vector3 _x1, _x2, _y1, _y2;
    bool _primed;

    public LowPass(float cutHz) { _cutHz = cutHz; }

    public Vector3 Step(Vector3 x, float dt)
    {
        float fs = dt > 0 ? 1f / dt : 1000f;
        if (MathF.Abs(fs - _fs) > _fs * 0.2f) Design(fs); // taxa do sensor mudou muito: recalcula
        if (!_primed) { _x1 = _x2 = _y1 = _y2 = x; _primed = true; }
        var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
        _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
        return y;
    }

    public void Reset() => _primed = false;

    void Design(float fs)
    {
        _fs = fs;
        float f = MathF.Min(_cutHz, fs * 0.45f);
        float w = 2f * MathF.PI * f / fs, c = MathF.Cos(w), alpha = MathF.Sin(w) / (2f * 0.70710678f);
        float a0 = 1f + alpha;
        _b0 = (1f - c) / 2f / a0; _b1 = (1f - c) / a0; _b2 = _b0;
        _a1 = -2f * c / a0; _a2 = (1f - alpha) / a0;
    }
}
