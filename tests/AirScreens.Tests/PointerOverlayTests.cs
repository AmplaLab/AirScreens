using AirScreens;

namespace AirScreens.Tests;

public class PointerOverlayTests
{
    [Fact]
    public void Monocromatico_AndXorViramCores()
    {
        // 8x2 pixels: máscara AND (2 linhas) e depois XOR (2 linhas), 1 byte por linha
        byte[] shape = { 0b0011_0000, 0b1111_1111, 0b0101_0000, 0b0000_0000 };
        var bgra = PointerOverlay.ToBgra(PointerShapeKind.Monochrome, shape, 8, 4, 1, out int w, out int h);
        Assert.Equal((8, 2), (w, h));
        uint Px(int x, int y) => BitConverter.ToUInt32(bgra, (y * 8 + x) * 4);
        Assert.Equal(0xFF000000u, Px(0, 0)); // AND 0, XOR 0 → preto
        Assert.Equal(0xFFFFFFFFu, Px(1, 0)); // AND 0, XOR 1 → branco
        Assert.Equal(0x00000000u, Px(2, 0)); // AND 1, XOR 0 → transparente
        Assert.Equal(0xFF000000u, Px(3, 0)); // AND 1, XOR 1 → inverte: preto
        Assert.Equal(0x00000000u, Px(0, 1)); // linha toda com AND 1, XOR 0
    }

    [Fact]
    public void ColoridoMascarado_AlfaFFViraTransparenteSePreto()
    {
        byte[] shape = { 10, 20, 30, 0x00, 0, 0, 0, 0xFF };
        var bgra = PointerOverlay.ToBgra(PointerShapeKind.MaskedColor, shape, 2, 1, 8, out _, out _);
        Assert.Equal(new byte[] { 10, 20, 30, 0xFF, 0, 0, 0, 0 }, bgra);
    }
}
