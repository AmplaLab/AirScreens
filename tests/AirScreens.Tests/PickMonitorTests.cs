using AirScreens;

namespace AirScreens.Tests;

public class PickMonitorTests
{
    [Fact] // tela do Ally apagada: a saída do óculos pode listar também o monitor desligado, e antes dele
    public void DoisNaMesmaSaida_ValeOAtivo() =>
        Assert.Equal("MRG3134", Displays.PickMonitor(new[] { ("BOE0C33", false), ("MRG3134", true) }));

    [Fact] public void NenhumAtivo_ValeOPrimeiro() => Assert.Equal("BOE0C33", Displays.PickMonitor(new[] { ("BOE0C33", false), ("MRG3134", false) }));
    [Fact] public void SemMonitor_Nulo() => Assert.Null(Displays.PickMonitor(Array.Empty<(string, bool)>()));
}