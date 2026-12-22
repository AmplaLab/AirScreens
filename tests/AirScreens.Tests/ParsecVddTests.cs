using AirScreens;

namespace AirScreens.Tests;

public class ParsecVddTests
{
    [Fact]
    public void RemoveBuffer_IndiceBigEndian()
    {
        Assert.Equal(new byte[] { 0x00, 0x01 }, ParsecVdd.RemoveBuffer(1));
        Assert.Equal(new byte[] { 0x01, 0x02 }, ParsecVdd.RemoveBuffer(0x0102));
    }

    [Fact]
    public void RenderAdapterBuffer_LuidNosBytes1a8()
    {
        var b = ParsecVdd.RenderAdapterBuffer(0x1122334455667788);
        Assert.Equal(9, b.Length);
        Assert.Equal(0, b[0]);
        Assert.Equal(0x1122334455667788, BitConverter.ToInt64(b, 1));
    }
}
