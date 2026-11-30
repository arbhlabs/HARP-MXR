using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using MixDock.Compat.Host;
using SkiaSharp;

namespace System.Windows.Forms
{
    /// <summary>A top-level layer drawn over the window: menus, drop-downs, tooltips. Not part of the WinForms API surface.</summary>
    public abstract class PopupControl : Control
    {
        internal bool AutoClose = true;
        internal Control? PopupOwner;
        internal PopupControl() { IsPopup = true; TabStop = false; SetStyle(ControlStyles.Selectable, false); SetSelfVisible(false); }
        internal virtual bool OnPopupKey(Keys k) => false;
        internal virtual void OnPopupClosed() { }
        /// <summary>Show at window coordinates (clamped inside the window).</summary>
        internal void ShowAt(Point windowPt)
        {
            var w = UiWindow.Primary; if (w == null) return;
            w.ShowPopup(this, windowPt);
        }
        internal virtual void ClosePopup()
        {
            var w = Window; if (w == null) return;
            w.RemoveLayer(this); SetSelfVisible(false); _window = null;
            OnPopupClosed();
        }
        internal bool IsShown => Window != null && SelfVisible;
    }

    // ---------------------------------------------------------------- items
    public class ToolStripItem : Component
    {
        private string _text = ""; private bool _enabled = true, _visible = true;
        public ToolStripItem() { }
        public ToolStripItem(string text) { _text = text; }
        public ToolStripItem(string text, Image? image, EventHandler? onClick) { _text = text; Image = image; if (onClick != null) Click += onClick; }
        public virtual string Text { get => _text; set { _text = value ?? ""; Owner?.Relayout(); } }
        public virtual bool Enabled { get => _enabled; set { _enabled = value; Owner?.Invalidate(); } }
        public bool Visible { get => _visible; set { _visible = value; Owner?.Relayout(); } }
        public object? Tag { get; set; }
        public string Name { get; set; } = "";
        public Image? Image { get; set; }
        public string? ToolTipText { get; set; }
        public Color ForeColor { get; set; } = Color.Empty;
        public Color BackColor { get; set; } = Color.Empty;
        public Font? Font { get; set; }
        public string? AccessibleName { get; set; }
        public ToolStripItemDisplayStyle DisplayStyle { get; set; } = ToolStripItemDisplayStyle.ImageAndText;
        public bool AutoSize { get; set; } = true;
        public virtual bool Available => _visible;
        public event EventHandler? Click;
        internal ToolStripDropDown? Owner;
        internal ToolStripItem? ParentItem;
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }
        protected virtual void OnClick(EventArgs e) => Click?.Invoke(this, e);
        internal virtual void Activate() { PerformClick(); }
    }

    public class ToolStripSeparator : ToolStripItem { public ToolStripSeparator() { } }

    public class ToolStripLabel : ToolStripItem { public ToolStripLabel() { } public ToolStripLabel(string t) : base(t) { } }

    public class ToolStripMenuItem : ToolStripItem
    {
        private bool _checked;
        public ToolStripMenuItem() { DropDownItems = new(this); }
        public ToolStripMenuItem(string text) : base(text) { DropDownItems = new(this); }
        public ToolStripMenuItem(string text, Image? image, EventHandler? onClick) : base(text, image, onClick) { DropDownItems = new(this); }
        public bool Checked { get => _checked; set { if (_checked == value) return; _checked = value; CheckedChanged?.Invoke(this, EventArgs.Empty); Owner?.Invalidate(); } }
        public CheckState CheckState { get => _checked ? CheckState.Checked : CheckState.Unchecked; set => Checked = value != CheckState.Unchecked; }
        public bool CheckOnClick { get; set; }
        public ToolStripItemCollection DropDownItems { get; }
        public bool HasDropDownItems => DropDownItems.Count > 0;
        public Keys ShortcutKeys { get; set; }
        public string ShortcutKeyDisplayString { get; set; } = "";
        public event EventHandler? CheckedChanged;
        protected override void OnClick(EventArgs e) { if (CheckOnClick) Checked = !Checked; base.OnClick(e); }
    }

    public class ToolStripItemCollection : IList<ToolStripItem>, IList
    {
        private readonly List<ToolStripItem> _l = new(); private readonly ToolStripDropDown? _owner; private readonly ToolStripMenuItem? _parent;
        internal ToolStripItemCollection(ToolStripDropDown owner) { _owner = owner; }
        internal ToolStripItemCollection(ToolStripMenuItem parent) { _parent = parent; }
        private void Attach(ToolStripItem i) { i.Owner = _owner; i.ParentItem = _parent; _owner?.Relayout(); }
        public int Count => _l.Count; public bool IsReadOnly => false; public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
        public ToolStripItem this[int i] { get => _l[i]; set { _l[i] = value; Attach(value); } }
        object? IList.this[int i] { get => _l[i]; set => this[i] = (ToolStripItem)value!; }
        public ToolStripItem? this[string name] => _l.FirstOrDefault(x => x.Name == name);
        public void Add(ToolStripItem i) { _l.Add(i); Attach(i); }
        public ToolStripItem Add(string text) { ToolStripItem i = text == "-" ? new ToolStripSeparator() : new ToolStripMenuItem(text); Add(i); return i; }
        public ToolStripItem Add(string text, Image? image) { var i = new ToolStripMenuItem(text, image, null); Add(i); return i; }
        public ToolStripItem Add(string text, Image? image, EventHandler? onClick) { var i = new ToolStripMenuItem(text, image, onClick); Add(i); return i; }
        public void AddRange(ToolStripItem[] items) { foreach (var i in items) Add(i); }
        int IList.Add(object? v) { Add((ToolStripItem)v!); return _l.Count - 1; }
        public void Insert(int index, ToolStripItem i) { _l.Insert(index, i); Attach(i); }
        void IList.Insert(int index, object? v) => Insert(index, (ToolStripItem)v!);
        public bool Remove(ToolStripItem i) { var r = _l.Remove(i); _owner?.Relayout(); return r; }
        void IList.Remove(object? v) => Remove((ToolStripItem)v!);
        public void RemoveAt(int i) { _l.RemoveAt(i); _owner?.Relayout(); }
        public void Clear() { _l.Clear(); _owner?.Relayout(); }
        public bool Contains(ToolStripItem i) => _l.Contains(i); bool IList.Contains(object? v) => v is ToolStripItem i && _l.Contains(i);
        public int IndexOf(ToolStripItem i) => _l.IndexOf(i); int IList.IndexOf(object? v) => v is ToolStripItem i ? _l.IndexOf(i) : -1;
        public void CopyTo(ToolStripItem[] a, int i) => _l.CopyTo(a, i); void ICollection.CopyTo(Array a, int i) => ((ICollection)_l).CopyTo(a, i);
        public IEnumerator<ToolStripItem> GetEnumerator() => _l.ToList().GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class ToolStripDropDownClosedEventArgs : EventArgs { public ToolStripDropDownCloseReason CloseReason { get; } public ToolStripDropDownClosedEventArgs(ToolStripDropDownCloseReason r) { CloseReason = r; } }
    public delegate void ToolStripDropDownClosedEventHandler(object? sender, ToolStripDropDownClosedEventArgs e);
    public class ToolStripItemClickedEventArgs : EventArgs { public ToolStripItem ClickedItem { get; } public ToolStripItemClickedEventArgs(ToolStripItem i) { ClickedItem = i; } }
    public delegate void ToolStripItemClickedEventHandler(object? sender, ToolStripItemClickedEventArgs e);

    /// <summary>A drop-down menu drawn as a popup layer: items, hover, check marks, one level of cascading submenus, keyboard navigation.</summary>
    public class ToolStripDropDown : PopupControl
    {
        private int _hot = -1; private ToolStripDropDown? _sub, _parentMenu; private ToolStripMenuItem? _subItem;
        private readonly List<(ToolStripItem item, int y, int h)> _rows = new();
        private ToolStripDropDownCloseReason _reason;
        public ToolStripDropDown() { Items = new(this); BackColor = Color.FromArgb(28, 32, 40); ForeColor = Color.FromArgb(232, 236, 242); Font = new Font(FontFamily.GenericSansSerif.Name, 9.5f); }
        public ToolStripItemCollection Items { get; }
        public bool ShowImageMargin { get; set; } = true;
        public bool ShowCheckMargin { get; set; }
        public bool AutoClose_ { get; set; } = true;
        public event ToolStripDropDownClosedEventHandler? Closed;
        public event ToolStripDropDownClosingEventHandler? Closing;
        public event CancelEventHandler? Opening;
        public event EventHandler? Opened;
        public event ToolStripItemClickedEventHandler? ItemClicked;
        protected override Size DefaultSize => new(120, 28);
        public Control? SourceControl => PopupOwner;
        public bool IsDropDownOpen => IsShown;

        // ---- layout
        internal void Relayout()
        {
            _rows.Clear(); int y = 4, w = 80; int rowH = Math.Max(26, (int)Math.Ceiling(Font.GetHeight()) + 12);
            foreach (var it in Items)
            {
                if (!it.Visible) continue;
                int h = it is ToolStripSeparator ? 9 : rowH;
                _rows.Add((it, y, h)); y += h;
                if (it is not ToolStripSeparator) w = Math.Max(w, TextRenderer.MeasureText(it.Text, it.Font ?? Font).Width + 54 + (it is ToolStripMenuItem { HasDropDownItems: true } ? 14 : 0));
            }
            SetBoundsInternal(Left, Top, Math.Max(w, MinWidth), y + 4);
            Invalidate();
        }
        internal int MinWidth = 0;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.None;
            using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, 0, 0, Width, Height);
            using (var edge = new Pen(Color.FromArgb(70, 78, 92))) g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            var hover = Color.FromArgb(Math.Min(255, BackColor.R + 28), Math.Min(255, BackColor.G + 28), Math.Min(255, BackColor.B + 30));
            for (int i = 0; i < _rows.Count; i++)
            {
                var (it, y, h) = _rows[i];
                if (it is ToolStripSeparator) { using var p = new Pen(Color.FromArgb(60, 68, 82)); g.DrawLine(p, 8, y + h / 2, Width - 9, y + h / 2); continue; }
                var fore = it.ForeColor != Color.Empty ? it.ForeColor : ForeColor;
                if (!it.Enabled) fore = Color.FromArgb(120, fore);
                if (i == _hot && it.Enabled) { using var hb = new SolidBrush(hover); g.FillRectangle(hb, 2, y, Width - 4, h); }
                if (it is ToolStripMenuItem mi)
                {
                    if (mi.Checked)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using var p = new Pen(fore, 1.8f); float cx = 15, cy = y + h / 2f;
                        g.DrawLines(p, new[] { new PointF(cx - 4, cy), new PointF(cx - 1, cy + 3.5f), new PointF(cx + 5, cy - 4) });
                        g.SmoothingMode = SmoothingMode.None;
                    }
                    if (mi.HasDropDownItems)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using var p = new Pen(fore, 1.5f); float cx = Width - 14, cy = y + h / 2f;
                        g.DrawLines(p, new[] { new PointF(cx - 2, cy - 4), new PointF(cx + 2, cy), new PointF(cx - 2, cy + 4) });
                        g.SmoothingMode = SmoothingMode.None;
                    }
                }
                TextRenderer.DrawText(g, it.Text, it.Font ?? Font, new Rectangle(30, y, Width - 44, h), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }

        private int RowAt(int y) { for (int i = 0; i < _rows.Count; i++) if (y >= _rows[i].y && y < _rows[i].y + _rows[i].h && _rows[i].item is not ToolStripSeparator) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int r = RowAt(e.Y); if (r == _hot) return;
            _hot = r; Invalidate();
            CloseSub();
            if (r >= 0 && _rows[r].item is ToolStripMenuItem { HasDropDownItems: true, Enabled: true } mi) OpenSub(r, mi);
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_sub == null) { _hot = -1; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int r = RowAt(e.Y); if (r < 0) return;
            Activate(r);
        }
        private void Activate(int r)
        {
            var it = _rows[r].item; if (!it.Enabled) return;
            if (it is ToolStripMenuItem { HasDropDownItems: true } mi) { if (_sub == null) OpenSub(r, mi); return; }
            RootMenu()._reason = ToolStripDropDownCloseReason.ItemClicked;
            var root = RootMenu(); root.ClosePopup();
            root.ItemClicked?.Invoke(root, new ToolStripItemClickedEventArgs(it));
            it.Activate();
        }
        private ToolStripDropDown RootMenu() { var m = this; while (m._parentMenu != null) m = m._parentMenu; return m; }

        private void OpenSub(int row, ToolStripMenuItem mi)
        {
            var sub = new ToolStripDropDown { BackColor = BackColor, ForeColor = ForeColor, Font = Font, _parentMenu = this };
            foreach (var it in mi.DropDownItems) sub.Items.Add(it);
            // items keep their owner pointer to the submenu while it is shown
            sub.Relayout();
            var o = ClientScreenOrigin();
            _sub = sub; _subItem = mi;
            sub.ShowAt(new Point(o.X + Width - 2, o.Y + _rows[row].y - 4));
        }
        private void CloseSub() { var s = _sub; _sub = null; _subItem = null; if (s != null) { s.CloseSub(); s.ClosePopup(); s.Dispose(); } }

        internal override void ClosePopup()
        {
            CloseSub();
            bool wasShown = IsShown;
            base.ClosePopup();
            if (_parentMenu == null && wasShown)
            {
                var r = _reason; _reason = ToolStripDropDownCloseReason.AppClicked;
                Closing?.Invoke(this, new ToolStripDropDownClosingEventArgs(r));
                Closed?.Invoke(this, new ToolStripDropDownClosedEventArgs(r));
            }
        }
        internal override bool OnPopupKey(Keys k)
        {
            // the innermost open submenu gets the key
            if (_sub != null) { if (_sub.OnPopupKey(k)) return true; if ((k & Keys.KeyCode) == Keys.Left) { CloseSub(); return true; } }
            int n = _rows.Count; if (n == 0) return false;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: _reason = ToolStripDropDownCloseReason.Keyboard; if (_parentMenu != null) { _parentMenu.CloseSub(); } else ClosePopup(); return true;
                case Keys.Down: Move(1); return true;
                case Keys.Up: Move(-1); return true;
                case Keys.Right: if (_hot >= 0 && _rows[_hot].item is ToolStripMenuItem { HasDropDownItems: true } mi) { OpenSub(_hot, mi); _sub?.Move(1); } return true;
                case Keys.Return: case Keys.Space: if (_hot >= 0) Activate(_hot); return true;
            }
            return true;
        }
        private void Move(int d)
        {
            int n = _rows.Count; if (n == 0) return; int i = _hot;
            for (int t = 0; t < n; t++) { i = ((i < 0 ? (d > 0 ? -1 : n) : i) + d + n) % n; if (_rows[i].item is not ToolStripSeparator && _rows[i].item.Enabled) break; }
            _hot = i; Invalidate();
        }

        // ---- show
        public void Show(Point screenPt) => ShowAtPoint(screenPt);
        public void Show(int x, int y) => ShowAtPoint(new Point(x, y));
        public void Show(Control control, Point position) { PopupOwner = control; ShowAtPoint(control.PointToScreen(position)); }
        public void Show(Control control, int x, int y) => Show(control, new Point(x, y));
        public void Close() { if (IsShown) { _reason = ToolStripDropDownCloseReason.CloseCalled; ClosePopup(); } }
        public void Close(ToolStripDropDownCloseReason reason) { if (IsShown) { _reason = reason; ClosePopup(); } }
        private void ShowAtPoint(Point windowPt)
        {
            var ce = new CancelEventArgs(); Opening?.Invoke(this, ce); if (ce.Cancel) return;
            if (IsShown) ClosePopup();
            UiWindow.Primary?.CloseAllPopups();
            _hot = -1; Relayout(); ShowAt(windowPt);
            Opened?.Invoke(this, EventArgs.Empty);
        }
        protected override void Dispose(bool disposing) { if (disposing && IsShown) ClosePopup(); base.Dispose(disposing); }
    }

    public class ToolStripDropDownClosingEventArgs : CancelEventArgs { public ToolStripDropDownCloseReason CloseReason { get; } public ToolStripDropDownClosingEventArgs(ToolStripDropDownCloseReason r) { CloseReason = r; } }
    public delegate void ToolStripDropDownClosingEventHandler(object? sender, ToolStripDropDownClosingEventArgs e);

    public class ContextMenuStrip : ToolStripDropDown
    {
        public ContextMenuStrip() { }
        public ContextMenuStrip(IContainer c) { }
    }

    // ---------------------------------------------------------------- tooltips
    public class ToolTip : Component
    {
        private sealed class Entry { public ToolTip Tip = null!; public string Text = ""; }
        private static readonly ConditionalWeakTable<Control, Entry> Registry = new();
        public ToolTip() { }
        public ToolTip(IContainer c) { }
        public bool Active { get; set; } = true;
        public int InitialDelay { get; set; } = 500;
        public int AutoPopDelay { get; set; } = 5000;
        public int ReshowDelay { get; set; } = 100;
        public bool ShowAlways { get; set; }
        public bool IsBalloon { get; set; }
        public bool OwnerDraw { get; set; }
        public bool UseFading { get; set; }
        public bool UseAnimation { get; set; }
        public Color BackColor { get; set; } = Color.FromArgb(40, 46, 58);
        public Color ForeColor { get; set; } = Color.FromArgb(232, 236, 242);
        public string ToolTipTitle { get; set; } = "";
        public ToolTipIcon ToolTipIcon { get; set; }
        public void SetToolTip(Control control, string? caption)
        {
            Registry.Remove(control);
            if (!string.IsNullOrEmpty(caption)) Registry.Add(control, new Entry { Tip = this, Text = caption });
        }
        protected override void Dispose(bool disposing) { Active = false; base.Dispose(disposing); }
        public string GetToolTip(Control control) => Registry.TryGetValue(control, out var e) && e.Tip == this ? e.Text : "";
        internal static ToolTip? Find(Control c, out string? text)
        {
            if (Registry.TryGetValue(c, out var e)) { text = e.Text; return e.Tip; }
            text = null; return null;
        }
        internal PopupControl CreatePopup(string text) => new TipPopup(text, BackColor, ForeColor);

        private sealed class TipPopup : PopupControl
        {
            private readonly string _t; private readonly Color _bg, _fg; private readonly Font _f = new(FontFamily.GenericSansSerif.Name, 9f);
            public TipPopup(string text, Color bg, Color fg)
            {
                _t = text; _bg = bg; _fg = fg; AutoClose = false;
                var sz = TextRenderer.MeasureText(text, _f, new Size(360, 0), TextFormatFlags.WordBreak);
                SetBoundsInternal(0, 0, sz.Width + 14, sz.Height + 10);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                using var b = new SolidBrush(_bg); e.Graphics.FillRectangle(b, 0, 0, Width, Height);
                using var p = new Pen(Color.FromArgb(80, 90, 106)); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(e.Graphics, _t, _f, new Rectangle(7, 5, Width - 14, Height - 10), _fg, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
        }
    }
    public enum ToolTipIcon { None = 0, Info = 1, Warning = 2, Error = 3 }
}
