using System.Numerics;
using AirScreens;

namespace AirScreens.Tests;

public class AirProtocolTests
{
    [Fact]
    public void Crc32_ValorConhecido()
    {
        Assert.Equal(0xCBF43926u, AirProtocol.Crc32("123456789"u8));
    }

    [Fact]
    public void ImuCommand_LigaFluxo()
    {
        var p = AirProtocol.ImuCommand(0x19, new byte[] { 0x01 });
        Assert.Equal(9, p.Length);
        Assert.Equal(0xAA, p[0]);
        Assert.Equal(0x04, p[5]);
        Assert.Equal(0x00, p[6]);
        Assert.Equal(0x19, p[7]);
        Assert.Equal(0x01, p[8]);
        uint crc = AirProtocol.Crc32(p.AsSpan(5, 4));
        Assert.Equal(crc, BitConverter.ToUInt32(p, 1));
    }

    [Fact]
    public void McuCommand_Formato()
    {
        var p = AirProtocol.McuCommand(0x1A, ReadOnlySpan<byte>.Empty);
        Assert.Equal(22, p.Length);
        Assert.Equal(0xFD, p[0]);
        Assert.Equal(17, BitConverter.ToUInt16(p, 5));
        Assert.Equal(0x1A, BitConverter.ToUInt16(p, 15));
        Assert.Equal(AirProtocol.Crc32(p.AsSpan(5, 17)), BitConverter.ToUInt32(p, 1));
    }

    static byte[] ImuPacket(int ax, int ay, int az, int gx, int gy, int gz)
    {
        var p = new byte[64];
        p[0] = 0x01; p[1] = 0x02;
        BitConverter.GetBytes((short)1).CopyTo(p, 12);   // mult gyro
        BitConverter.GetBytes(1).CopyTo(p, 14);          // div gyro
        Put24(p, 18, gx); Put24(p, 21, gy); Put24(p, 24, gz);
        BitConverter.GetBytes((short)1).CopyTo(p, 27);   // mult acel
        BitConverter.GetBytes(1).CopyTo(p, 29);          // div acel
        Put24(p, 33, ax); Put24(p, 36, ay); Put24(p, 39, az);
        return p;
    }
    static void Put24(byte[] p, int o, int v) { p[o] = (byte)v; p[o + 1] = (byte)(v >> 8); p[o + 2] = (byte)(v >> 16); }

    [Fact]
    public void TryParseImu_RejeitaAssinatura()
    {
        var p = ImuPacket(0, 0, 1, 0, 0, 0);
        p[0] = 0xAA; p[1] = 0x53;
        Assert.False(AirProtocol.TryParseImu(p, out _));
    }

    [Fact]
    public void TryParseImu_EixosAir2()
    {
        Assert.True(AirProtocol.TryParseImu(ImuPacket(0, 0, 1, 0, 0, 0), out var s));
        Assert.Equal(new Vector3(0, 1, 0), s.AccelG);

        Assert.True(AirProtocol.TryParseImu(ImuPacket(0, 0, 1, 10, 0, 0), out var g));
        Assert.Equal(10f * MathF.PI / 180f, g.GyroRad.X, 5);
        Assert.Equal(0f, g.GyroRad.Y, 5);
        Assert.Equal(0f, g.GyroRad.Z, 5);
    }

    static byte[] McuPacket(ushort msgId, params (int off, byte val)[] data)
    {
        var p = new byte[64];
        p[0] = 0xFD;
        BitConverter.GetBytes(msgId).CopyTo(p, 15);
        foreach (var (off, val) in data) p[22 + off] = val;
        return p;
    }

    [Fact]
    public void ParseMcu_Botao()
    {
        var e = AirProtocol.ParseMcu(McuPacket(0x6C05, (0, 1), (4, 1), (8, 0)));
        Assert.Equal(new ButtonPressed(1, 1, 0), e);
    }

    [Fact]
    public void ParseMcu_Tela()
    {
        var e = AirProtocol.ParseMcu(McuPacket(0x6C04, (0, 0)));
        Assert.Equal(new ScreenToggled(false), e);
    }
}
