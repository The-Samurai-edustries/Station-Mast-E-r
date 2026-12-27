using System.Security.Cryptography;

namespace StationMaster;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // Headless self-test: "Station Mast-E-r.exe" --selftest   (writes selftest.log, touches nothing in OpenKH or the game)
        if (args.Length >= 1 && args[0] == "--selftest") return SelfTest.Run(args.Skip(1).ToArray());
        // Headless "Send to OpenKH" for a project: "Station Mast-E-r.exe" --build "Project name"   (writes build.log)
        if (args.Length >= 2 && args[0] == "--build")
        {
            using var log = new StreamWriter(Path.Combine(App.Root, "build.log")) { AutoFlush = true };
            try
            {
                var s = Settings.Load(); s.AutoDetect();
                var p = Project.Load(args[1]);
                Builder.Build(s, p, log.WriteLine);
                log.WriteLine("Installed: " + Builder.Install(s, p));
                return 0;
            }
            catch (Exception ex) { log.WriteLine("FAILED: " + ex.Message); return 1; }
        }
        if (args.Length >= 4 && args[0] == "--face")      // --face "mod name" <Sora | hud-p_ex100> picture.png [hurt.png low.png]: without the window; the PNGs go beside the mod's drawings
        {
            using var log = new StreamWriter(Path.Combine(App.Root, "build.log")) { AutoFlush = true };
            try
            {
                var p = Project.Load(App.SafeName(args[1])); var to = Station.All.Where(l => l.IsCutOut && (l.Id == args[2] || l.Who == args[2])).ToList(); if (to.Count == 0) throw new Exception("No such face: " + args[2]);
                var done = FaceMaker.Put(p, to, args[3..], Path.Combine(Project.Dir(p.Name), "faces"), log.WriteLine); log.WriteLine($"{done.Count} of {to.Count} face(s) made"); return 0;
            }
            catch (Exception ex) { log.WriteLine("FAILED: " + ex.Message); return 1; }
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}

/// Every check prints PASS or FAIL. Uses a throwaway project and a fake OpenKH folder.
static class SelfTest
{
    static StreamWriter log; static int fails;
    static void L(string s) => log.WriteLine(s);
    static int passed;
    static void Check(string what, bool ok) { if (!ok) fails++; else passed++; L((ok ? "PASS  " : "FAIL  ") + what); }
    static string Sha(string f) => Convert.ToHexString(SHA1.HashData(File.ReadAllBytes(f)));
    static bool Throws(Action a) { try { a(); return false; } catch { return true; } }

    /// A made-up face: a coloured egg with a see-through background.
    static Pic Blob(int w, int h)
    {
        var p = new Pic(w + 80, h + 60);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            { double dx = (x - w / 2.0) / (w / 2.0), dy = (y - h / 2.0) / (h / 2.0); if (dx * dx + dy * dy > 1) continue; int k = ((y + 30) * p.W + x + 40) * 4; p.D[k] = (byte)(255 * y / h); p.D[k + 1] = 160; p.D[k + 2] = (byte)(255 * x / w); p.D[k + 3] = 255; }
        return p;
    }

