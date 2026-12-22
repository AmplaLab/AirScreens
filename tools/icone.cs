#:property TargetFramework=net10.0-windows
#:property UseWindowsForms=true
#:property PublishAot=false
#:property PublishTrimmed=false
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Ícone do AirScreens: três telas em arco (a do meio maior, as dos lados giradas) num quadrado roxo arredondado.
static Bitmap Draw(int s)
{
    var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    float r = s * 0.22f;
    using (var bg = new GraphicsPath())
    {
        float w = s - 1;
        bg.AddArc(0, 0, 2 * r, 2 * r, 180, 90); bg.AddArc(w - 2 * r, 0, 2 * r, 2 * r, 270, 90);
        bg.AddArc(w - 2 * r, w - 2 * r, 2 * r, 2 * r, 0, 90); bg.AddArc(0, w - 2 * r, 2 * r, 2 * r, 90, 90); bg.CloseFigure();
        using var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, s), Color.FromArgb(0x6B, 0x62, 0xD6), Color.FromArgb(0x3C, 0x34, 0x9A));
        g.FillPath(br, bg);
    }
    // telas: centro reta, laterais como trapézios (giradas em direção a quem olha)
    float cx = s / 2f, cy = s * 0.47f;
    float cw = s * 0.36f, ch = s * 0.30f, gap = s * (s <= 20 ? 0.035f : 0.03f), sw = s * 0.19f;
    var white = Color.FromArgb(0xF4, 0xF3, 0xFF);
    using var fill = new SolidBrush(white);
    var mid = new RectangleF(cx - cw / 2, cy - ch / 2, cw, ch);
    g.FillRectangle(fill, mid);
    float inner = ch / 2, outer = ch / 2 * 1.28f;
    float lx1 = mid.Left - gap, lx0 = lx1 - sw;
    g.FillPolygon(fill, new[] { new PointF(lx0, cy - outer), new PointF(lx1, cy - inner), new PointF(lx1, cy + inner), new PointF(lx0, cy + outer) });
    float rx0 = mid.Right + gap, rx1 = rx0 + sw;
    g.FillPolygon(fill, new[] { new PointF(rx0, cy - inner), new PointF(rx1, cy - outer), new PointF(rx1, cy + outer), new PointF(rx0, cy + inner) });
    // arco embaixo (a cabeça no centro do arco), só nos tamanhos maiores
    if (s >= 24)
    {
        using var pen = new Pen(Color.FromArgb(200, white), MathF.Max(1.2f, s * 0.045f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float aw = s * 0.62f, ah = s * 0.30f;
        g.DrawArc(pen, cx - aw / 2, s * 0.56f, aw, ah, 25, 130);
    }
    return bmp;
}

var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
var pngs = sizes.Select(z => { using var b = Draw(z); using var ms = new MemoryStream(); b.Save(ms, ImageFormat.Png); return ms.ToArray(); }).ToList();
using (var f = new BinaryWriter(File.Create(args[0])))
{
    f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
    int off = 6 + 16 * sizes.Length;
    for (int i = 0; i < sizes.Length; i++)
    {
        f.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); f.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32);
        f.Write(pngs[i].Length); f.Write(off); off += pngs[i].Length;
    }
    foreach (var p in pngs) f.Write(p);
}
// prévia: todos os tamanhos lado a lado, em fundo claro e escuro
using var prev = new Bitmap(760, 300);
using (var g = Graphics.FromImage(prev))
{
    g.Clear(Color.FromArgb(0xF3, 0xF3, 0xF3)); g.FillRectangle(new SolidBrush(Color.FromArgb(0x20, 0x20, 0x20)), 0, 150, 760, 150);
    g.InterpolationMode = InterpolationMode.NearestNeighbor;
    int x = 10;
    foreach (var z in new[] { 16, 20, 24, 32, 48, 128 })
    {
        using var b = Draw(z);
        g.DrawImage(b, x, 10); g.DrawImage(b, x, 160);
        x += z + 30;
    }
    using var big = Draw(16); g.DrawImage(big, 560, 10, 96, 96);
}
prev.Save(args[1], ImageFormat.Png);
Console.WriteLine("ok");
