// Proteção do modo "só o óculos": se o óculos cai logo depois de apagarmos as outras telas, duas vezes seguidas,
// apagar as telas está derrubando o óculos neste computador. Para de apagar (o resto continua funcionando).
namespace AirScreens;

public sealed class OnlyGlassesGuard
{
    const long Quick = 15_000; // ms: queda "logo depois"
    long _offAt = -1;
    int _quickLosses;

    public bool GaveUp { get; private set; }

    public void TurnedOff(long nowMs) => _offAt = nowMs;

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
