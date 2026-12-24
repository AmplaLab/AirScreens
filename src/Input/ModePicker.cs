// Troca de modo pelo controle: cada toque anda um modo, e a troca (uns 15 s) só acontece quando o usuário para de apertar.
namespace AirScreens;

public sealed class ModePicker
{
    public const long PauseMs = 1_200;
    static readonly ScreenMode[] Order = { ScreenMode.Uma, ScreenMode.Duas, ScreenMode.Tres, ScreenMode.Larga };
    ScreenMode? _pending;
    long _at;

    /// <summary>Anda um modo para frente (+1) ou para trás (-1), a partir do já escolhido ou do atual.</summary>
    public ScreenMode Press(int step, ScreenMode current, long nowMs)
    {
        int i = Array.IndexOf(Order, _pending ?? current);
        _pending = Order[(i + step + Order.Length) % Order.Length];
        _at = nowMs;
        return _pending.Value;
    }

    /// <summary>Modo a aplicar agora, uma vez só; nulo enquanto não há escolha ou a pausa não acabou.</summary>
    public ScreenMode? Due(long nowMs)
    {
        if (_pending == null || nowMs - _at < PauseMs) return null;
        var m = _pending;
        _pending = null;
        return m;
    }
}