    static void Faces(Station l, Pic orig, string work)
    {
        var made = FaceMaker.Make(l, new[] { Blob(300, 420) }); bool outside = false; var full = new int[l.Slots.Count];
        for (int y = 0; y < l.Height; y++) for (int x = 0; x < l.Width; x++)
            { if (made.D[(y * l.Width + x) * 4 + 3] == 0) continue; int n = l.Slots.FindIndex(s => x >= s[0] && x < s[0] + s[2] && y >= s[1] && y < s[1] + s[3]); if (n < 0) outside = true; else full[n]++; }
        Check($"{l.Id}: any picture fills its {l.Slots.Count} spot(s) and nothing beside them", !outside && l.Slots.Select((s, i) => full[i] > s[2] * s[3] * 0.4).All(b => b));
        var ready = Stitcher.Prepare(l, orig, made, null); var cut = Stitcher.Cut(l, orig, ready); var o = Dds.Load(l.OriginalPath(l.Pieces[0])); var n2 = new Dds(cut.Files[l.Pieces[0].Tex]); var d = n2.Decode();
        bool same = true; for (int i = 0; i < d.D.Length; i++) { int a = ready.D[i / 4 * 4 + 3]; same &= (i & 3) == 3 ? Math.Abs(d.D[i] - a) <= Stitcher.Tolerance : a == 0 || Math.Abs(d.D[i] - ready.D[i]) <= Stitcher.Tolerance; }
        Check($"{l.Id}: the game file gets the new face with its own outline, same size and header", same && n2.Raw.Length == o.Raw.Length && n2.Raw.AsSpan(0, 128).SequenceEqual(o.Raw.AsSpan(0, 128)));
        // marks on a see-through layer, laid on top: the old face stays
        var marks = new Pic(l.Width, l.Height); var c = l.Slots[0]; int mx = c[0] + c[2] / 2, my = c[1] + c[3] / 2;
        for (int y = my - 5; y < my + 5; y++) for (int x = mx - 5; x < mx + 5; x++) { int k = (y * l.Width + x) * 4; marks.D[k + 1] = marks.D[k + 3] = 255; }
        var top = Stitcher.Prepare(l, orig, marks, null, true); int changed = 0; for (int i = 0; i < top.D.Length; i += 4) if (top.D[i + 3] != orig.D[i + 3] || orig.D[i + 3] > 0 && (top.D[i] != orig.D[i] || top.D[i + 1] != orig.D[i + 1] || top.D[i + 2] != orig.D[i + 2])) changed++;
        Check($"{l.Id}: marks laid on top change only their own spot", changed is > 0 and <= 100 && Stitcher.Covers(orig, marks) < 0.6 && Stitcher.Covers(orig, orig) > 0.95);
        // flattened in a paint program that can't do see-through: the game's outline stays
        var flat = new Pic(l.Width, l.Height); for (int i = 0; i < flat.D.Length; i += 4) { flat.D[i] = 40; flat.D[i + 1] = 90; flat.D[i + 2] = 200; flat.D[i + 3] = 255; }
        var keep = Stitcher.Prepare(l, orig, flat, null); bool kept = true; for (int i = 3; i < keep.D.Length; i += 4) kept &= keep.D[i] == orig.D[i];
        Check($"{l.Id}: a picture without see-through keeps the game's outline", kept);
    }

