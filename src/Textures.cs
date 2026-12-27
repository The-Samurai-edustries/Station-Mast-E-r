using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace StationMaster;

// ---------- plain 32-bit picture, BGRA bytes ----------
public class Pic
{
    public readonly int W, H;
    public readonly byte[] D;
    public Pic(int w, int h) { W = w; H = h; D = new byte[w * h * 4]; }

    public static Pic Load(string path)
    {
        // read through a stream so the paint program can keep the file open
        using var ms = new MemoryStream();
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) fs.CopyTo(ms);
        ms.Position = 0;
        Bitmap src;
        try { src = new Bitmap(ms); }
        catch (ArgumentException) { throw new Exception($"{Path.GetFileName(path)} isn't a picture I can read. Save it as PNG from your paint program and use that."); }
        using (src)
        {
            var bd = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var p = new Pic(src.Width, src.Height);
            for (int y = 0; y < p.H; y++) Marshal.Copy(bd.Scan0 + y * bd.Stride, p.D, y * p.W * 4, p.W * 4);
            src.UnlockBits(bd);
            return p;
        }
    }
    public Pic Part(int[] s) { var o = new Pic(s[2], s[3]); for (int y = 0; y < o.H; y++) Buffer.BlockCopy(D, ((s[1] + y) * W + s[0]) * 4, o.D, y * o.W * 4, o.W * 4); return o; }
    public bool SeeThrough { get { for (int i = 3; i < D.Length; i += 4) if (D[i] < 250) return true; return false; } }
    PixelFormat Format => SeeThrough ? PixelFormat.Format32bppArgb : PixelFormat.Format32bppRgb;
    public Bitmap ToBitmap()
    {
        var b = new Bitmap(W, H, Format);
        var bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, b.PixelFormat);
        for (int y = 0; y < H; y++) Marshal.Copy(D, y * W * 4, bd.Scan0 + y * bd.Stride, W * 4);
        b.UnlockBits(bd);
        return b;
    }
    public void SavePng(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        if (SeeThrough) { using var b32 = ToBitmap(); b32.Save(path, ImageFormat.Png); return; }
        using var b24 = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        var bd = b24.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        var row = new byte[W * 3];
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++) for (int c = 0; c < 3; c++) row[x * 3 + c] = D[(y * W + x) * 4 + c];
            Marshal.Copy(row, 0, bd.Scan0 + y * bd.Stride, row.Length);
        }
        b24.UnlockBits(bd);
        b24.Save(path, ImageFormat.Png);
    }
    public Bitmap Thumb(int max)
    {
        double k = Math.Min(1.0, (double)max / Math.Max(W, H));
        var t = new Bitmap(Math.Max(1, (int)(W * k)), Math.Max(1, (int)(H * k)), Format);
        using var b = ToBitmap(); using var g = Graphics.FromImage(t);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.DrawImage(b, 0, 0, t.Width, t.Height);
        return t;
    }
    /// Bilinear when growing, box average when shrinking.
    public Pic Resize(int w, int h)
    {
        if (w == W && h == H) return this;
        var o = new Pic(w, h);
        double sx = (double)W / w, sy = (double)H / h;
        Parallel.For(0, h, y =>
        {
            var (y0, wy) = Span(y, sy, H);
            for (int x = 0; x < w; x++)
            {
                var (x0, wx) = Span(x, sx, W);
                double a = 0, r = 0, g = 0, b = 0;
                for (int j = 0; j < wy.Length; j++) for (int i = 0; i < wx.Length; i++)
                    {
                        int k = ((y0 + j) * W + x0 + i) * 4;
                        double al = D[k + 3] / 255.0 * wy[j] * wx[i];      // weigh colour by alpha so see-through edges don't go dark
                        b += D[k] * al; g += D[k + 1] * al; r += D[k + 2] * al; a += al;
                    }
                int q = (y * w + x) * 4;
                if (a > 0) { o.D[q] = B(b / a); o.D[q + 1] = B(g / a); o.D[q + 2] = B(r / a); }
                o.D[q + 3] = B(a * 255);
            }
        });
        return o;
    }
    static byte B(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
    /// Which source pixels (and how much of each) make target pixel i.
    public static (int, double[]) Span(int i, double s, int n)
    {
        if (s <= 1)
        {
            double c = (i + 0.5) * s - 0.5; int f = (int)Math.Floor(c); double t = c - f;
            int a = Math.Clamp(f, 0, n - 1), b = Math.Clamp(f + 1, 0, n - 1);
            return a == b ? (a, new[] { 1.0 }) : (a, new[] { 1 - t, t });
        }
        double lo = i * s, hi = Math.Min(n, (i + 1) * s); int p = (int)lo, q = Math.Min(n, (int)Math.Ceiling(hi - 1e-9));
        var w = new double[q - p];
        for (int k = p; k < q; k++) w[k - p] = (Math.Min(hi, k + 1) - Math.Max(lo, k)) / (hi - lo);
        return (p, w);
    }
}

