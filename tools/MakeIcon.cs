using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class MakeIcon
{
    static readonly Color Navy = Color.FromArgb(0x14, 0x23, 0x45);
    static readonly Color NavyLight = Color.FromArgb(0x23, 0x45, 0x82);
    static readonly Color Paper = Color.White;
    static readonly Color Fold = Color.FromArgb(0xC5, 0xD3, 0xEA);
    static readonly Color Ink = Color.FromArgb(0x23, 0x45, 0x82);
    static readonly Color Amber = Color.FromArgb(0xFF, 0xB8, 0x1C);

    static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Bitmap Draw(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            bool tiny = s <= 24, small = s <= 48;
            float m = tiny ? 0 : s * 0.03f;

            // Background tile.
            var tile = new RectangleF(m, m, s - 2 * m, s - 2 * m);
            using (var path = Rounded(tile, s * (tiny ? 0.16f : 0.2f)))
            using (var brush = new LinearGradientBrush(tile, NavyLight, Navy, 60f))
            {
                g.FillPath(brush, path);
                // A light edge keeps the tile visible on dark taskbars and in high contrast themes.
                using (var edge = new Pen(Color.FromArgb(110, 0x9F, 0xB8, 0xE0), Math.Max(1f, s * 0.012f)))
                    g.DrawPath(edge, path);
            }

            // Document with a folded corner.
            float dx = s * 0.22f, dy = s * (tiny ? 0.12f : 0.14f), dw = s * 0.46f, dh = s * (tiny ? 0.72f : 0.68f), f = dw * 0.32f;
            using (var doc = new GraphicsPath())
            {
                doc.AddPolygon(new[] { new PointF(dx, dy), new PointF(dx + dw - f, dy), new PointF(dx + dw, dy + f), new PointF(dx + dw, dy + dh), new PointF(dx, dy + dh) });
                using (var b = new SolidBrush(Paper)) g.FillPath(b, doc);
            }
            using (var b = new SolidBrush(Fold))
                g.FillPolygon(b, new[] { new PointF(dx + dw - f, dy), new PointF(dx + dw - f, dy + f), new PointF(dx + dw, dy + f) });

            // Text lines: a bold title and body lines, left out where they would blur.
            if (!tiny)
            {
                float lx = dx + dw * 0.16f, lh = Math.Max(1.5f, s * 0.045f);
                using (var b = new SolidBrush(Ink))
                {
                    g.FillRectangle(b, lx, dy + dh * 0.17f, dw * 0.42f, lh * 1.25f);
                    float[] widths = small ? new[] { 0.68f, 0.5f } : new[] { 0.68f, 0.6f, 0.42f };
                    for (int i = 0; i < widths.Length; i++)
                        g.FillRectangle(b, lx, dy + dh * (0.36f + i * 0.14f), dw * widths[i], lh);
                }
            }

            // Badge: sound waves for speech output, in amber for contrast with navy.
            float cx = s * 0.70f, cy = s * 0.70f, r = s * (tiny ? 0.26f : 0.22f);
            float ring = Math.Max(1f, s * 0.035f);
            using (var b = new SolidBrush(Navy)) g.FillEllipse(b, cx - r - ring, cy - r - ring, 2 * (r + ring), 2 * (r + ring));
            using (var b = new SolidBrush(Amber)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
            float w = Math.Max(1.4f, s * (tiny ? 0.07f : 0.04f));
            using (var pen = new Pen(Navy, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var b = new SolidBrush(Navy))
            {
                float ox = cx - r * 0.45f;
                float dot = r * (tiny ? 0.26f : 0.2f);
                g.FillEllipse(b, ox - dot, cy - dot, 2 * dot, 2 * dot);
                int waves = tiny ? 1 : 2;
                for (int i = 1; i <= waves; i++)
                {
                    float wr = r * (tiny ? 0.62f : 0.34f + 0.3f * i);
                    g.DrawArc(pen, ox - wr, cy - wr, 2 * wr, 2 * wr, -50, 100);
                }
            }
        }
        return bmp;
    }

    public static void Main(string[] args)
    {
        string ico = args[0], preview = args[1];
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var frames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (var bmp = Draw(sizes[i]))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                frames[i] = ms.ToArray();
                if (sizes[i] == 256) bmp.Save(Path.Combine(preview, "icon-256.png"), ImageFormat.Png);
            }

        // A preview sheet with every size at 1:1 on light and dark backgrounds.
        using (var sheet = new Bitmap(760, 560))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.White);
            using (var dark = new SolidBrush(Color.FromArgb(32, 32, 32))) g.FillRectangle(dark, 0, 280, 760, 280);
            for (int row = 0; row < 2; row++)
            {
                int x = 10;
                foreach (int size in sizes)
                {
                    using (var bmp = Draw(size)) g.DrawImageUnscaled(bmp, x, row * 280 + 10);
                    x += size + 10;
                    if (x > 740) break;
                }
            }
            sheet.Save(Path.Combine(preview, "icon-sheet.png"), ImageFormat.Png);
        }

        using (var fs = File.Create(ico))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((ushort)1); w.Write((ushort)32);
                w.Write(frames[i].Length); w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames) w.Write(frame);
        }
    }
}