    public static int Run(string[] a)
    {
        log = new StreamWriter(Path.Combine(App.Root, "selftest.log")) { AutoFlush = true };
        var work = Path.Combine(App.Root, "cache", "selftest");
        var proj = new Project { Name = "~selftest" };
        try
        {
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            var s = Settings.Load(); s.AutoDetect();
            if (!a.Contains("--noextract")) Check($"pulled {Station.AssetCount} files (station maps + party faces) out of the game", Extractor.Extract(s, L) == Station.AssetCount);
            var before = Station.All.SelectMany(l => l.Pieces.Select(p => l.OriginalPath(p))).Distinct().ToDictionary(f => f, Sha);
            Check($"{before.Count} different textures are all there", Station.All.All(l => l.Available));

            foreach (var l in Station.All)
            {
                var orig = Stitcher.Render(l);
                var png = Path.Combine(work, l.Id + ".png");
                orig.SavePng(png);
                var back = Pic.Load(png);
                Check($"{l.Id}: saved picture reads back pixel-identical ({l.Width}x{l.Height})", back.D.AsSpan().SequenceEqual(orig.D));
                Check($"{l.Id}: not drawn on -> no textures change", Stitcher.Cut(l, orig, Stitcher.Prepare(l, orig, back, null)).Files.Count == 0);
                Check($"{l.Id}: an untouched picture is turned away", Throws(() => proj.Import(l, orig, png, null)));

                // a bright scribble right across the picture, corner to corner, plus a dot in the middle
                var ed = Pic.Load(png);
                void Dot(int cx, int cy, int r, byte b, byte g, byte rr)
                {
                    for (int y = Math.Max(0, cy - r); y < Math.Min(l.Height, cy + r); y++) for (int x = Math.Max(0, cx - r); x < Math.Min(l.Width, cx + r); x++)
                            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) { int k = (y * l.Width + x) * 4; ed.D[k] = b; ed.D[k + 1] = g; ed.D[k + 2] = rr; }
                }
                for (int i = 0; i <= 400; i++) Dot(l.Width * i / 400, l.Height * i / 400, 18, 255, 0, 255);
                Dot(l.Width / 2, l.Height / 2, l.Height / 12, 0, 255, 255);
                var cut = Stitcher.Cut(l, orig, ed);
                Check($"{l.Id}: scribble changes {cut.Files.Count} of {l.Pieces.Count} pieces", cut.Files.Count > 0 && (!l.IsFloor || cut.Files.Count < l.Pieces.Count));
                bool headers = true, alpha = true, small = true;
                foreach (var (tex, bytes) in cut.Files)
                {
                    var o = Dds.Load(l.OriginalPath(l.Pieces.First(p => p.Tex == tex))); var n = new Dds(bytes);
                    int end = o.Offset(o.Mips);
                    headers &= bytes.Length == o.Raw.Length && bytes.AsSpan(0, 128).SequenceEqual(o.Raw.AsSpan(0, 128)) && bytes.AsSpan(end).SequenceEqual(o.Raw.AsSpan(end));
                    for (int m = 0; m < o.Mips; m++)
                    {
                        var po = o.Decode(m); var pn = n.Decode(m); bool diff = false;
                        for (int i = 0; i < po.D.Length; i++) { if ((i & 3) == 3) alpha &= po.D[i] == pn.D[i]; else diff |= po.D[i] != pn.D[i]; }
                        if (m < 4) small &= diff;
                    }
                }
                Check($"{l.Id}: new textures keep the exact size, header and mip count", headers);
                Check($"{l.Id}: alpha (see-through/glow) is untouched at every size", alpha);
                if (l.IsFace) Faces(l, orig, work);
                Check($"{l.Id}: the drawing shows up in the smaller copies too", small);
                // stitch the result back: the drawing must be there, everything else unchanged
                var re = Stitcher.Render(l, p => cut.Files.TryGetValue(p.Tex, out var b) ? new Dds(b) : Dds.Load(l.OriginalPath(p)));
                bool lossy = l.Pieces.Any(p => { var d = Dds.Load(l.OriginalPath(p)); return d.Dxt5 || d.W != p.W; });
                // 4x4 floors: rows sit 1-2 pixels apart, so a sliver at the picture's rim belongs to no piece (the game never shows it)
                var covered = new bool[l.Width * l.Height]; int bare = 0, deepest = 0;
                foreach (var p in l.Pieces) for (int y = p.Y; y < p.Y + p.H; y++) Array.Fill(covered, true, y * l.Width + p.X, p.W);
                for (int i = 0; i < covered.Length; i++) if (!covered[i]) { bare++; int x = i % l.Width, y = i / l.Width; deepest = Math.Max(deepest, 1 + Math.Min(Math.Min(x, l.Width - 1 - x), Math.Min(y, l.Height - 1 - y))); }
                Check($"{l.Id}: no holes ({bare} pixels belong to no piece, at most {deepest} px in from the rim)", deepest <= 2);
                int maxOut = 0; long sumIn = 0, nIn = 0, far = 0;
                for (int i = 0; i < re.D.Length; i++)
                {
                    if ((i & 3) == 3 || !covered[i / 4] || l.IsCutOut && orig.D[i / 4 * 4 + 3] == 0) continue;      // drawn where a face is see-through: never seen
                    int e = Math.Abs(re.D[i] - ed.D[i]);
                    if (ed.D[i] != orig.D[i]) { sumIn += e; nIn++; }
                    else { if (e > maxOut) maxOut = e; if (e > 24) far++; }
                }
                double avg = nIn == 0 ? 99 : (double)sumIn / nIn;
                L($"      drawn area: average error {avg:0.00} of 255; undrawn area: worst error {maxOut}, values off by more than 24: {far}");
                Check($"{l.Id}: cut pieces put back together match the drawing", lossy ? avg < 6 && far < re.D.Length / 400 : avg == 0 && maxOut == 0);
                if (l.Id == "face-p_ex100")
                {
                    var scr = Path.Combine(work, "face.png"); ed.SavePng(scr);
                    proj.Import(l, orig, scr, L);
                }
                if (l.Id == "tt32-teal")
                {
                    var scr = Path.Combine(work, "scribble.png"); ed.SavePng(scr);
                    proj.Import(l, orig, scr, L);
                    // transparent layer on its own
                    using (var bm = new Bitmap(l.Width, l.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(bm)) g.FillRectangle(Brushes.Lime, 1400, 1400, 100, 100);
                        var tp = Path.Combine(work, "layer.png"); bm.Save(tp);
                        var c = Stitcher.Cut(l, orig, Stitcher.Prepare(l, orig, Pic.Load(tp), null));
                        Check("a see-through layer on its own works (only what was drawn changes)", c.Files.Count == 1 && c.ChangedPixels == 10000);
                    }
                    Check("a cropped picture is turned away", Throws(() => Stitcher.Prepare(l, orig, new Pic(3056, 2000), null)));
                    Check("a half-size picture is accepted", Stitcher.Prepare(l, orig, ed.Resize(1528, 1528), null).W == l.Width);
                    File.WriteAllText(Path.Combine(work, "fake.png"), "not a picture");
                    Check("a file that isn't a picture is turned away", Throws(() => Pic.Load(Path.Combine(work, "fake.png"))));
                }
            }

            var egg = Blob(300, 420); var white = new Pic(egg.W, egg.H); for (int i = 0; i < egg.D.Length; i += 4) { for (int c = 0; c < 3; c++) white.D[i + c] = egg.D[i + 3] == 0 ? (byte)255 : egg.D[i + c]; white.D[i + 3] = 255; }
            var cutOut = FaceMaker.CutOut(white); Check($"a plain white background is cut away by itself ({cutOut.W}x{cutOut.H})", Math.Abs(cutOut.W - 300) <= 2 && Math.Abs(cutOut.H - 420) <= 2 && cutOut.D[3] == 0 && cutOut.D[(cutOut.H / 2 * cutOut.W + cutOut.W / 2) * 4 + 3] == 255);
            var photo = new Pic(400, 300); var rnd = new Random(1); rnd.NextBytes(photo.D); for (int i = 3; i < photo.D.Length; i += 4) photo.D[i] = 255;
            var round = FaceMaker.CutOut(photo); Check("a photo becomes a round cut-out", round.W == 300 && round.H == 300 && round.D[3] == 0 && round.D[(150 * 300 + 150) * 4 + 3] == 255);
            // one picture on all of Riku's faces, and Riku's HUD picture lives in three game files
            var pict = Path.Combine(work, "some picture.png"); Blob(300, 420).SavePng(pict);
            var riku = Station.All.Where(l => l.Who == "Riku").ToList(); var put = FaceMaker.Put(proj, riku, new[] { pict }, Path.Combine(work, "mine"), null);
            Check($"one picture on all of Riku's faces ({put.Count})", put.Count == riku.Count && put.Count >= 2 && riku.All(l => proj.Has(l.Id)));
            Check("a picture made that way can be put in again without changing anything", riku.All(l => Pic.Load(proj.DrawingPath(l.Id)).D.AsSpan().SequenceEqual(Stitcher.Prepare(l, Stitcher.Render(l), Pic.Load(proj.DrawingPath(l.Id)), null).D)));
            int nb = Builder.Build(s, proj, L);
            var mod = Builder.OutDir(proj);
            var yml = File.ReadAllText(Path.Combine(mod, "mod.yml"));
            var files = Directory.GetFiles(mod, "*.dds", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(mod, f).Replace('\\', '/')).ToList();
            Check($"mod has {nb} textures, every one listed in mod.yml and no others", files.Count == nb && files.All(f => yml.Contains($"- name: {f}\n  method: copy\n  source:\n  - name: {f}\n")) && yml.Split("method: copy").Length - 1 == nb);
            var three = new[] { "P_EH000.a.us/-6", "P_EH000_LAST.a.us/-6", "P_EH000_SIDECAR.a.us/-0" }.Select(f => Path.Combine(mod, "remastered", "obj", f + ".dds")).ToList();
            Check("Riku's HUD face lands in all three of his files", three.All(File.Exists) && three.Select(Sha).Distinct().Count() == 1);
            Check("and every copy fits the game's own file", Station.All.Where(l => l.Also != null).All(l => l.Also.All(c => File.ReadAllBytes(l.OriginalPath(l.Pieces[0])).AsSpan(0, 128).SequenceEqual(File.ReadAllBytes(Path.Combine(App.Root, "cache", "remastered", c.Asset, $"-{c.Tex}.dds")).AsSpan(0, 128)))));
            var old = new Project { Name = "~selftest old" }; Directory.CreateDirectory(Project.Dir(old.Name)); File.Copy(pict, old.DrawingPath("hud-p_eh000_last")); old.Sources["hud-p_eh000_last"] = pict; old.Save();
            Check("a mod from v1.0 with only Riku's final fight keeps its drawing", Project.Load(old.Name).Has("hud-p_eh000")); Directory.Delete(Project.Dir(old.Name), true);
            Check("a party face lands at remastered/menu/shopface/p_ex100.bin/-0.dds", files.Contains("remastered/menu/shopface/p_ex100.bin/-0.dds"));
            var fake = Path.Combine(work, "fake openkh");
            Directory.CreateDirectory(Path.Combine(fake, "Apps")); File.WriteAllText(Path.Combine(fake, "Apps", "OpenKh.Command.IdxImg.exe"), "");
            var dest = Builder.Install(new Settings { OpenKhPath = fake }, proj);
            Check("mod lands in OpenKH's mods\\kh2", File.Exists(Path.Combine(dest, "mod.yml")) && Path.GetDirectoryName(dest) == Path.Combine(fake, "mods", "kh2"));
            Check("the original textures were never touched", before.All(kv => Sha(kv.Key) == kv.Value));
        }
        catch (Exception ex) { fails++; L("FAIL  " + ex); }
        finally
        {
            try { Directory.Delete(Project.Dir(proj.Name), true); } catch { }
            if (!a.Contains("--keep")) { try { Directory.Delete(work, true); Directory.Delete(Builder.OutDir(proj), true); } catch { } }
        }
        L($"{passed} passed"); L(fails == 0 ? "ALL PASSED" : $"{fails} FAILED");
        log.Dispose();
        return fails;
    }
}