// ---------- DDS: the game's texture files ----------
/// Reads and edits the two kinds the game uses here (32-bit BGRA and DXT5). Header, alpha, untouched pixels/blocks and any
/// spare bytes at the end stay byte-for-byte the same.
public class Dds
{
    public readonly byte[] Raw;
    public readonly int W, H, Mips;
    public readonly bool Dxt5;

    public Dds(byte[] raw, string name = "texture")
    {
        Raw = raw;
        if (raw.Length < 128 || Encoding.ASCII.GetString(raw, 0, 4) != "DDS ") throw new Exception(name + " isn't a DDS file.");
        H = BitConverter.ToInt32(raw, 12); W = BitConverter.ToInt32(raw, 16); Mips = Math.Max(1, BitConverter.ToInt32(raw, 28));
        if (Encoding.ASCII.GetString(raw, 84, 4) == "DXT5") Dxt5 = true;
        else if (BitConverter.ToUInt32(raw, 84) != 0 || BitConverter.ToInt32(raw, 88) != 32 || BitConverter.ToUInt32(raw, 92) != 0xff0000
              || BitConverter.ToUInt32(raw, 96) != 0xff00 || BitConverter.ToUInt32(raw, 100) != 0xff || BitConverter.ToUInt32(raw, 104) != 0xff000000)
            throw new Exception($"{name} is in a texture format this program doesn't know.");
        if (Offset(Mips) > raw.Length) throw new Exception(name + " is cut short.");
    }
    public static Dds Load(string path) => new(File.ReadAllBytes(path), Path.GetFileName(path));

    public (int w, int h) Dim(int l) => (Math.Max(1, W >> l), Math.Max(1, H >> l));
    int LevelBytes(int l) { var (w, h) = Dim(l); return Dxt5 ? (w + 3) / 4 * ((h + 3) / 4) * 16 : w * h * 4; }
    public int Offset(int level) { int o = 128; for (int l = 0; l < level; l++) o += LevelBytes(l); return o; }

    public Pic Decode(int level = 0)
    {
        var (w, h) = Dim(level); var p = new Pic(w, h); int o = Offset(level);
        if (!Dxt5) { Buffer.BlockCopy(Raw, o, p.D, 0, w * h * 4); return p; }
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        Parallel.For(0, bh, by =>
        {
            var px = new byte[64];
            for (int bx = 0; bx < bw; bx++)
            {
                Bc.DecodeBc3(Raw, o + (by * bw + bx) * 16, px);
                for (int y = 0; y < 4 && by * 4 + y < h; y++) for (int x = 0; x < 4 && bx * 4 + x < w; x++)
                        Buffer.BlockCopy(px, (y * 4 + x) * 4, p.D, ((by * 4 + y) * w + bx * 4 + x) * 4, 4);
            }
        });
        return p;
    }

