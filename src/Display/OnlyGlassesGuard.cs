// Proteção do modo "só o óculos": se o óculos cai logo depois de apagarmos as outras telas, duas vezes seguidas,
// apagar as telas está derrubando o óculos neste computador. Para de apagar (o resto continua funcionando).
namespace AirScreens;

public sealed class OnlyGlassesGuard
{
    const long Quick = 15_000; // ms: queda "logo depois"
    long _offAt = -1;
    int _quickLosses;

    public bool GaveUp { get; private set; }

    /// <summary>Tempo para o Windows acabar de rearrumar as telas depois de apagarmos as outras.</summary>
    public const int SettleMs = 5_000;

    public void TurnedOff(long nowMs) => _offAt = nowMs;

    /// <summary>
    /// A tela do óculos sumiu logo depois de apagarmos as outras, mas o sensor continua no USB: pode ser só o Windows
    /// rearrumando as telas (visto no ROG Ally em 22/12/2026). Verdadeiro = esperar antes de tratar como queda.
    /// </summary>
    public bool Settling(long nowMs, bool sensorOnUsb) => sensorOnUsb && _offAt >= 0 && nowMs - _offAt < SettleMs;

    /// <summary>O óculos saiu. Devolve falso quando é hora de desistir de apagar as telas.</summary>
    public bool Lost(long nowMs)
    {
        if (_offAt < 0) return !GaveUp;
        bool quick = nowMs - _offAt < Quick;
        _offAt = -1;
        _quickLosses = quick ? _quickLosses + 1 : 0;
        if (_quickLosses >= 2) GaveUp = true;
        return !GaveUp;
    }

    public void Reset() { GaveUp = false; _quickLosses = 0; _offAt = -1; }
}
