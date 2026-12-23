using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

/// <summary>
/// Draws the app and installer icons. Run through scripts\make-icons.ps1.
/// Designs are drawn on a 256x256 canvas and rendered separately at every icon size.
/// </summary>
internal static class IconMaker
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
    private static readonly Dictionary<string, Action<Graphics>> Designs = new Dictionary<string, Action<Graphics>>
    {
        { "pulse", Pulse }, { "levels", Levels }, { "speed", Speed }, { "chip", Chip },
        { "monitor", Monitor }, { "taskbar", Taskbar }, { "bars", Bars }, { "gauge", Gauge }
    };

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--preview")
        {
            Preview(args[1]);
            return 0;
        }
        if (args.Length != 2 || !Designs.ContainsKey(args[0]))
        {
            Console.Error.WriteLine("Usage: IconMaker <" + string.Join("|", Designs.Keys) + "> <folder>");
            return 1;
        }

        Action<Graphics> design = Designs[args[0]];
        WriteIco(Path.Combine(args[1], "app.ico"), design, false);
        WriteIco(Path.Combine(args[1], "setup.ico"), design, true);
        using (Bitmap logo = Render(design, false, 256))
            logo.Save(Path.Combine(args[1], "logo.png"), ImageFormat.Png);
        return 0;
    }

    // ---- Designs: tiles ----

    private static void Pulse(Graphics g)
    {
        Shape(g, Color.FromArgb(0, 120, 212), Color.FromArgb(0, 183, 195), 8, 8, 240, 240, 54);
        Line(g, Color.White, 20, 36, 136, 84, 136, 108, 72, 146, 196, 172, 136, 220, 136);
    }

    private static void Levels(Graphics g)
    {
        Shape(g, Color.FromArgb(44, 52, 72), Color.FromArgb(22, 26, 38), 8, 8, 240, 240, 54);
        Color track = Color.FromArgb(45, 255, 255, 255);
        Color cpu = Color.FromArgb(76, 194, 255), ram = Color.FromArgb(190, 140, 255);
        Shape(g, track, track, 62, 48, 52, 160, 26);
        Shape(g, track, track, 142, 48, 52, 160, 26);
        Shape(g, cpu, cpu, 62, 112, 52, 96, 26);
        Shape(g, ram, ram, 142, 76, 52, 132, 26);
    }

    private static void Speed(Graphics g)
    {
        Shape(g, Color.FromArgb(116, 77, 232), Color.FromArgb(56, 110, 240), 8, 8, 240, 240, 54);
        using (var track = RoundPen(Color.FromArgb(80, 255, 255, 255), 24))
            g.DrawArc(track, 52, 58, 152, 152, 150, 240);
        using (var value = RoundPen(Color.White, 24))
            g.DrawArc(value, 52, 58, 152, 152, 150, 160);
        Line(g, Color.White, 16, 128, 134, 164, 98);
        g.FillEllipse(Brushes.White, 112, 118, 32, 32);
    }

    private static void Chip(Graphics g)
    {
        Color pins = Color.FromArgb(16, 124, 100);
        for (int i = 0; i < 3; i++)
        {
            float at = 72 + i * 46;
            Shape(g, pins, pins, at, 10, 20, 236, 10);
            Shape(g, pins, pins, 10, at, 236, 20, 10);
        }
        Shape(g, Color.FromArgb(38, 194, 129), Color.FromArgb(14, 140, 120), 34, 34, 188, 188, 34);
        Line(g, Color.White, 18, 64, 156, 100, 116, 132, 140, 192, 88);
    }

    // ---- Designs: Windows 11 style, layered shapes without a background tile ----

    private static readonly Color Cyan = Color.FromArgb(80, 230, 255);
    private static readonly Color Sky = Color.FromArgb(40, 168, 234);
    private static readonly Color Blue = Color.FromArgb(0, 120, 212);
    private static readonly Color Deep = Color.FromArgb(0, 84, 166);
    private static readonly Color Navy = Color.FromArgb(10, 46, 98);

    private static void Monitor(Graphics g)
    {
        Shape(g, Color.FromArgb(120, 160, 200), Color.FromArgb(72, 108, 150), 100, 176, 56, 46, 4);
        Shape(g, Color.FromArgb(170, 200, 228), Color.FromArgb(120, 156, 194), 66, 212, 124, 20, 10);
        Shape(g, Cyan, Blue, 10, 24, 236, 166, 24);
        Shape(g, Deep, Navy, 26, 40, 204, 134, 12);
        Line(g, Color.White, 15, 44, 112, 84, 112, 106, 72, 138, 144, 158, 112, 212, 112);
    }

    private static void Taskbar(Graphics g)
    {
        Shape(g, Sky, Deep, 14, 22, 228, 212, 30);
        using (GraphicsPath clip = Round(14, 22, 228, 212, 30))
        {
            g.SetClip(clip);
            var chart = new[]
            {
                new PointF(14, 140), new PointF(66, 104), new PointF(108, 128), new PointF(166, 62),
                new PointF(242, 92), new PointF(242, 190), new PointF(14, 190)
            };
            using (var fill = new LinearGradientBrush(new Rectangle(14, 50, 228, 150), Cyan, Color.FromArgb(60, Cyan), 90f))
                g.FillPolygon(fill, chart);
            using (var bar = new LinearGradientBrush(new Rectangle(14, 179, 228, 56),
                Color.White, Color.FromArgb(205, 228, 246), 90f))
                g.FillRectangle(bar, 14, 180, 228, 54);
            g.ResetClip();
        }
        Shape(g, Sky, Blue, 62, 194, 26, 26, 6);
        Shape(g, Sky, Blue, 115, 194, 26, 26, 6);
        Shape(g, Sky, Blue, 168, 194, 26, 26, 6);
    }

    private static void Bars(Graphics g)
    {
        Shape(g, Deep, Navy, 160, 18, 78, 220, 18);
        Shadow(g, 90, 82, 78, 156, 18);
        Shape(g, Sky, Blue, 89, 82, 78, 156, 18);
        Shadow(g, 19, 142, 78, 96, 18);
        Shape(g, Cyan, Sky, 18, 142, 78, 96, 18);
    }

    private static void Gauge(Graphics g)
    {
        var ring = new Rectangle(32, 40, 192, 192);
        using (var track = RoundPen(Color.FromArgb(176, 208, 236), 40))
            g.DrawArc(track, ring, 140, 260);
        using (var colors = new LinearGradientBrush(new Rectangle(0, 0, 256, 256), Cyan, Blue, 20f))
        using (var value = new Pen(colors, 40) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(value, ring, 140, 180);
        Line(g, Navy, 20, 128, 138, 168, 100);
        using (var hub = new LinearGradientBrush(new Rectangle(103, 113, 50, 50), Deep, Navy, 60f))
            g.FillEllipse(hub, 104, 114, 48, 48);
    }

    /// <summary>Marks the installer: a white disc with a download arrow in the corner.</summary>
    private static void SetupBadge(Graphics g)
    {
        using (var disc = new SolidBrush(Color.White))
            g.FillEllipse(disc, 126, 126, 130, 130);
        using (var ring = new SolidBrush(Color.FromArgb(16, 124, 16)))
            g.FillEllipse(ring, 136, 136, 110, 110);
        Line(g, Color.White, 16, 191, 158, 191, 206);
        Line(g, Color.White, 16, 168, 188, 191, 211, 214, 188);
    }

    // ---- Drawing helpers ----

    private static void Shape(Graphics g, Color top, Color bottom, float x, float y, float width, float height, float radius)
    {
        using (GraphicsPath path = Round(x, y, width, height, radius))
        using (var fill = new LinearGradientBrush(new RectangleF(x - 1, y - 1, width + 2, height + 2), top, bottom, 70f))
            g.FillPath(fill, path);
    }

    private static void Shadow(Graphics g, float x, float y, float width, float height, float radius)
    {
        using (var brush = new SolidBrush(Color.FromArgb(22, 0, 20, 50)))
            for (int i = 1; i <= 4; i++)
                using (GraphicsPath path = Round(x + i * 2, y - i, width, height + i, radius))
                    g.FillPath(brush, path);
    }

    private static void Line(Graphics g, Color color, float width, params float[] xy)
    {
        var points = new PointF[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
        using (Pen pen = RoundPen(color, width))
            g.DrawLines(pen, points);
    }

    private static Pen RoundPen(Color color, float width)
    {
        return new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    }

    private static GraphicsPath Round(float x, float y, float width, float height, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Bitmap Render(Action<Graphics> design, bool setup, int size)
    {
        // Draw at 4x and shrink: cleaner small sizes than GDI+ antialiasing alone.
        using (var large = new Bitmap(size * 4, size * 4, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(large))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size * 4 / 256f, size * 4 / 256f);
                design(g);
                if (setup) SetupBadge(g);
            }
            var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(large, new Rectangle(0, 0, size, size));
            }
            return result;
        }
    }

    // ---- Output ----

    private static void WriteIco(string file, Action<Graphics> design, bool setup)
    {
        var images = new List<byte[]>();
        foreach (int size in Sizes)
            using (Bitmap bitmap = Render(design, setup, size))
                images.Add(size == 256 ? Png(bitmap) : Dib(bitmap));

        using (var writer = new BinaryWriter(File.Create(file)))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                writer.Write((byte)Sizes[i]); // 256 wraps to 0, as the format requires
                writer.Write((byte)Sizes[i]);
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images) writer.Write(image);
        }
    }

    private static byte[] Png(Bitmap bitmap)
    {
        using (var stream = new MemoryStream())
        {
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    /// <summary>Classic icon bitmap: header, bottom-up BGRA pixels, then an empty mask.</summary>
    private static byte[] Dib(Bitmap bitmap)
    {
        int size = bitmap.Width;
        int maskBytes = (size + 31) / 32 * 4 * size;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2); // colors plus mask
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(0);
            writer.Write(size * size * 4 + maskBytes);
            writer.Write(new byte[16]);
            for (int y = size - 1; y >= 0; y--)
                for (int x = 0; x < size; x++)
                    writer.Write(bitmap.GetPixel(x, y).ToArgb());
            writer.Write(new byte[maskBytes]);
            return stream.ToArray();
        }
    }

    private static void Preview(string file)
    {
        const int column = 190, row = 230, perRow = 4;
        using (var sheet = new Bitmap(column * perRow, row * ((Designs.Count + perRow - 1) / perRow)))
        using (Graphics g = Graphics.FromImage(sheet))
        using (var font = new Font("Segoe UI Semibold", 18, GraphicsUnit.Pixel))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(243, 243, 243));
            int number = 0;
            foreach (KeyValuePair<string, Action<Graphics>> design in Designs)
            {
                int x = number % perRow * column + 20, y = number / perRow * row + 12;
                g.DrawString(++number + ". " + design.Key, font, Brushes.Black, x - 4, y);
                Place(g, design.Value, false, 96, x, y + 32);
                Place(g, design.Value, true, 48, x + 102, y + 80);
                Place(g, design.Value, false, 32, x, y + 144);
                Place(g, design.Value, true, 32, x + 44, y + 144);
                Place(g, design.Value, false, 16, x + 90, y + 152);
                Place(g, design.Value, true, 16, x + 116, y + 152);
            }
            sheet.Save(file, ImageFormat.Png);
        }
    }

    private static void Place(Graphics g, Action<Graphics> design, bool setup, int size, int x, int y)
    {
        using (Bitmap icon = Render(design, setup, size))
            g.DrawImage(icon, x, y, size, size);
    }
}