    /// A copy of this file with the full-size picture changed to `edited` (colour only). Smaller mip levels get the same change,
    /// shrunk, added on top of what was there, so everything away from the drawing stays exactly as it was.
    public byte[] WithColours(Pic edited, bool outlineToo = false)
    {
        var res = (byte[])Raw.Clone();
        if (outlineToo)      // a face with its own see-through outline: these are plain 32-bit pictures without smaller copies
        {
            if (Dxt5 || Mips != 1) throw new Exception("This picture can't get a new outline.");
            Buffer.BlockCopy(edited.D, 0, res, Offset(0), W * H * 4); return res;
        }
        var d = new float[W * H * 3];
        var basePic = Decode();
        for (int i = 0; i < W * H; i++) for (int c = 0; c < 3; c++) d[i * 3 + c] = edited.D[i * 4 + c] - basePic.D[i * 4 + c];
        int dw = W, dh = H;
        for (int l = 0; l < Mips; l++)
        {
            var (w, h) = Dim(l);
            if (l > 0) d = Shrink(d, dw, dh, w, h);
            dw = w; dh = h;
            var pic = l == 0 ? basePic : Decode(l);
            int o = Offset(l);
            if (!Dxt5)
            {
                for (int i = 0; i < w * h; i++) for (int c = 0; c < 3; c++) res[o + i * 4 + c] = Add(pic.D[i * 4 + c], d[i * 3 + c]);
                continue;
            }
            int bw = (w + 3) / 4, bh = (h + 3) / 4; var dd = d;
            Parallel.For(0, bh, by =>
            {
                var px = new byte[64];
                for (int bx = 0; bx < bw; bx++)
                {
                    bool touched = false;
                    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                        {
                            int i = Math.Min(h - 1, by * 4 + y) * w + Math.Min(w - 1, bx * 4 + x), k = (y * 4 + x) * 4;
                            for (int c = 0; c < 3; c++) { px[k + c] = Add(pic.D[i * 4 + c], dd[i * 3 + c]); if (px[k + c] != pic.D[i * 4 + c]) touched = true; }
                        }
                    if (touched) Bc.EncodeColour(px, res, o + (by * bw + bx) * 16 + 8);     // first 8 bytes (alpha) untouched
                }
            });
        }
        return res;
    }
    static byte Add(byte b, float d) => d == 0 ? b : (byte)Math.Clamp((int)MathF.Round(b + d), 0, 255);
    static float[] Shrink(float[] s, int sw, int sh, int w, int h)
    {
        var o = new float[w * h * 3];
        for (int y = 0; y < h; y++)
        {
            int y0 = Math.Min(sh - 1, y * 2), y1 = Math.Min(sh - 1, y0 + 1);
            for (int x = 0; x < w; x++)
            {
                int x0 = Math.Min(sw - 1, x * 2), x1 = Math.Min(sw - 1, x0 + 1);
                for (int c = 0; c < 3; c++)
                    o[(y * w + x) * 3 + c] = (s[(y0 * sw + x0) * 3 + c] + s[(y0 * sw + x1) * 3 + c] + s[(y1 * sw + x0) * 3 + c] + s[(y1 * sw + x1) * 3 + c]) / 4;
            }
        }
        return o;
    }
}

public static class Bc
{
    static void Pal(ushort c0, ushort c1, int[] pal)     // 4 colours, BGR
    {
        for (int e = 0; e < 2; e++)
        {
            int v = e == 0 ? c0 : c1, r = v >> 11, g = (v >> 5) & 63, b = v & 31;
            pal[e * 3] = (b << 3) | (b >> 2); pal[e * 3 + 1] = (g << 2) | (g >> 4); pal[e * 3 + 2] = (r << 3) | (r >> 2);
        }
        for (int c = 0; c < 3; c++) { pal[6 + c] = (2 * pal[c] + pal[3 + c]) / 3; pal[9 + c] = (pal[c] + 2 * pal[3 + c]) / 3; }
    }
    public static void DecodeBc3(byte[] s, int o, byte[] px)
    {
        int a0 = s[o], a1 = s[o + 1]; ulong bits = 0;
        for (int i = 0; i < 6; i++) bits |= (ulong)s[o + 2 + i] << (8 * i);
        var pal = new int[12];
        Pal(BitConverter.ToUInt16(s, o + 8), BitConverter.ToUInt16(s, o + 10), pal);
        uint idx = BitConverter.ToUInt32(s, o + 12);
        for (int i = 0; i < 16; i++)
        {
            int k = (int)((idx >> (2 * i)) & 3), a = (int)((bits >> (3 * i)) & 7);
            for (int c = 0; c < 3; c++) px[i * 4 + c] = (byte)pal[k * 3 + c];
            px[i * 4 + 3] = (byte)(a == 0 ? a0 : a == 1 ? a1 : a0 > a1 ? ((8 - a) * a0 + (a - 1) * a1) / 7 : a == 6 ? 0 : a == 7 ? 255 : ((6 - a) * a0 + (a - 1) * a1) / 5);
        }
    }
    static int Q(double v, int max) => (int)Math.Clamp(Math.Round(v * max / 255), 0, max);
    static ushort To565(double b, double g, double r) => (ushort)(Q(r, 31) << 11 | Q(g, 63) << 5 | Q(b, 31));

