using System.ComponentModel;
using System.Drawing;
using MixDock.Compat.Host;

namespace System.Windows.Forms
{
    // ---------------------------------------------------------------- MessageBox
    public static class MessageBox
    {
        public static DialogResult Show(string? text) => Show(null, text, "", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(string? text, string? caption) => Show(null, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(string? text, string? caption, MessageBoxButtons b) => Show(null, text, caption, b, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(string? text, string? caption, MessageBoxButtons b, MessageBoxIcon i) => Show(null, text, caption, b, i, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(string? text, string? caption, MessageBoxButtons b, MessageBoxIcon i, MessageBoxDefaultButton d) => Show(null, text, caption, b, i, d);
        public static DialogResult Show(IWin32Window? owner, string? text) => Show(owner, text, "", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(IWin32Window? owner, string? text, string? caption) => Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(IWin32Window? owner, string? text, string? caption, MessageBoxButtons b) => Show(owner, text, caption, b, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(IWin32Window? owner, string? text, string? caption, MessageBoxButtons b, MessageBoxIcon i) => Show(owner, text, caption, b, i, MessageBoxDefaultButton.Button1);
        public static DialogResult Show(string? text, string? caption, MessageBoxButtons b, MessageBoxIcon i, MessageBoxDefaultButton d, MessageBoxOptions o) => Show(null, text, caption, b, i, d);
        public static DialogResult Show(IWin32Window? owner, string? text, string? caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton def)
        {
            text ??= ""; caption ??= "";
            var labels = buttons switch
            {
                MessageBoxButtons.OK => new[] { ("OK", DialogResult.OK) },
                MessageBoxButtons.OKCancel => new[] { ("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel) },
                MessageBoxButtons.YesNo => new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No) },
                MessageBoxButtons.YesNoCancel => new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel) },
                MessageBoxButtons.RetryCancel => new[] { ("Retry", DialogResult.Retry), ("Cancel", DialogResult.Cancel) },
                MessageBoxButtons.AbortRetryIgnore => new[] { ("Abort", DialogResult.Abort), ("Retry", DialogResult.Retry), ("Ignore", DialogResult.Ignore) },
                _ => new[] { ("OK", DialogResult.OK) },
            };
            var f = new Form
            {
                Text = caption, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, BackColor = Color.FromArgb(0x15, 0x15, 0x17), ForeColor = Color.FromArgb(0xF5, 0xF5, 0xF7),
                Font = new Font(FontFamily.GenericSansSerif.Name, 10f), MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false,
            };
            int textW = 380; var sz = TextRenderer.MeasureText(text, f.Font, new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int iconW = icon == MessageBoxIcon.None ? 0 : 44;
            int bw = 92, gap = 8, btnRow = labels.Length * bw + (labels.Length - 1) * gap;
            int cw = Math.Max(btnRow + 32, iconW + 20 + Math.Min(textW, Math.Max(sz.Width, 180)) + 20), ch = Math.Max(sz.Height, iconW) + 24 + 24 + 36 + 12;
            f.ClientSize = new Size(cw, ch);
            if (icon != MessageBoxIcon.None) f.Controls.Add(new GlyphBox(icon) { Left = 20, Top = 20, Width = 32, Height = 32 });
            f.Controls.Add(new Label { Left = 20 + iconW, Top = 22, Width = cw - 40 - iconW, Height = Math.Max(sz.Height, 20), Text = text, ForeColor = f.ForeColor, AutoSize = false });
            int x = cw - 16 - btnRow; var btns = new List<Button>();
            foreach (var (t, r) in labels)
            {
                var b = new Button { Text = t, DialogResult = r, Left = x, Top = ch - 12 - 32, Width = bw, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(0x22, 0x22, 0x26), ForeColor = f.ForeColor };
                b.FlatAppearance.BorderColor = Color.FromArgb(0x38, 0x38, 0x3E); f.Controls.Add(b); btns.Add(b); x += bw + gap;
            }
            int di = def == MessageBoxDefaultButton.Button2 ? 1 : def == MessageBoxDefaultButton.Button3 ? 2 : 0; if (di >= btns.Count) di = 0;
            btns[di].BackColor = Tint.Accent; btns[di].ForeColor = Tint.AccentInk; btns[di].FlatAppearance.BorderColor = Tint.Accent; f.AcceptButton = btns[di];
            var cancel = btns.FirstOrDefault(b => b.DialogResult is DialogResult.Cancel or DialogResult.No or DialogResult.OK); if (labels.Length == 1 || labels.Any(l => l.Item2 == DialogResult.Cancel)) f.CancelButton = btns.First(b => b.DialogResult is DialogResult.Cancel or DialogResult.OK);
            var r2 = f.ShowDialog(owner);
            f.Dispose();
            return r2 == DialogResult.None ? labels[^1].Item2 == DialogResult.Cancel ? DialogResult.Cancel : labels[0].Item2 : r2;
        }
        private sealed class GlyphBox : Control
        {
            private readonly MessageBoxIcon _i; public GlyphBox(MessageBoxIcon i) { _i = i; SetStyle(ControlStyles.Selectable, false); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var c = _i switch { MessageBoxIcon.Error => Color.FromArgb(0xFF, 0x61, 0x59), MessageBoxIcon.Warning => Color.FromArgb(0xF5, 0xD0, 0x4A), MessageBoxIcon.Question => Tint.Accent, _ => Color.FromArgb(0x8C, 0xCB, 0xFF) };
                using var b = new SolidBrush(c); g.FillEllipse(b, 1, 1, Width - 3, Height - 3);
                string s = _i switch { MessageBoxIcon.Error => "×", MessageBoxIcon.Warning => "!", MessageBoxIcon.Question => "?", _ => "i" };
                using var f = new Font(FontFamily.GenericSansSerif.Name, 14f, FontStyle.Bold);
                TextRenderer.DrawText(g, s, f, ClientRectangle, Tint.AccentInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }

    // ---------------------------------------------------------------- common dialogs
    public abstract class CommonDialog : Component
    {
        public object? Tag { get; set; }
        public event EventHandler? HelpRequest;
        public abstract void Reset();
        protected abstract bool RunDialog(Form? owner);
        public DialogResult ShowDialog() => ShowDialog(null);
        public DialogResult ShowDialog(IWin32Window? owner) => RunDialog(owner as Form ?? (owner as Control)?.FindForm()) ? DialogResult.OK : DialogResult.Cancel;
    }

    public abstract class FileDialog : CommonDialog
    {
        internal static string LastDirectory = "";
        public string Title { get; set; } = "";
        public string Filter { get; set; } = "";
        public int FilterIndex { get; set; } = 1;
        public string InitialDirectory { get; set; } = "";
        public string FileName { get => _names.Length > 0 ? _names[0] : _typed; set { _typed = value ?? ""; _names = value is { Length: > 0 } ? new[] { value } : Array.Empty<string>(); } }
        public string[] FileNames { get => _names.ToArray(); }
        public string SafeFileName => Path.GetFileName(FileName);
        public string[] SafeFileNames => _names.Select(Path.GetFileName).ToArray()!;
        public string DefaultExt { get; set; } = "";
        public bool AddExtension { get; set; } = true;
        public bool CheckFileExists { get; set; }
        public bool CheckPathExists { get; set; } = true;
        public bool Multiselect { get; set; }
        public bool RestoreDirectory { get; set; }
        public bool ShowHelp { get; set; }
        public bool ValidateNames { get; set; } = true;
        public bool DereferenceLinks { get; set; } = true;
        public bool SupportMultiDottedExtensions { get; set; }
        public bool AutoUpgradeEnabled { get; set; } = true;
        public bool ShowPreview { get; set; }
        public event CancelEventHandler? FileOk;
        private string[] _names = Array.Empty<string>(); private string _typed = "";
        internal virtual bool IsSave => false;
        public override void Reset() { Title = Filter = InitialDirectory = DefaultExt = ""; FilterIndex = 1; _names = Array.Empty<string>(); _typed = ""; Multiselect = false; }
        internal void SetResult(string[] names) { _names = names; }
        internal bool RaiseFileOk() { var e = new CancelEventArgs(); FileOk?.Invoke(this, e); return !e.Cancel; }
        protected override bool RunDialog(Form? owner)
        {
            var dlg = new FileBrowserForm(this);
            try { return dlg.ShowDialog(owner) == DialogResult.OK; } finally { dlg.Dispose(); }
        }
    }
    public sealed class OpenFileDialog : FileDialog
    {
        public OpenFileDialog() { CheckFileExists = true; }
        public bool ReadOnlyChecked { get; set; }
        public bool ShowReadOnly { get; set; }
        public Stream OpenFile() => File.OpenRead(FileName);
    }
    public sealed class SaveFileDialog : FileDialog
    {
        public SaveFileDialog() { }
        public bool OverwritePrompt { get; set; } = true;
        public bool CreatePrompt { get; set; }
        internal override bool IsSave => true;
        public Stream OpenFile() => File.Create(FileName);
    }
    public sealed class FolderBrowserDialog : CommonDialog
    {
        public string SelectedPath { get; set; } = "";
        public string Description { get; set; } = "";
        public bool ShowNewFolderButton { get; set; } = true;
        public bool UseDescriptionForTitle { get; set; }
        public Environment.SpecialFolder RootFolder { get; set; }
        public override void Reset() { SelectedPath = Description = ""; }
        protected override bool RunDialog(Form? owner)
        {
            var d = new FileBrowserForm(this);
            try { return d.ShowDialog(owner) == DialogResult.OK; } finally { d.Dispose(); }
        }
    }

    /// <summary>The file / folder picker, drawn inside the window in the app's dark style.</summary>
    internal sealed class FileBrowserForm : Form
    {
        private readonly FileDialog? _fd; private readonly FolderBrowserDialog? _fb; private readonly bool _folderMode;
        private readonly TextBox _path = new(), _name = new(); private readonly ListView _list = new(); private readonly ComboBox _filters = new();
        private readonly Button _ok = new(), _cancel = new(), _up = new(), _home = new(), _new = new();
        private string _dir = ""; private readonly List<(string label, string[] patterns)> _filterList = new();
        private static readonly Color Bg = Color.FromArgb(0x15, 0x15, 0x17), Raised = Color.FromArgb(0x22, 0x22, 0x26), Fg = Color.FromArgb(0xF5, 0xF5, 0xF7), Edge = Color.FromArgb(0x38, 0x38, 0x3E);

        public FileBrowserForm(FileDialog fd) : this(fd, null) { }
        public FileBrowserForm(FolderBrowserDialog fb) : this(null, fb) { }
        private FileBrowserForm(FileDialog? fd, FolderBrowserDialog? fb)
        {
            _fd = fd; _fb = fb; _folderMode = fb != null;
            Text = fd != null ? (fd.Title.Length > 0 ? fd.Title : fd.IsSave ? "Save as" : "Open") : (fb!.UseDescriptionForTitle && fb.Description.Length > 0 ? fb.Description : "Choose a folder");
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; BackColor = Bg; ForeColor = Fg; Font = new Font(FontFamily.GenericSansSerif.Name, 9.5f);
            MinimizeBox = MaximizeBox = false; ShowInTaskbar = false; ClientSize = new Size(660, 470);

            Style(_up, "▲ Up", 12, 12, 70); Style(_home, "Home", 88, 12, 70); _up.Click += (_, _) => GoUp(); _home.Click += (_, _) => Navigate(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            _path.SetBounds(166, 12, 482, 28); StyleBox(_path); _path.KeyDown += (_, e) => { if (e.KeyCode == Keys.Return) { e.Handled = true; var p = _path.Text.Trim(); if (Directory.Exists(p)) Navigate(p); } };
            _list.SetBounds(12, 50, 636, 318); _list.View = View.Details; _list.FullRowSelect = true; _list.HideSelection = false; _list.BorderStyle = BorderStyle.FixedSingle;
            _list.BackColor = Bg; _list.ForeColor = Fg; _list.MultiSelect = fd?.Multiselect == true;
            _list.Columns.Add("Name", 380); _list.Columns.Add("Size", 90); _list.Columns.Add("Modified", 150);
            _list.SelectedIndexChanged += (_, _) => OnPick();
            _list.DoubleClick += (_, _) => Activate2();
            _list.ItemActivate += (_, _) => Activate2();
            var nl = new Label { Text = _folderMode ? "Folder" : "File name", Left = 12, Top = 380, Width = 90, Height = 28, ForeColor = Fg, TextAlign = ContentAlignment.MiddleLeft };
            _name.SetBounds(104, 380, 330, 28); StyleBox(_name); _name.KeyDown += (_, e) => { if (e.KeyCode == Keys.Return) { e.Handled = true; Accept(); } };
            _filters.SetBounds(444, 380, 204, 28); _filters.DropDownStyle = ComboBoxStyle.DropDownList; _filters.BackColor = Raised; _filters.ForeColor = Fg;
            ParseFilter(); _filters.SelectedIndexChanged += (_, _) => Fill();
            Style(_ok, fd != null && fd.IsSave ? "Save" : "OK", 456, 424, 94); Style(_cancel, "Cancel", 556, 424, 92);
            _ok.BackColor = Tint.Accent; _ok.ForeColor = Tint.AccentInk; _ok.FlatAppearance.BorderColor = Tint.Accent;
            _ok.Click += (_, _) => Accept(); _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; };
            if (_folderMode && fb!.ShowNewFolderButton) { Style(_new, "New folder", 12, 424, 110); _new.Click += (_, _) => MakeFolder(); Controls.Add(_new); }
            if (_folderMode && fb!.Description.Length > 0 && !fb.UseDescriptionForTitle) { Controls.Add(new Label { Text = fb.Description, Left = 132, Top = 424, Width = 310, Height = 32, ForeColor = Tint.Disabled(Fg, Bg) }); }
            Controls.AddRange(new Control[] { _up, _home, _path, _list, nl, _name, _ok, _cancel });
            if (!_folderMode) Controls.Add(_filters);
            AcceptButton = null; CancelButton = _cancel;

            string start = fd?.InitialDirectory ?? "";
            if (fd != null && fd.FileName.Length > 0 && Path.IsPathRooted(fd.FileName)) { start = Path.GetDirectoryName(fd.FileName) ?? start; _name.Text = Path.GetFileName(fd.FileName); }
            else if (fd != null) _name.Text = fd.FileName;
            if (fb != null && fb.SelectedPath.Length > 0 && Directory.Exists(fb.SelectedPath)) start = fb.SelectedPath;
            if (!Directory.Exists(start)) start = FileDialog.LastDirectory.Length > 0 && Directory.Exists(FileDialog.LastDirectory) ? FileDialog.LastDirectory : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!Directory.Exists(start)) start = Directory.GetCurrentDirectory();
            Navigate(start);
        }

        private static void Style(Button b, string text, int x, int y, int w)
        {
            b.Text = text; b.SetBounds(x, y, w, 32); b.FlatStyle = FlatStyle.Flat; b.BackColor = Raised; b.ForeColor = Fg; b.FlatAppearance.BorderColor = Edge;
        }
        private static void StyleBox(TextBox t) { t.BackColor = Raised; t.ForeColor = Fg; t.BorderStyle = BorderStyle.FixedSingle; }

        private void ParseFilter()
        {
            _filterList.Clear();
            var parts = (_fd?.Filter ?? "").Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2) _filterList.Add((parts[i], parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray()));
            if (_filterList.Count == 0) _filterList.Add(("All files", new[] { "*.*" }));
            foreach (var f in _filterList) _filters.Items.Add(f.label);
            _filters.SelectedIndex = Math.Clamp((_fd?.FilterIndex ?? 1) - 1, 0, _filterList.Count - 1);
        }
        private bool Matches(string file)
        {
            var pats = _filterList[Math.Max(0, _filters.SelectedIndex)].patterns;
            string n = Path.GetFileName(file);
            foreach (var p in pats)
            {
                if (p is "*" or "*.*") return true;
                if (p.StartsWith("*.") && n.EndsWith(p[1..], StringComparison.OrdinalIgnoreCase)) return true;
                if (!p.Contains('*') && string.Equals(n, p, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private void Navigate(string dir)
        {
            try { if (dir.Length > 0) dir = Path.GetFullPath(dir); } catch { return; }
            if (dir.Length > 0 && !Directory.Exists(dir)) return;
            _dir = dir; _path.Text = dir; if (dir.Length > 0) FileDialog.LastDirectory = dir; Fill();
        }
        private void GoUp() { var p = _dir.Length == 0 ? null : Directory.GetParent(_dir)?.FullName; Navigate(p ?? (OperatingSystem.IsWindows() ? "" : _dir)); }
        private void Fill()
        {
            _list.BeginUpdate(); _list.Items.Clear();
            try
            {
                if (_dir.Length == 0) { foreach (var d in Directory.GetLogicalDrives()) _list.Items.Add(new ListViewItem(new[] { d, "", "" }) { Tag = d }); }
                else
                {
                    foreach (var d in Directory.EnumerateDirectories(_dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        var n = Path.GetFileName(d); if (n.StartsWith('.')) continue;
                        _list.Items.Add(new ListViewItem(new[] { "[" + n + "]", "", Safe(() => Directory.GetLastWriteTime(d).ToString("yyyy-MM-dd HH:mm")) }) { Tag = d });
                    }
                    if (!_folderMode)
                        foreach (var f in Directory.EnumerateFiles(_dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                        {
                            var n = Path.GetFileName(f); if (n.StartsWith('.') || !Matches(f)) continue;
                            var fi = new FileInfo(f);
                            _list.Items.Add(new ListViewItem(new[] { n, Human(Safe(() => fi.Length)), Safe(() => fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm")) }) { Tag = f });
                        }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _list.Items.Add(new ListViewItem("(cannot read this folder)")); }
            _list.EndUpdate();
        }
        private static T Safe<T>(Func<T> f) { try { return f(); } catch { return default!; } }
        private static string Human(long b) => b < 1024 ? b + " B" : b < 1 << 20 ? (b / 1024.0).ToString("0.#") + " KB" : b < 1 << 30 ? (b / 1048576.0).ToString("0.#") + " MB" : (b / 1073741824.0).ToString("0.##") + " GB";
        private void OnPick()
        {
            var sel = _list.SelectedItems; if (sel.Count == 0) return;
            if (_folderMode) { if (sel[0].Tag is string d) _name.Text = Path.GetFileName(d.TrimEnd('/', '\\')); return; }
            var files = sel.Where(i => i.Tag is string p && File.Exists(p)).Select(i => Path.GetFileName((string)i.Tag!)).ToList();
            if (files.Count == 1) _name.Text = files[0]; else if (files.Count > 1) _name.Text = string.Join(" ", files.Select(f => "\"" + f + "\""));
        }
        private void Activate2()
        {
            if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string p) return;
            if (Directory.Exists(p)) { Navigate(p); return; }
            Accept();
        }
        private void MakeFolder()
        {
            if (_dir.Length == 0) return;
            string n = "New folder"; int i = 1; while (Directory.Exists(Path.Combine(_dir, n))) n = "New folder " + (++i);
            try { Directory.CreateDirectory(Path.Combine(_dir, n)); Fill(); } catch { }
        }
        private void Accept()
        {
            if (_folderMode)
            {
                string sel = _dir;
                if (_list.SelectedItems.Count > 0 && _list.SelectedItems[0].Tag is string d && Directory.Exists(d) && _name.Text.Length > 0) sel = d;
                if (_name.Text.Length > 0 && Directory.Exists(Path.Combine(_dir, _name.Text))) sel = Path.Combine(_dir, _name.Text);
                if (sel.Length == 0) return;
                _fb!.SelectedPath = sel; DialogResult = DialogResult.OK; return;
            }
            var fd = _fd!;
            var picked = new List<string>();
            if (fd.Multiselect && _list.SelectedItems.Count > 0) foreach (var it in _list.SelectedItems) { if (it.Tag is string f && File.Exists(f)) picked.Add(f); }
            if (picked.Count == 0)
            {
                string t = _name.Text.Trim().Trim('"'); if (t.Length == 0) return;
                string full = Path.IsPathRooted(t) ? t : Path.Combine(_dir, t);
                if (Directory.Exists(full)) { Navigate(full); _name.Text = ""; return; }
                if (fd.AddExtension && fd.DefaultExt.Length > 0 && Path.GetExtension(full).Length == 0) full += "." + fd.DefaultExt.TrimStart('.');
                if (!fd.IsSave && fd.CheckFileExists && !File.Exists(full)) { MessageBox.Show(this, "That file does not exist.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (fd.IsSave && File.Exists(full) && fd is SaveFileDialog { OverwritePrompt: true } && MessageBox.Show(this, Path.GetFileName(full) + " already exists. Replace it?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                picked.Add(full);
            }
            fd.SetResult(picked.ToArray());
            if (!fd.RaiseFileOk()) return;
            DialogResult = DialogResult.OK;
        }
    }
}
