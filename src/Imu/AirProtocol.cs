// Protocolo USB do XREAL Air 2 (parte pura, sem acesso ao aparelho).
// Baseado no driver aberto xrealAirLinuxDriver (thejackimonster, licença MIT).
using System.Numerics;

namespace AirScreens;

/// <summary>Amostra do sensor já nos eixos do programa: X direita, Y cima, Z frente.</summary>
public readonly record struct ImuSample(ulong TimestampNs, Vector3 GyroRad, Vector3 AccelG);

public abstract record McuEvent;
public sealed record ScreenToggled(bool On) : McuEvent;
public sealed record ButtonPressed(byte Physical, byte Virtual, byte Value) : McuEvent;

public static class AirProtocol
{
    const int McuDataOffset = 22;

    static readonly uint[] Table = MakeTable();
    static uint[] MakeTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    public static uint Crc32(ReadOnlySpan<byte> data)
    {
        uint c = 0xFFFFFFFF;
        foreach (var b in data) c = (c >> 8) ^ Table[(c ^ b) & 0xFF];
        return ~c;
    }

    /// <summary>Comando da interface do sensor: 0xAA | crc | comprimento (3+n) | msgId | dados.</summary>
    public static byte[] ImuCommand(byte msgId, ReadOnlySpan<byte> data)
    {
        ushort len = (ushort)(3 + data.Length);
        var p = new byte[5 + len];
        p[0] = 0xAA;
        BitConverter.TryWriteBytes(p.AsSpan(5), len);
        p[7] = msgId;
        data.CopyTo(p.AsSpan(8));
        BitConverter.TryWriteBytes(p.AsSpan(1), Crc32(p.AsSpan(5, len)));
        return p;
    }

    /// <summary>Comando da interface de controle: 0xFD | crc | comprimento (17+n) | timestamp 0 | msgId | reservado | dados.</summary>
    public static byte[] McuCommand(ushort msgId, ReadOnlySpan<byte> data)
    {
        ushort len = (ushort)(17 + data.Length);
        var p = new byte[5 + len];
        p[0] = 0xFD;
        BitConverter.TryWriteBytes(p.AsSpan(5), len);
        BitConverter.TryWriteBytes(p.AsSpan(15), msgId);
        data.CopyTo(p.AsSpan(McuDataOffset));
        BitConverter.TryWriteBytes(p.AsSpan(1), Crc32(p.AsSpan(5, len)));
        return p;
    }

    /// <summary>Lê um pacote de 64 bytes do sensor (sem o report id). Falso se não for pacote de dados (01 02).</summary>
    public static bool TryParseImu(ReadOnlySpan<byte> p, out ImuSample s)
    {
        s = default;
        if (p.Length < 64 || p[0] != 0x01 || p[1] != 0x02) return false;

        ulong ts = BitConverter.ToUInt64(p.Slice(4, 8));
        float gm = BitConverter.ToInt16(p.Slice(12, 2)), gd = BitConverter.ToInt32(p.Slice(14, 4));
        float am = BitConverter.ToInt16(p.Slice(27, 2)), ad = BitConverter.ToInt32(p.Slice(29, 4));
        if (gd == 0 || ad == 0) return false;
        float gx = I24(p.Slice(18)) * gm / gd, gy = I24(p.Slice(21)) * gm / gd, gz = I24(p.Slice(24)) * gm / gd;
        float ax = I24(p.Slice(33)) * am / ad, ay = I24(p.Slice(36)) * am / ad, az = I24(p.Slice(39)) * am / ad;

        // Air 2 (medido no rosto em 22/12/2026): cima = +z, frente = -y, direita = -x.
        // A troca de eixos inverte a orientação (det = -1): a velocidade angular troca de sinal.
        var acc = new Vector3(-ax, az, -ay);
        var gyr = new Vector3(gx, -gz, gy) * (MathF.PI / 180f);
        s = new ImuSample(ts, gyr, acc);
        return true;
    }

    /// <summary>Lê um pacote de 64 bytes da interface de controle. Nulo se não for um evento conhecido.</summary>
    public static McuEvent? ParseMcu(ReadOnlySpan<byte> p)
    {
        if (p.Length < 64 || p[0] != 0xFD) return null;
        ushort msg = BitConverter.ToUInt16(p.Slice(15, 2));
        var d = p.Slice(McuDataOffset);
        return msg switch
        {
            0x6C04 => new ScreenToggled(d[0] != 0),
            0x6C05 => new ButtonPressed(d[0], d[4], d[8]),
            _ => null,
        };
    }

    static int I24(ReadOnlySpan<byte> b)
    {
        int v = b[0] | (b[1] << 8) | (b[2] << 16);
        if ((b[2] & 0x80) != 0) v |= unchecked((int)0xFF000000);
        return v;
    }
}