    /// 8 bytes of colour for a 4x4 block: start on the block's main colour axis, then a few least-squares rounds.
    public static void EncodeColour(byte[] px, byte[] dst, int o)
    {
        var m = new double[3];
        for (int i = 0; i < 16; i++) for (int c = 0; c < 3; c++) m[c] += px[i * 4 + c] / 16.0;
        var cov = new double[9];
        for (int i = 0; i < 16; i++) for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) cov[a * 3 + b] += (px[i * 4 + a] - m[a]) * (px[i * 4 + b] - m[b]);
        double[] ax = { 0.5, 0.7, 0.5 };
        int big = cov[0] >= cov[4] ? (cov[0] >= cov[8] ? 0 : 2) : (cov[4] >= cov[8] ? 1 : 2);
        if (cov[big * 4] > 0) ax = new[] { cov[big * 3], cov[big * 3 + 1], cov[big * 3 + 2] };
        for (int it = 0; it < 8; it++)
        {
            var n = new double[3]; for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) n[a] += cov[a * 3 + b] * ax[b];
            double len = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]); if (len < 1e-9) break;
            for (int a = 0; a < 3; a++) ax[a] = n[a] / len;
        }
        double nl = Math.Sqrt(ax[0] * ax[0] + ax[1] * ax[1] + ax[2] * ax[2]); for (int a = 0; a < 3; a++) ax[a] /= nl;
        double lo = 1e9, hi = -1e9;
        for (int i = 0; i < 16; i++) { double t = 0; for (int c = 0; c < 3; c++) t += (px[i * 4 + c] - m[c]) * ax[c]; lo = Math.Min(lo, t); hi = Math.Max(hi, t); }
        ushort c0 = To565(m[0] + ax[0] * hi, m[1] + ax[1] * hi, m[2] + ax[2] * hi), c1 = To565(m[0] + ax[0] * lo, m[1] + ax[1] * lo, m[2] + ax[2] * lo);

        double bestErr = double.MaxValue; ushort b0 = c0, b1 = c1; uint bi = 0; var pal = new int[12]; var sel = new int[16];
        double[] wt = { 1, 0, 2 / 3.0, 1 / 3.0 };
        for (int it = 0; it < 5; it++)
        {
            Pal(c0, c1, pal); double err = 0; uint idx = 0;
            for (int i = 0; i < 16; i++)
            {
                int be = int.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    int e = 0; for (int c = 0; c < 3; c++) { int q = px[i * 4 + c] - pal[k * 3 + c]; e += q * q; }
                    if (e < be) { be = e; sel[i] = k; }
                }
                err += be; idx |= (uint)sel[i] << (2 * i);
            }
            if (err >= bestErr) break;
            bestErr = err; b0 = c0; b1 = c1; bi = idx;
            double aa = 0, bb = 0, ab = 0; var xa = new double[3]; var xb = new double[3];
            for (int i = 0; i < 16; i++)
            {
                double w = wt[sel[i]], v = 1 - w; aa += w * w; bb += v * v; ab += w * v;
                for (int c = 0; c < 3; c++) { xa[c] += w * px[i * 4 + c]; xb[c] += v * px[i * 4 + c]; }
            }
            double det = aa * bb - ab * ab; if (Math.Abs(det) < 1e-9) break;
            var p = new double[3]; var r = new double[3];
            for (int c = 0; c < 3; c++) { p[c] = (xa[c] * bb - xb[c] * ab) / det; r[c] = (xb[c] * aa - xa[c] * ab) / det; }
            c0 = To565(p[0], p[1], p[2]); c1 = To565(r[0], r[1], r[2]);
        }
        if (b0 < b1) { (b0, b1) = (b1, b0); bi ^= 0x55555555; }    // keep the usual order: swap ends, remap 0<->1, 2<->3
        BitConverter.GetBytes(b0).CopyTo(dst, o); BitConverter.GetBytes(b1).CopyTo(dst, o + 2); BitConverter.GetBytes(bi).CopyTo(dst, o + 4);
    }
}

