// Tenta de novo o que o Windows recusa enquanto ainda está arrumando as telas (óculos recém-ligado).
namespace AirScreens;

public static class Retry
{
    /// <summary>Chama attempt(0), attempt(1)... até dar certo ou acabarem as tentativas; espera entre uma e outra.</summary>
    public static bool Until(Func<int, bool> attempt, Action<int> sleep, int tries, int stepMs)
    {
        for (int i = 0; i < tries; i++)
        {
            if (i > 0) sleep(stepMs);
            if (attempt(i)) return true;
        }
        return false;
    }
}
