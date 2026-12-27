using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace StationMaster;

// ---------- settings (same idea as Swap-E) ----------
public class Settings
{
    public string GamePath { get; set; } = "";
    public string OpenKhPath { get; set; } = "";
    public string Author { get; set; } = "Station Mast-E-r";

    static string FilePath => Path.Combine(App.Root, "settings.json");
    [System.Text.Json.Serialization.JsonIgnore]
    public string IdxImg => Path.Combine(OpenKhPath ?? "", "Apps", "OpenKh.Command.IdxImg.exe");
    public static Settings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new Settings();
    }
    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, App.Json));

    public static bool IsGame(string p) => !string.IsNullOrEmpty(p) && Directory.Exists(Path.Combine(p, "Image"));
    public static bool IsOpenKh(string p) => !string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, "Apps", "OpenKh.Command.IdxImg.exe"));

    public void AutoDetect()
    {
        if (!IsGame(GamePath))
            foreach (var lib in SteamLibraries())
            {
                var p = Path.Combine(lib, "steamapps", "common", "KINGDOM HEARTS -HD 1.5+2.5 ReMIX-");
                if (IsGame(p)) { GamePath = p; break; }
            }
        if (!IsOpenKh(OpenKhPath)) OpenKhPath = FindOpenKh() ?? OpenKhPath;
    }

    /// If the person picks openkh\Apps by mistake, climb to the right folder.
    public static string FixOpenKh(string p)
    {
        for (int i = 0; i < 3 && !string.IsNullOrEmpty(p); i++) { if (IsOpenKh(p)) return p; p = Path.GetDirectoryName(p); }
        return null;
    }

    static string FindOpenKh()
    {
        foreach (var p in Process.GetProcessesByName("OpenKh.Tools.ModsManager"))
            try { if (FixOpenKh(Path.GetDirectoryName(p.MainModule.FileName)) is string f) return f; } catch { }
        var roots = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments }.Select(Environment.GetFolderPath).ToList();
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        foreach (var r in roots) if (Search(r, 5) is string f) return f;
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            if (Search(d.RootDirectory.FullName, 2) is string f) return f;
        return null;
    }
    static string Search(string dir, int depth)
    {
        if (IsOpenKh(dir)) return dir;
        if (depth == 0) return null;
        try
        {
            foreach (var d in new DirectoryInfo(dir).GetDirectories())
            {
                if (d.Name.StartsWith('$') || d.Name == "Windows" || d.Name == "node_modules" || d.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                if (Search(d.FullName, depth - 1) is string f) return f;
            }
        }
        catch { }
        return null;
    }

    static IEnumerable<string> SteamLibraries()
    {
        var vdf = @"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf";
        var list = new List<string>();
        if (File.Exists(vdf))
            foreach (var line in File.ReadAllLines(vdf))
            {
                var t = line.Trim();
                if (t.StartsWith("\"path\"")) list.Add(t.Substring(6).Trim().Trim('"').Replace(@"\\", @"\"));
            }
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
            list.Add(Path.Combine(d.RootDirectory.FullName, "SteamLibrary"));
        return list.Distinct(StringComparer.OrdinalIgnoreCase);
    }
}

public static class App
{
    public static string Root = AppContext.BaseDirectory.TrimEnd('\\') is var b && Path.GetFileName(b).Equals("app", StringComparison.OrdinalIgnoreCase)
        ? Path.GetDirectoryName(b) : b;
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public static int Run(string exe, string args, string cwd, Action<string> log)
    {
        var psi = new ProcessStartInfo(exe, args)
        { WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(psi);
        var err = new StringBuilder();
        p.OutputDataReceived += (_, e) => { };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        p.WaitForExit();
        if (p.ExitCode != 0) log?.Invoke($"  {Path.GetFileName(exe)} exit {p.ExitCode}: {err.ToString().Trim()}");
        return p.ExitCode;
    }

    public static string SafeName(string s)
    {
        var n = string.Concat((s ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().Trim('.').Trim();
        return n.Length == 0 ? "My stained glass" : n;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateHardLink(string newFile, string existingFile, IntPtr reserved);
}

// ---------- where every piece sits ----------
public class Piece
{
    public int Tex { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }      // size on the big picture (a smaller texture is scaled up to this)
    public int H { get; set; }
}

public class Station
{
    public string Id { get; set; }
    public string Map { get; set; }
    public string Title { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public List<Piece> Pieces { get; set; }
    /// "face" for a party portrait; empty for stained glass
    public string Kind { get; set; }
    /// game file the textures belong to (portraits); stained glass uses map/{Map}.map
    public string Asset { get; set; }
    public string AssetPath => string.IsNullOrEmpty(Asset) ? $"map/{Map}.map" : Asset;
    public bool IsFace => Kind == "face";
    /// faces: heading in the list, whose face it is, where each face sits [x, y, w, h], "grey" / "dark" for black-and-white and shadow versions
    public string Group { get; set; }
    public string Who { get; set; }
    public List<int[]> Slots { get; set; }
    public string Tone { get; set; }
    /// other game files with exactly this picture: the mod gets a copy for each
    public List<Copy> Also { get; set; }
    public class Copy { public string Asset { get; set; } public int Tex { get; set; } }
    /// The picture has a see-through background, and a drawing may bring its own outline.
    public bool IsCutOut => Slots is { Count: > 0 };
    public bool IsFloor => Pieces.Count > 1;

    public static readonly List<Station> All = LoadAll();
    static List<Station> LoadAll()
    {
        using var s = typeof(Station).Assembly.GetManifestResourceStream("layouts.json");
        return JsonSerializer.Deserialize<List<Station>>(s, App.Json);
    }
    public string OriginalPath(Piece p) => Path.Combine(App.Root, "cache", "remastered", AssetPath.Replace('/', Path.DirectorySeparatorChar), $"-{p.Tex}.dds");
    public static readonly List<string> Assets = All.SelectMany(l => (l.Also ?? new()).Select(c => c.Asset).Prepend(l.AssetPath)).Distinct().ToList();
    public static int AssetCount => Assets.Count;
    public bool Available => Pieces.All(p => File.Exists(OriginalPath(p)));
    public string ThumbPath => Path.Combine(App.Root, "cache", "thumbs", Id + ".png");
}

// ---------- step 1: pull the textures out of the person's own game ----------
public static class Extractor
{
    public static int Extract(Settings s, Action<string> log)
    {
        if (!Settings.IsGame(s.GamePath)) throw new Exception("I can't find Kingdom Hearts HD 1.5+2.5. Press Settings and pick its folder.");
        if (!Settings.IsOpenKh(s.OpenKhPath)) throw new Exception(Builder.NoOpenKh);
        var wanted = new HashSet<string>(Station.Assets
            .Select(m => Convert.ToHexString(MD5.HashData(Encoding.ASCII.GetBytes(m)))));
        var cache = Path.Combine(App.Root, "cache");
        Directory.CreateDirectory(cache);
        var outDir = Path.Combine(cache, "new");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        int found = 0;
        foreach (var hed in Directory.GetFiles(Path.Combine(s.GamePath, "Image"), "kh2_*.hed", SearchOption.AllDirectories).OrderBy(f => f))
        {
            var data = File.ReadAllBytes(hed);
            using var keep = new MemoryStream(); int hits = 0;
            for (int i = 0; i + 0x20 <= data.Length; i += 0x20)
                if (wanted.Contains(Convert.ToHexString(data, i, 16))) { keep.Write(data, i, 0x20); hits++; }
            if (hits == 0) continue;
            log($"{Path.GetFileName(hed)}: {hits} file(s)");
            // Cut-down index + hardlinked pkg on the same drive: the extractor only touches our files, the game's are only read.
            var pkg = Path.ChangeExtension(hed, ".pkg");
            var tmp = Path.Combine(Path.GetPathRoot(pkg), "Station Mast-E-r temp " + Guid.NewGuid().ToString("N")[..6]);
            Directory.CreateDirectory(tmp);
            try
            {
                var tHed = Path.Combine(tmp, Path.GetFileName(hed));
                File.WriteAllBytes(tHed, keep.ToArray());
                if (!App.CreateHardLink(Path.Combine(tmp, Path.GetFileName(pkg)), pkg, IntPtr.Zero))
                    throw new Exception($"Couldn't hardlink {pkg} (error {Marshal.GetLastWin32Error()}).");
                App.Run(s.IdxImg, $"hed extract \"{tHed}\" -o \"{outDir}\"", Path.GetDirectoryName(s.IdxImg), log);
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
            found += hits;
        }
        var got = Path.Combine(outDir, "remastered");
        if (!Directory.Exists(got)) throw new Exception("Nothing came out of the game. Was the game just updated? Let Steam verify its files, then try again.");
        var dest = Path.Combine(cache, "remastered");
        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        Directory.Move(got, dest);
        Directory.Delete(outDir, true);
        var thumbs = Path.Combine(cache, "thumbs");
        if (Directory.Exists(thumbs)) Directory.Delete(thumbs, true);
        MakeThumbs(log);
        return found;
    }

    public static void MakeThumbs(Action<string> log)
    {
        foreach (var l in Station.All.Where(l => l.Available && !File.Exists(l.ThumbPath)))
        {
            log("Putting together: " + l.Title);
            Directory.CreateDirectory(Path.GetDirectoryName(l.ThumbPath));
            var big = Stitcher.Render(l); if (l.Slots is { Count: 3 }) big = big.Part(l.Slots[0]);      // Sora's three: show the first one, big
            using var t = big.Thumb(128);
            t.Save(l.ThumbPath, ImageFormat.Png);
        }
    }
}

// ---------- a mod in progress ----------
public class Project
{
    public string Name { get; set; }
    /// layout id -> the file the person dropped in (so it can be picked up again after they save it)
    public Dictionary<string, string> Sources { get; set; } = new();
    public Dictionary<string, DateTime> Stamps { get; set; } = new();
    /// faces whose drawing is a layer on top of the original (not a new face with its own outline)
    public HashSet<string> OnTop { get; set; } = new();

    public static string Dir(string name) => Path.Combine(App.Root, "projects", name);
    public string DrawingPath(string id) => Path.Combine(Dir(Name), id + ".png");
    public bool Has(string id) => Sources.ContainsKey(id) && File.Exists(DrawingPath(id));

    public static Project Load(string name)
    {
        var f = Path.Combine(Dir(name), "project.json");
        try
        {
            if (File.Exists(f))
            {
                var p = JsonSerializer.Deserialize<Project>(File.ReadAllText(f)); p.Name = name;
                // v1.0 had Riku's final fight as a picture of its own; now Riku's covers it
                if (p.Has("hud-p_eh000_last") && !p.Has("hud-p_eh000")) { File.Copy(p.DrawingPath("hud-p_eh000_last"), p.DrawingPath("hud-p_eh000"), true); p.Sources["hud-p_eh000"] = p.DrawingPath("hud-p_eh000"); }
                return p;
            }
        }
        catch { }
        return new Project { Name = name };
    }
    public void Save()
    {
        Directory.CreateDirectory(Dir(Name));
        File.WriteAllText(Path.Combine(Dir(Name), "project.json"), JsonSerializer.Serialize(this, App.Json));
    }
    public static IEnumerable<string> All() =>
        Directory.Exists(Path.Combine(App.Root, "projects"))
            ? Directory.GetDirectories(Path.Combine(App.Root, "projects")).Select(Path.GetFileName) : Enumerable.Empty<string>();

    /// Takes a drawing in. Returns the finished picture and what changed.
    public (Pic pic, CutResult cut) Import(Station l, Pic original, string file, Action<string> log)
    {
        var stamp = File.GetLastWriteTimeUtc(file);
        var pic = Stitcher.Prepare(l, original, Pic.Load(file), log, OnTop.Contains(l.Id));
        var cut = Stitcher.Cut(l, original, pic);
        if (cut.Files.Count == 0) throw new Exception("That picture looks exactly like the original: nothing has been drawn on it yet.");
        Directory.CreateDirectory(Dir(Name));
        pic.SavePng(DrawingPath(l.Id));
        Sources[l.Id] = file; Stamps[l.Id] = stamp;
        Save();
        return (pic, cut);
    }
    public void Clear(string id)
    {
        Sources.Remove(id); Stamps.Remove(id); OnTop.Remove(id);
        try { File.Delete(DrawingPath(id)); } catch { }
        Save();
    }
}

// ---------- last step: build the OpenKH mod, put it in OpenKH ----------
public static class Builder
{
    public const string NoOpenKh = "I can't find OpenKH. Press Settings and pick the OpenKH folder (the one with OpenKh.Tools.ModsManager.exe in it).";
    public static string OutDir(Project p) => Path.Combine(App.Root, "mods", p.Name);
    public static string ModFolder(Project p) => "Station Mast-E-r " + p.Name;

    public static int Build(Settings s, Project p, Action<string> log)
    {
        var outDir = OutDir(p);
        var tmp = outDir + ".building";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        var names = new List<string>(); var titles = new List<string>();
        foreach (var l in Station.All.Where(l => p.Has(l.Id)))
        {
            var original = Stitcher.Render(l);
            var cut = Stitcher.Cut(l, original, Stitcher.Prepare(l, original, Pic.Load(p.DrawingPath(l.Id)), log));
            foreach (var (tex, bytes) in cut.Files.OrderBy(k => k.Key))
            {
                var rel = $"remastered/{l.AssetPath}/-{tex}.dds";
                var f = Path.Combine(tmp, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllBytes(f, bytes); names.Add(rel);
                foreach (var c in l.Also ?? new())
                {
                    rel = $"remastered/{c.Asset}/-{c.Tex}.dds"; f = Path.Combine(tmp, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, bytes); names.Add(rel);
                }
            }
            titles.Add(l.Title);
            log($"{l.Title}: {cut.Files.Count} of {l.Pieces.Count} piece(s) changed");
        }
        if (names.Count == 0) { Directory.Delete(tmp, true); throw new Exception("Nothing drawn yet: drop a drawing in first."); }
        var sb = new StringBuilder();
        sb.Append($"title: \"{Esc(p.Name)}\"\noriginalAuthor: \"{Esc(s.Author)}\"\n");
        sb.Append($"description: \"Custom stained glass and portraits, made with E-Dustries Station Mast-E-r. Changed: {Esc(titles.Count > 12 ? string.Join(", ", titles.Take(12)) + $" and {titles.Count - 12} more" : string.Join(", ", titles))}\"\ngame: kh2\nassets:\n");
        foreach (var n in names) sb.Append($"- name: {n}\n  method: copy\n  source:\n  - name: {n}\n");
        File.WriteAllText(Path.Combine(tmp, "mod.yml"), sb.ToString());
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.Move(tmp, outDir);
        log($"Mod made: {names.Count} texture(s)");
        return names.Count;
    }

    public static string Install(Settings s, Project p)
    {
        if (!Settings.IsOpenKh(s.OpenKhPath)) throw new Exception(NoOpenKh);
        var dest = Path.Combine(s.OpenKhPath, "mods", "kh2", ModFolder(p));
        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        CopyDir(OutDir(p), dest);
        return dest;
    }
    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