// ---------- stitch the pieces into one picture, and cut it back up ----------
public class CutResult { public Dictionary<int, byte[]> Files = new(); public long ChangedPixels; }

public static class Stitcher
{
    public const int Tolerance = 2;     // smaller colour wobbles than this (paint programs' rounding) count as "not drawn on"

    public static Pic Render(Station l) => Render(l, p => Dds.Load(l.OriginalPath(p)));
    public static Pic Render(Station l, Func<Piece, Dds> get)
    {
        var big = new Pic(l.Width, l.Height);
        for (int i = 3; i < big.D.Length; i += 4) big.D[i] = 255;
        foreach (var p in l.Pieces)
        {
            var t = get(p).Decode();
            if (t.W != p.W || t.H != p.H) t = t.Resize(p.W, p.H);
            // pieces share an 8-pixel strip: the seam goes down its middle
            int sx = p.X > 1 ? 4 : 0, sy = p.Y > 1 ? 4 : 0;
            for (int y = sy; y < p.H; y++)
            {
                int a = (y * p.W + sx) * 4, b = ((p.Y + y) * l.Width + p.X + sx) * 4;
                for (int x = sx; x < p.W; x++, a += 4, b += 4) { big.D[b] = t.D[a]; big.D[b + 1] = t.D[a + 1]; big.D[b + 2] = t.D[a + 2]; if (l.IsCutOut) big.D[b + 3] = t.D[a + 3]; }
            }
        }
        return big;
    }

    /// Checks the size and lays see-through drawings over the original. Throws a plain-words error if it can't work.
    /// Faces: a drawing with see-through parts is the new face, outline included; onTop = it's a layer to lay over the original instead.
    public static Pic Prepare(Station l, Pic original, Pic drawn, Action<string> log, bool onTop = false)
    {
        if (drawn.W != l.Width || drawn.H != l.Height)
        {
            double want = (double)l.Width / l.Height, have = (double)drawn.W / drawn.H;
            if (Math.Abs(have / want - 1) > 0.01)
                throw new Exception($"This drawing is {drawn.W} x {drawn.H}, but this picture is {l.Width} x {l.Height}. Did the canvas get cropped, or is it for a different floor?");
            log?.Invoke($"Your drawing is {drawn.W} x {drawn.H}; I stretched it to {l.Width} x {l.Height}. Keep the saved size for the sharpest result.");
            drawn = drawn.Resize(l.Width, l.Height);
        }
        var r = new Pic(l.Width, l.Height);
        if (l.IsCutOut && !onTop && drawn.SeeThrough) { drawn.D.CopyTo(r.D, 0); Bleed(r); return r; }
        for (int i = 0; i < r.D.Length; i += 4)
        {
            int a = drawn.D[i + 3];
            for (int c = 0; c < 3; c++) r.D[i + c] = a == 255 ? drawn.D[i + c] : (byte)((drawn.D[i + c] * a + original.D[i + c] * (255 - a) + 127) / 255);
            r.D[i + 3] = !l.IsCutOut ? (byte)255 : onTop ? Math.Max(original.D[i + 3], drawn.D[i + 3]) : original.D[i + 3];
        }
        return r;
    }

    /// How much of the original face the drawing covers, 0 to 1. Little = probably a layer to lay on top, not a new face.
    public static double Covers(Pic original, Pic drawn)
    {
        if (drawn.W != original.W || drawn.H != original.H) drawn = drawn.Resize(original.W, original.H);
        long all = 0, both = 0;
        for (int i = 3; i < original.D.Length; i += 4) if (original.D[i] > 200) { all++; if (drawn.D[i] > 40) both++; }
        return all == 0 ? 1 : (double)both / all;
    }

