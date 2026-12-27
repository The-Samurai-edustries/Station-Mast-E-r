using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace StationMaster;

// ---------- any picture as a face ----------
/// Fits a picture into the spots where the game keeps a character's face. Sora and Roxas have three (normal, hurt, low HP): give three
/// pictures, or one and the hurt and low HP ones are made from it (tilted and redder; a blue shade over the eyes, like the game does).
public static class FaceMaker
{
    public static Pic Make(Station l, IReadOnlyList<Pic> pictures)
    {
        if (!l.IsCutOut) throw new Exception("That only works for faces.");
        if (pictures.Count != 1 && pictures.Count != l.Slots.Count) throw new Exception($"Pick one picture{(l.Slots.Count == 1 ? "" : $", or {l.Slots.Count} (normal, hurt, low HP, in that order by name)")}.");
        var src = pictures.Select(CutOut).ToList();
        using var big = new Bitmap(l.Width, l.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(big))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.SmoothingMode = SmoothingMode.HighQuality;
            for (int i = 0; i < l.Slots.Count; i++)
            {
                var s = l.Slots[i]; var p = src[pictures.Count == 1 ? 0 : i]; double tilt = pictures.Count == 1 && l.Slots.Count == 3 && i == 1 ? -6 : 0;
                double t = Math.Abs(tilt) * Math.PI / 180, bw = p.W * Math.Cos(t) + p.H * Math.Sin(t), bh = p.W * Math.Sin(t) + p.H * Math.Cos(t), k = Math.Min((s[2] - 2) / bw, (s[3] - 2) / bh);
                using var small = p.Resize(Math.Max(1, (int)Math.Round(p.W * k)), Math.Max(1, (int)Math.Round(p.H * k))).ToBitmap();
                g.ResetTransform(); g.TranslateTransform(s[0] + s[2] / 2f, (float)(s[1] + s[3] - 1 - bh * k / 2)); if (tilt != 0) g.RotateTransform((float)tilt);      // in the middle, standing on the spot's lower edge
                g.DrawImage(small, new RectangleF(-small.Width / 2f, -small.Height / 2f, small.Width, small.Height));
            }
        }
        var r = FromBitmap(big);
        for (int i = 0; i < l.Slots.Count; i++) Shade(r, l.Slots[i], pictures.Count == 1 && l.Slots.Count == 3 ? i : 0, l.Tone);
        return r;
    }

    static void Shade(Pic p, int[] s, int mood, string tone)
    {
        for (int y = s[1]; y < s[1] + s[3]; y++) for (int x = s[0]; x < s[0] + s[2]; x++)
            {
                int k = (y * p.W + x) * 4; if (p.D[k + 3] == 0) continue;
                double b = p.D[k], g = p.D[k + 1], r = p.D[k + 2];
                if (mood == 1) { b *= 0.82; g *= 0.82; r = Math.Min(255, r * 1.04); }
                if (mood == 2) { double t = (y - s[1]) / (double)s[3], a = 0.75 * Math.Clamp((0.75 - t) / 0.25, 0, 1); b *= 1 - 0.15 * a; g *= 1 - 0.5 * a; r *= 1 - 0.65 * a; }
                if (tone is "grey" or "dark") { b = g = r = 0.114 * b + 0.587 * g + 0.299 * r; if (tone == "dark") { b *= 0.22; g *= 0.17; r *= 0.18; } }
                p.D[k] = (byte)Math.Round(b); p.D[k + 1] = (byte)Math.Round(g); p.D[k + 2] = (byte)Math.Round(r);
            }
    }

    /// A copy without its plain background: everything that has the corners' colour and is reached from the rim. null = the background isn't plain.
    static Pic NoBackground(Pic p)
    {
        int[] corners = { 0, p.W - 1, (p.H - 1) * p.W, p.W * p.H - 1 }; var bg = new double[3]; foreach (var i in corners) for (int c = 0; c < 3; c++) bg[c] += p.D[i * 4 + c] / 4.0;
        double Far(int i) => Math.Max(Math.Abs(p.D[i * 4] - bg[0]), Math.Max(Math.Abs(p.D[i * 4 + 1] - bg[1]), Math.Abs(p.D[i * 4 + 2] - bg[2])));
        if (corners.Any(i => Far(i) > 10)) return null;
        var gone = new bool[p.W * p.H]; var todo = new Stack<int>();
        void Try(int i) { if (!gone[i] && Far(i) <= 14) { gone[i] = true; todo.Push(i); } }
        for (int x = 0; x < p.W; x++) { Try(x); Try((p.H - 1) * p.W + x); }
        for (int y = 0; y < p.H; y++) { Try(y * p.W); Try(y * p.W + p.W - 1); }
        while (todo.Count > 0) { int i = todo.Pop(), x = i % p.W; if (x > 0) Try(i - 1); if (x < p.W - 1) Try(i + 1); if (i >= p.W) Try(i - p.W); if (i < p.W * (p.H - 1)) Try(i + p.W); }
        int left = gone.Count(g => !g); if (left < gone.Length / 50) return null;
        var o = new Pic(p.W, p.H); p.D.CopyTo(o.D, 0);
        for (int i = 0; i < gone.Length; i++)
        {
            if (gone[i]) { o.D[i * 4 + 3] = 0; continue; }
            int x = i % p.W; bool edge = x > 0 && gone[i - 1] || x < p.W - 1 && gone[i + 1] || i >= p.W && gone[i - p.W] || i < p.W * (p.H - 1) && gone[i + p.W];
            if (!edge) continue;      // its edge is half background: take that half out again
            double a = Math.Clamp((Far(i) - 10) / 90, 0.1, 1); o.D[i * 4 + 3] = (byte)Math.Round(255 * a);
            for (int c = 0; c < 3; c++) o.D[i * 4 + c] = (byte)Math.Clamp(Math.Round((p.D[i * 4 + c] - bg[c] * (1 - a)) / a), 0, 255);
        }
        return o;
    }

    /// Without its empty border. A picture without any see-through part loses its plain background; if it has none (a photo, a screenshot), it becomes
    /// a round cut-out from its middle.
    public static Pic CutOut(Pic p)
    {
        if (!p.SeeThrough && NoBackground(p) is { } plain) p = plain;
        if (!p.SeeThrough)
        {
            int n = Math.Min(p.W, p.H), ox = (p.W - n) / 2, oy = (p.H - n) / 2; var c = new Pic(n, n);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    Buffer.BlockCopy(p.D, ((oy + y) * p.W + ox + x) * 4, c.D, (y * n + x) * 4, 3);
                    double d = n / 2.0 - Math.Sqrt((x + 0.5 - n / 2.0) * (x + 0.5 - n / 2.0) + (y + 0.5 - n / 2.0) * (y + 0.5 - n / 2.0)); c.D[(y * n + x) * 4 + 3] = (byte)Math.Round(255 * Math.Clamp(d, 0, 1));
                }
            return c;
        }
        int x0 = p.W, y0 = p.H, x1 = -1, y1 = -1;
        for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) if (p.D[(y * p.W + x) * 4 + 3] > 8) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        if (x1 < 0) throw new Exception("That picture is completely see-through.");
        var o = new Pic(x1 - x0 + 1, y1 - y0 + 1); for (int y = 0; y < o.H; y++) Buffer.BlockCopy(p.D, ((y0 + y) * p.W + x0) * 4, o.D, y * o.W * 4, o.W * 4);
        return o;
    }

    static Pic FromBitmap(Bitmap b)
    {
        var p = new Pic(b.Width, b.Height); var bd = b.LockBits(new Rectangle(0, 0, p.W, p.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < p.H; y++) System.Runtime.InteropServices.Marshal.Copy(bd.Scan0 + y * bd.Stride, p.D, y * p.W * 4, p.W * 4);
        b.UnlockBits(bd); return p;
    }

    /// Puts the picture(s) on one face or on all of someone's, as PNGs the person can still draw on. Returns the faces that got it.
    public static List<Station> Put(Project project, IEnumerable<Station> faces, IReadOnlyList<string> files, string folder, Action<string> log)
    {
        var pics = files.Select(Pic.Load).ToList(); var done = new List<Station>(); Directory.CreateDirectory(folder);
        foreach (var l in faces.Where(f => f.Available))
        {
            var use = pics.Count == 1 || pics.Count == l.Slots.Count ? pics : pics.Take(1).ToList();      // three pictures for Sora's HUD, the first one for his menu icon
            var png = Path.Combine(folder, l.Id + ".png"); Make(l, use).SavePng(png); project.OnTop.Remove(l.Id);
            project.Import(l, Stitcher.Render(l), png, log); done.Add(l);
        }
        return done;
    }
}
