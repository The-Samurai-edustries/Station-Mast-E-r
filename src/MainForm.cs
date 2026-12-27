using System.Diagnostics;

namespace StationMaster;

public class MainForm : Form
{
    readonly Settings settings = Settings.Load();
    Project project;
    Station cur; Pic curOriginal;      // full-size original of the picked picture

    readonly ComboBox modBox = new() { Width = 200 };
    readonly ListView list = new()
    {
        Dock = DockStyle.Left, Width = 310, View = View.LargeIcon, MultiSelect = false, HideSelection = false, ShowGroups = true,
        BackColor = Color.White, ForeColor = Color.Black, BorderStyle = BorderStyle.None,
    };
    readonly ImageList thumbs = new() { ImageSize = new Size(112, 112), ColorDepth = ColorDepth.Depth32Bit };
    readonly PictureBox before = Box(), after = Box();
    readonly Label beforeLbl = Cap("Original"), afterLbl = Cap("Yours");
    readonly TextBox logBox = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White };
    readonly Label hint = new() { Dock = DockStyle.Top, Height = 24, ForeColor = Color.DimGray };
    readonly List<Control> busyLock = new();
    readonly Button getBtn, saveBtn, putBtn, clearBtn, modBtn, faceBtn;
    readonly CheckBox faceAll = new() { AutoSize = true, MaximumSize = new Size(186, 0), Margin = new Padding(5, 0, 3, 6) };
    bool busy;

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    static readonly Color Night = Color.FromArgb(24, 24, 32);

    public MainForm()
    {
        Text = "E-Dustries Station Mast-E-r: draw on KH2's stained glass and faces";
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(1180, 650);
        MinimumSize = new Size(960, 560);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        try { Icon = new Icon(Path.Combine(App.Root, "assets", "station-mast-e-r.ico")); } catch { }

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(6, 7, 6, 0), WrapContents = false };
        foreach (var p in Project.All()) modBox.Items.Add(p);
        modBox.Text = modBox.Items.Count > 0 ? (string)modBox.Items[0] : "My stained glass";
        modBox.Leave += (_, _) => LoadProject();
        modBox.SelectedIndexChanged += (_, _) => LoadProject();
        top.Controls.Add(new Label { Text = "Mod name:", AutoSize = true, Margin = new Padding(3, 5, 3, 0) });
        top.Controls.Add(modBox);
        getBtn = Btn("1. Get the glass from my game", (_, _) => GetGlass(), 230);
        top.Controls.Add(getBtn);
        top.Controls.Add(Btn("Settings...", (_, _) => ShowSettings(), 90));

        var side = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 206, FlowDirection = FlowDirection.TopDown, Padding = new Padding(8), WrapContents = false, AutoScroll = true };
        saveBtn = Btn("2. Save picture to draw on", (_, _) => SavePicture());
        putBtn = Btn("3. Put my drawing in...", (_, _) => ChooseDrawing());
        clearBtn = Btn("Back to original", (_, _) => ClearDrawing());
        modBtn = Btn("4. Send to OpenKH", (_, _) => SendToOpenKh());
        faceBtn = Btn("Use any picture as the face...", (_, _) => ChooseFace());
        side.Controls.Add(saveBtn);
        side.Controls.Add(Note("Draw on it in any paint program. Don't crop it or change its size. Save as PNG."));
        side.Controls.Add(putBtn);
        side.Controls.Add(Note("Or drag the PNG onto this window. When you save it again, it updates here by itself."));
        side.Controls.Add(faceBtn); side.Controls.Add(faceAll);
        side.Controls.Add(clearBtn);
        side.Controls.Add(new Label { Height = 6, Width = 10 });
        modBtn.Height = 40; modBtn.Font = new Font(Font, FontStyle.Bold);
        side.Controls.Add(modBtn);
        side.Controls.Add(Note("Makes the mod from all your drawings and opens OpenKH."));
        side.Controls.Add(Btn("Open my pictures folder", (_, _) => Open(PicturesDir)));

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 118, Padding = new Padding(6) };
        bottom.Controls.Add(logBox); bottom.Controls.Add(hint);

        thumbs.TransparentColor = Color.Empty;
        list.LargeImageList = thumbs;
        list.HandleCreated += (_, _) => SendMessage(list.Handle, 0x1035, IntPtr.Zero, (IntPtr)(168 << 16 | 142));   // LVM_SETICONSPACING: two columns
        list.SelectedIndexChanged += (_, _) => { if (list.SelectedItems.Count > 0) Pick((Station)list.SelectedItems[0].Tag); };

        var view = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Night, Padding = new Padding(8) };
        view.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); view.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        view.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); view.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        view.Controls.Add(beforeLbl, 0, 0); view.Controls.Add(afterLbl, 1, 0);
        view.Controls.Add(before, 0, 1); view.Controls.Add(after, 1, 1);

        Controls.Add(view); Controls.Add(list); Controls.Add(side); Controls.Add(bottom); Controls.Add(top);

        DragEnter += (_, e) => e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f?.Length > 0) { Activate(); BeginInvoke(() => PutIn(f[0])); } };
        Activated += (_, _) => CheckForNewSave();
        Shown += (_, _) => Start();
        var cli = Environment.GetCommandLineArgs(); string Arg(string n) => cli.SkipWhile(a => a != n).Skip(1).FirstOrDefault();
        if (Arg("--mod") is { } mod) modBox.Text = mod;
        if (Arg("--shot") is { } shot) Shown += async (_, _) =>      // --shot <png> [--mod name] [--pick id]: a picture of the window, then closes (for tests)
        {
            await Task.Delay(1500); while (busy) await Task.Delay(100);
            if (Arg("--pick") is { } id) foreach (ListViewItem it in list.Items) if (((Station)it.Tag).Id == id) { it.Selected = true; it.EnsureVisible(); }
            await Task.Delay(500); while (busy) await Task.Delay(100); await Task.Delay(300);
            using var b = new Bitmap(Width, Height); DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(shot); Close();
        };
    }

    static PictureBox Box() => new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Night };
    static Label Cap(string t) => new() { Text = t, Dock = DockStyle.Fill, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
    static Label Note(string t) => new() { Text = t, AutoSize = true, MaximumSize = new Size(186, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 2, 3, 10), Font = new Font("Segoe UI", 8.5f) };
    Button Btn(string t, EventHandler h, int w = 186)
    {
        var b = new Button { Text = t, Width = w, Height = 30, TextAlign = ContentAlignment.MiddleLeft };
        b.Click += h; busyLock.Add(b); return b;
    }
    void Log(string s)
    {
        if (InvokeRequired) { BeginInvoke(() => Log(s)); return; }
        logBox.AppendText($"{DateTime.Now:h:mm:ss tt}  {s}\r\n");
    }

    async void Busy(string what, Action work, Action after = null)
    {
        if (busy) return;
        busy = true; list.Enabled = modBox.Enabled = false;
        foreach (var c in busyLock) c.Enabled = false;
        UseWaitCursor = true;
        if (what != null) Log(what + "...");
        bool ok = false;
        try { await Task.Run(work); ok = true; }
        catch (Exception ex) { Log("PROBLEM: " + ex.Message); MessageBox.Show(this, ex.Message, "Station Mast-E-r", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        busy = false; list.Enabled = modBox.Enabled = true; UseWaitCursor = false;
        foreach (var c in busyLock) c.Enabled = true;
        RefreshButtons();
        if (ok) try { after?.Invoke(); } catch (Exception ex) { Log("PROBLEM: " + ex.Message); }
    }

    string PicturesDir
    {
        get
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Station Mast-E-r");
            Directory.CreateDirectory(d); return d;
        }
    }
    static void Open(string path) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });

    // ---------- start ----------
    void Start()
    {
        LoadProject();
        Busy("Looking for the game and OpenKH", () =>
        {
            settings.AutoDetect(); settings.Save();
            Log("Game: " + (Settings.IsGame(settings.GamePath) ? settings.GamePath : "NOT FOUND (press Settings...)"));
            Log("OpenKH: " + (Settings.IsOpenKh(settings.OpenKhPath) ? settings.OpenKhPath : "NOT FOUND (press Settings...). You need OpenKH, set up for KH2."));
            Extractor.MakeThumbs(Log);
        }, FillList);
    }

    void FillList()
    {
        list.BeginUpdate();
        list.Items.Clear(); list.Groups.Clear(); thumbs.Images.Clear();
        var groups = new Dictionary<string, ListViewGroup>();
        ListViewGroup Group(Station l)
        {
            var n = l.IsFace ? l.Group ?? "Faces" : l.IsFloor ? "Floors" : "Windows"; if (groups.TryGetValue(n, out var g)) return g;
            list.Groups.Add(g = new ListViewGroup(n) { CollapsedState = n.StartsWith("HUD: Sora, ") ? ListViewGroupCollapsedState.Collapsed : ListViewGroupCollapsedState.Expanded }); return groups[n] = g;
        }
        foreach (var l in Station.All.Where(l => l.Available))
        {
            using (var ms = new MemoryStream(File.ReadAllBytes(l.ThumbPath))) using (var im = Image.FromStream(ms))
            {
                var sq = new Bitmap(112, 112);
                using (var g = Graphics.FromImage(sq))
                {
                    g.Clear(Night); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    double k = 112.0 / Math.Max(im.Width, im.Height); int w = (int)(im.Width * k), h = (int)(im.Height * k);
                    g.DrawImage(im, (112 - w) / 2, (112 - h) / 2, w, h);
                }
                thumbs.Images.Add(l.Id, sq);
            }
            list.Items.Add(new ListViewItem(l.Title, l.Id, Group(l)) { Tag = l });
        }
        list.EndUpdate();
        MarkDrawn();
        if (list.Items.Count == 0)
        {
            cur = null; SetImage(before, null); SetImage(after, null);
            hint.Text = "Start here: press \"1. Get the glass from my game\". It only reads your game. Nothing in it is changed.";
            Log("No glass yet: press button 1.");
        }
        else
        {
            list.Items[0].Selected = true; int missing = Station.All.Count(l => !l.Available);
            if (missing > 0) Log($"This version has {missing} more pictures (HUD faces for everyone). Press button 1 once to get them. Your drawings stay.");
        }
        RefreshButtons();
    }

    void MarkDrawn()
    {
        foreach (ListViewItem it in list.Items)
        {
            var l = (Station)it.Tag;
            it.Text = (project.Has(l.Id) ? "✔ " : "") + l.Title;
            it.ForeColor = project.Has(l.Id) ? Color.DarkGoldenrod : Color.Black;
        }
    }

    void RefreshButtons()
    {
        if (busy) return;
        saveBtn.Enabled = putBtn.Enabled = cur != null;
        faceBtn.Visible = cur is { IsCutOut: true }; int n = faceBtn.Visible ? AllOf(cur).Count : 0;
        faceAll.Visible = n > 1; if (n > 1) faceAll.Text = $"on all {n} {cur.Who} faces";
        clearBtn.Enabled = cur != null && project != null && project.Has(cur.Id);
        modBtn.Enabled = project != null && Station.All.Any(l => project.Has(l.Id));
        getBtn.Text = Station.All.All(l => l.Available) ? "1. Get the glass again" : "1. Get the glass from my game";
    }

    void LoadProject()
    {
        var n = App.SafeName(modBox.Text);
        if (project?.Name == n) return;
        project = Project.Load(n);
        MarkDrawn();
        if (cur != null) ShowAfter(null);
        RefreshButtons();
    }

    void Pick(Station l)
    {
        if (cur == l || busy) return;
        Pic o = null; Bitmap b = null;
        Busy(null, () => { o = Stitcher.Render(l); b = o.Thumb(1100); }, () =>
        {
            cur = l; curOriginal = o; SetImage(before, b);
            beforeLbl.Text = "Original: " + l.Title;
            ShowAfter(null);
            hint.Text = "Save the picture, draw on it, then drag it back onto this window. Original files are never changed.";
            CheckForNewSave();
        });
    }

    static void SetImage(PictureBox p, Image im) { var old = p.Image; p.Image = im; old?.Dispose(); }

    void ShowAfter(Pic pic)
    {
        if (cur == null) return;
        if (pic == null && project.Has(cur.Id)) pic = Pic.Load(project.DrawingPath(cur.Id));
        SetImage(after, pic?.Thumb(1100));
        afterLbl.Text = pic == null ? "Yours: drag your drawing here" : "Yours";
        RefreshButtons();
    }

    // ---------- the steps ----------
    void GetGlass() => Busy("Reading the stained glass out of your game (about half a minute)", () => Extractor.Extract(settings, Log), () =>
    {
        cur = null; FillList(); Log("Done. Pick a floor on the left.");
    });

    void SavePicture()
    {
        if (cur == null) return;
        using var d = new SaveFileDialog { Title = "Save the picture to draw on", Filter = "PNG picture|*.png", InitialDirectory = PicturesDir, FileName = cur.Id + ".png", OverwritePrompt = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var o = curOriginal; var f = d.FileName;
        Busy("Saving " + Path.GetFileName(f), () => o.SavePng(f), () =>
        {
            Log($"Saved {o.W} x {o.H}. Draw on it, keep that size, save as PNG, then drag it back here.");
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{f}\"") { UseShellExecute = true });
        });
    }

    void ChooseDrawing()
    {
        if (cur == null) return;
        using var d = new OpenFileDialog { Title = "Pick your drawing of: " + cur.Title, Filter = "Pictures|*.png;*.bmp;*.jpg;*.jpeg;*.tif;*.tiff|All files|*.*", InitialDirectory = PicturesDir };
        if (d.ShowDialog(this) == DialogResult.OK) PutIn(d.FileName);
    }

    void PutIn(string file)
    {
        if (cur == null) { Log("Pick a floor or window on the left first."); return; }
        // named after another picture? ask, so a green floor doesn't land on the blue one
        var stem = Path.GetFileNameWithoutExtension(file);
        bool Named(Station l) => stem.StartsWith(l.Id, StringComparison.OrdinalIgnoreCase) && !(stem.Length > l.Id.Length && (char.IsLetterOrDigit(stem[l.Id.Length]) || stem[l.Id.Length] == '_'));      // "hud-p_ex100_nm" isn't "hud-p_ex100"
        var other = Station.All.FirstOrDefault(l => l != cur && Named(l));
        if (cur.IsCutOut && other == null && !Named(cur) && SizeOf(file) is { } z && (z.Width != cur.Width || z.Height != cur.Height)) { PutFace(new[] { file }); return; }      // any other picture: make it a face
        if (other != null && !Named(cur)
            && MessageBox.Show(this, $"This file's name says it's for \"{other.Title}\", but you picked \"{cur.Title}\".\n\nPut it on \"{cur.Title}\" anyway?", "Station Mast-E-r", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var l = cur; var o = curOriginal; var p = project;
        (Pic pic, CutResult cut) r = default;
        if (l.IsCutOut && !(p.Sources.TryGetValue(l.Id, out var had) && had == file))      // the first time: a new face, or marks to lay on top?
        {
            p.OnTop.Remove(l.Id);
            try
            {
                var d = Pic.Load(file);
                if (d.SeeThrough && Stitcher.Covers(o, d) < 0.6)
                    switch (MessageBox.Show(this, "Most of this drawing is see-through.\n\nYes: it's marks to draw over the original face.\nNo: it's a whole new face, and the old one goes away.", "Station Mast-E-r", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question))
                    { case DialogResult.Yes: p.OnTop.Add(l.Id); break; case DialogResult.Cancel: return; }
            }
            catch (Exception) { }      // Import says what's wrong with it
        }
        Busy("Reading " + Path.GetFileName(file), () => r = p.Import(l, o, file, Log), () =>
        {
            if (cur == l) ShowAfter(r.pic);
            MarkDrawn();
            Log($"{l.Title}: your drawing changes {100.0 * r.cut.ChangedPixels / (l.Width * (long)l.Height):0.0}% of the picture ({r.cut.Files.Count} of {l.Pieces.Count} piece(s)).");
        });
    }

    static Size? SizeOf(string file) { try { using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var i = Image.FromStream(fs, false, false); return i.Size; } catch { return null; } }
    static List<Station> AllOf(Station l) => Station.All.Where(x => x.IsCutOut && x.Who == l.Who && x.Available).ToList();

    void ChooseFace()
    {
        if (cur is not { IsCutOut: true }) return;
        using var d = new OpenFileDialog { Title = cur.Slots.Count == 3 ? "Pick one picture, or three: normal, hurt, low HP (in that order by name)" : "Pick a picture for: " + cur.Title, Filter = "Pictures|*.png;*.bmp;*.jpg;*.jpeg;*.tif;*.tiff|All files|*.*", Multiselect = cur.Slots.Count == 3 };
        if (d.ShowDialog(this) == DialogResult.OK) PutFace(d.FileNames.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    /// Any picture, fitted into the face's spot(s), on this one or on all of this character's.
    void PutFace(string[] files)
    {
        var l = cur; var p = project; var to = faceAll.Visible && faceAll.Checked ? AllOf(l) : new List<Station> { l }; List<Station> done = null;
        if (files.Length != 1 && files.Length != l.Slots.Count) { MessageBox.Show(this, $"Pick one picture{(l.Slots.Count == 3 ? ", or three: normal, hurt and low HP" : "")}.", "Station Mast-E-r", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        int drawn = to.Count(x => p.Has(x.Id));
        if (to.Count > 1 && drawn > 0 && MessageBox.Show(this, $"{drawn} of {l.Who}'s faces already have a drawing in this mod. Replace them all?\n\nYour own picture files stay where they are.", "Station Mast-E-r", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var folder = Path.Combine(PicturesDir, p.Name);
        Busy($"Making {(to.Count == 1 ? "the face" : to.Count + " faces")} from {string.Join(", ", files.Select(Path.GetFileName))}", () => done = FaceMaker.Put(p, to, files, folder, Log), () =>
        {
            ShowAfter(null); MarkDrawn();
            Log($"{(done.Count == 1 ? done[0].Title + " has" : $"All {done.Count} of {l.Who}'s faces have")} your picture now{(files.Length == 1 && l.Slots.Count == 3 ? " (hurt and low HP are made from it)" : "")}. To change one by hand, draw on its PNG in {folder}; it updates here when you save.");
        });
    }

    /// The person saved their drawing again in the paint program: pick it up when they come back to this window.
    void CheckForNewSave()
    {
        if (busy || cur == null || project == null || !project.Has(cur.Id)) return;
        var src = project.Sources[cur.Id];
        if (!File.Exists(src)) return;
        var t = File.GetLastWriteTimeUtc(src);
        if (project.Stamps.TryGetValue(cur.Id, out var had) && had == t) return;
        project.Stamps[cur.Id] = t;     // one try per save, even if it fails
        Log("New save found: " + Path.GetFileName(src));
        PutIn(src);
    }

    void ClearDrawing()
    {
        if (cur == null) return;
        if (MessageBox.Show(this, $"Take your drawing off \"{cur.Title}\"?\n\nYour own PNG file stays where it is.", "Station Mast-E-r", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        project.Clear(cur.Id); ShowAfter(null); MarkDrawn(); RefreshButtons();
        Log($"{cur.Title}: back to the original. Press 4 again to update the mod.");
    }

    void SendToOpenKh()
    {
        var p = project;
        Busy("Making the mod", () => { Builder.Build(settings, p, Log); Log("Copied to " + Builder.Install(settings, p)); }, () =>
        {
            var mgr = Path.Combine(settings.OpenKhPath, "OpenKh.Tools.ModsManager.exe");
            if (!File.Exists(mgr)) mgr = Path.Combine(settings.OpenKhPath, "Apps", "OpenKh.Tools.ModsManager.exe");
            if (Process.GetProcessesByName("OpenKh.Tools.ModsManager").Length > 0)
                Log("OpenKH Mods Manager is already open: close it and open it again so it sees the mod.");
            else if (File.Exists(mgr)) { Process.Start(new ProcessStartInfo(mgr) { WorkingDirectory = Path.GetDirectoryName(mgr), UseShellExecute = true }); Log("Opening OpenKH Mods Manager..."); }
            Log($"In OpenKH: pick Kingdom Hearts II, tick \"{p.Name}\", then Build and Run.");
        });
    }

    void ShowSettings()
    {
        using var f = new SettingsForm(settings);
        if (f.ShowDialog(this) == DialogResult.OK) { settings.Save(); Log("Settings saved."); }
    }
}

public class SettingsForm : Form
{
    public SettingsForm(Settings s)
    {
        Text = "Station Mast-E-r settings"; Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(720, 170); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(8) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        TextBox Row(string label, string val, bool browse)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 0) });
            var tb = new TextBox { Text = val, Dock = DockStyle.Fill };
            t.Controls.Add(tb);
            if (browse)
            {
                var b = new Button { Text = "Browse...", Width = 86, Height = 27 };
                b.Click += (_, _) => { using var d = new FolderBrowserDialog(); if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.SelectedPath; };
                t.Controls.Add(b);
            }
            else t.Controls.Add(new Label());
            return tb;
        }
        var game = Row("KH HD 1.5+2.5 folder", s.GamePath, true);
        var kh = Row("OpenKH folder", s.OpenKhPath, true);
        var au = Row("Mod author name", s.Author, false);
        var ok = new Button { Text = "Save", Width = 86, Height = 27 };
        ok.Click += (_, _) =>
        {
            var g = game.Text.Trim(); var k = Settings.FixOpenKh(kh.Text.Trim());
            string bad = !Settings.IsGame(g) ? "That game folder has no \"Image\" folder in it. It should end in: KINGDOM HEARTS -HD 1.5+2.5 ReMIX-"
                       : k == null ? "That isn't an OpenKH folder. Pick the one with OpenKh.Tools.ModsManager.exe in it." : null;
            if (bad != null) { MessageBox.Show(this, bad, "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            s.GamePath = g; s.OpenKhPath = k; s.Author = au.Text.Trim(); DialogResult = DialogResult.OK;
        };
        t.Controls.Add(new Label()); t.Controls.Add(new Label()); t.Controls.Add(ok);
        AcceptButton = ok;
        Controls.Add(t);
    }
}
