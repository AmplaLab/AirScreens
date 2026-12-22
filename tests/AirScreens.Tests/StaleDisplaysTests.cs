using AirScreens;

namespace AirScreens.Tests;

public class StaleDisplaysTests
{
    [Fact]
    public void EsperaAsTelasVelhasSumirem()
    {
        var counts = new Queue<int>(new[] { 3, 3, 1, 0 });
        int slept = 0;
        int left = StaleDisplays.WaitGone(() => counts.Dequeue(), ms => slept += ms, timeoutMs: 15_000, stepMs: 500);
        Assert.Equal(0, left);
        Assert.Equal(1500, slept);
    }

    [Fact]
    public void DesisteNoTempoLimite()
    {
        int slept = 0;
        int left = StaleDisplays.WaitGone(() => 2, ms => slept += ms, timeoutMs: 2000, stepMs: 500);
        Assert.Equal(2, left);
        Assert.Equal(2000, slept);
    }

    [Fact]
    public void ContaSoAsDaParsec() => Assert.Equal(2, StaleDisplays.CountParsec(new[]
    {
        @"DISPLAY\PSCCDD0\1&28A6823A&0&UID256", @"DISPLAY\AUOB49B\5&4D863A5&0&UID512", @"display\psccdd0\1&28A6823A&0&UID257",
    }));
}