    /// Invisible pixels right beside the face take its colour (so its edge gets no white or dark line when the game scales it); the rest is white, like the game's own.
    static void Bleed(Pic p)
    {
        int n = p.W * p.H; var has = new bool[n]; for (int i = 0; i < n; i++) has[i] = p.D[i * 4 + 3] > 0;
        for (int pass = 0; pass < 6; pass++)
        {
            var add = new List<(int i, byte b, byte g, byte r)>();
            for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++)
                {
                    int i = y * p.W + x; if (has[i]) continue; int c = 0, b = 0, g = 0, r = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= p.W || yy >= p.H) continue;
                            int j = yy * p.W + xx; if (!has[j]) continue; c++; b += p.D[j * 4]; g += p.D[j * 4 + 1]; r += p.D[j * 4 + 2];
                        }
                    if (c > 0) add.Add((i, (byte)(b / c), (byte)(g / c), (byte)(r / c)));
                }
            foreach (var (i, b, g, r) in add) { has[i] = true; p.D[i * 4] = b; p.D[i * 4 + 1] = g; p.D[i * 4 + 2] = r; }
        }
        for (int i = 0; i < n; i++) if (!has[i]) p.D[i * 4] = p.D[i * 4 + 1] = p.D[i * 4 + 2] = 255;
    }

    public static CutResult Cut(Station l, Pic original, Pic edited)
    {
        var res = new CutResult();
        var mask = new bool[l.Width * l.Height];
        for (int i = 0, k = 0; i < mask.Length; i++, k += 4)
            if (l.IsCutOut && edited.D[k + 3] == 0 && original.D[k + 3] == 0) continue;      // see-through before and after: its colour is never seen
            else if (l.IsCutOut && Math.Abs(edited.D[k + 3] - original.D[k + 3]) > Tolerance || Math.Abs(edited.D[k] - original.D[k]) > Tolerance || Math.Abs(edited.D[k + 1] - original.D[k + 1]) > Tolerance || Math.Abs(edited.D[k + 2] - original.D[k + 2]) > Tolerance)
            { mask[i] = true; res.ChangedPixels++; }
        if (res.ChangedPixels == 0) return res;
        foreach (var p in l.Pieces)
        {
            bool any = false;
            for (int y = 0; y < p.H && !any; y++) any = Array.IndexOf(mask, true, (p.Y + y) * l.Width + p.X, p.W) >= 0;
            if (!any) continue;
            var dds = Dds.Load(l.OriginalPath(p));
            var t = dds.Decode();
            if (l.IsCutOut)
            {
                for (int m = 0; m < mask.Length; m++) if (mask[m] || edited.D[m * 4 + 3] == 0) Buffer.BlockCopy(edited.D, m * 4, t.D, m * 4, 4);
                res.Files[p.Tex] = dds.WithColours(t, true); continue;
            }
            if (t.W == p.W && t.H == p.H)
            {
                for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++)
                    {
                        int m = (p.Y + y) * l.Width + p.X + x;
                        if (mask[m]) for (int c = 0; c < 3; c++) t.D[(y * p.W + x) * 4 + c] = edited.D[m * 4 + c];
                    }
            }
            else
            {   // a smaller texture (the blue floor's -37 is 514x514): shrink only the change and add it
                double sx = (double)p.W / t.W, sy = (double)p.H / t.H;
                for (int y = 0; y < t.H; y++)
                {
                    var (y0, wy) = Pic.Span(y, sy, p.H);
                    for (int x = 0; x < t.W; x++)
                    {
                        var (x0, wx) = Pic.Span(x, sx, p.W);
                        for (int c = 0; c < 3; c++)
                        {
                            double d = 0;
                            for (int j = 0; j < wy.Length; j++) for (int i = 0; i < wx.Length; i++)
                                {
                                    int m = (p.Y + y0 + j) * l.Width + p.X + x0 + i;
                                    if (mask[m]) d += (edited.D[m * 4 + c] - original.D[m * 4 + c]) * wy[j] * wx[i];
                                }
                            int k = (y * t.W + x) * 4 + c;
                            t.D[k] = (byte)Math.Clamp(Math.Round(t.D[k] + d), 0, 255);
                        }
                    }
                }
            }
            var bytes = dds.WithColours(t);
            if (!bytes.AsSpan().SequenceEqual(dds.Raw)) res.Files[p.Tex] = bytes;
        }
        return res;
    }
}
