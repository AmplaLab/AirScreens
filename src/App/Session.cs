// Vida do programa: cria as telas quando o óculos aparece, espera 2 minutos quando ele sai do rosto, depois remove.
namespace AirScreens;

public enum SessionState { Esperando, Ativo, Ausente, Removido }

public sealed class Session
{
    readonly Func<DateTime> _now;
    readonly TimeSpan _grace;
    DateTime _leftAt;

    public SessionState State { get; private set; } = SessionState.Esperando;

    public event Action? CreateScreens, RemoveScreens, StartRendering, StopRendering;

    public Session(Func<DateTime> now, TimeSpan grace) { _now = now; _grace = grace; }

    public void GlassesPresent(bool present)
    {
        switch (State, present)
        {
            case (SessionState.Esperando or SessionState.Removido, true):
                CreateScreens?.Invoke();
                State = SessionState.Ativo;
                StartRendering?.Invoke();
                if (State == SessionState.Ativo) _leftAt = default;
                break;
            case (SessionState.Ausente, true):
                State = SessionState.Ativo;
                StartRendering?.Invoke(); // se falhar, RenderingFailed volta para Ausente
                if (State == SessionState.Ativo) _leftAt = default;
                break;
            case (SessionState.Ativo, false):
                StopRendering?.Invoke();
                _leftAt = _now();
                State = SessionState.Ausente;
                break;
        }
    }

    /// <summary>
    /// O desenho não conseguiu começar (sensor lento, captura recusada logo depois de o óculos voltar): volta para
    /// Ausente sem perder as telas e tenta de novo no próximo aviso. O prazo de 2 minutos continua contando da saída
    /// original; se o óculos ainda não tinha saído, conta de agora.
    /// </summary>
    public void RenderingFailed()
    {
        if (State != SessionState.Ativo) return;
        if (_leftAt == default) _leftAt = _now();
        State = SessionState.Ausente;
    }

    /// <summary>
    /// As telas virtuais sumiram por fora (o Windows dormiu, o driver as tirou) e quem chama já desfez o resto:
    /// volta a "removido", e o próximo aviso de óculos presente cria tudo de novo.
    /// </summary>
    public void ScreensLost()
    {
        if (State is SessionState.Ativo or SessionState.Ausente) State = SessionState.Removido;
    }

    public void Tick()
    {
        if (State == SessionState.Ausente && _now() - _leftAt >= _grace)
        {
            RemoveScreens?.Invoke();
            State = SessionState.Removido;
        }
    }
}
