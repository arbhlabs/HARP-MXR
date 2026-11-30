using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using MixDock.Compat.Host;

namespace System.Windows.Forms
{
    /// <summary>Pixel-based vertical scrolling shared by the list widgets: thumb geometry, painting and drag.</summary>
    internal sealed class VScroll
    {
        public int Pos, Total, Page, ThumbGrab = -1, GrabStartPos;
        public const int W = 9;
        public int Max => Math.Max(0, Total - Page);
        public bool Needed => Total > Page && Page > 0;
        public void Set(int pos) { Pos = Math.Max(0, Math.Min(pos, Max)); }
        public Rectangle Thumb(int trackTop, int trackH, int x)
        {
            if (!Needed) return Rectangle.Empty;
            int th = Math.Max(24, (int)((long)trackH * Page / Total)), range = Math.Max(1, trackH - th);
            int ty = trackTop + (int)((long)Pos * range / Math.Max(1, Max));
            return new Rectangle(x, ty, W - 3, th);
        }
        public void Paint(Graphics g, int trackTop, int trackH, int x, Color back, bool active)
        {
            if (!Needed) return;
            var t = Thumb(trackTop, trackH, x);
            using var tb = new SolidBrush(Tint.Lift(back, .06f)); g.FillRectangle(tb, x - 2, trackTop, W, trackH);
            using var b = new SolidBrush(Tint.Lift(back, active ? .55f : .35f)); g.FillRectangle(b, t);
        }
        public void Drag(int y, int trackTop, int trackH)
        {
            int th = Math.Max(24, (int)((long)trackH * Page / Total)), range = Math.Max(1, trackH - th);
            Set(GrabStartPos + (int)((long)(y - ThumbGrab) * Max / range));
        }
    }

    public class ListControlBase : Control
    {
        internal VScroll Scroll = new(); internal int Updating;
        private string _display = "";
        public string DisplayMember { get => _display; set => _display = value ?? ""; }
        public string ValueMember { get; set; } = "";
        public bool FormattingEnabled { get; set; }
        public virtual string GetItemText(object? item)
        {
            if (item == null) return "";
            if (_display.Length > 0) { var p = item.GetType().GetProperty(_display, BindingFlags.Public | BindingFlags.Instance); if (p != null) return p.GetValue(item)?.ToString() ?? ""; }
            return item.ToString() ?? "";
        }
    }

    // ---------------------------------------------------------------- items collection shared by ListBox and ComboBox
    public class ObjectCollection : IList<object>, IList
    {
        private readonly List<object> _l = new(); private readonly Action _changed;
        internal ObjectCollection(Action changed) { _changed = changed; }
        public int Count => _l.Count; public bool IsReadOnly => false; public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
        public object this[int i] { get => _l[i]; set { _l[i] = value; _changed(); } }
        public int Add(object item) { _l.Add(item); _changed(); return _l.Count - 1; }
        void ICollection<object>.Add(object item) => Add(item);
        public void AddRange(object[] items) { _l.AddRange(items); _changed(); }
        public void AddRange(ObjectCollection items) { _l.AddRange(items._l); _changed(); }
        public void Insert(int i, object item) { _l.Insert(i, item); _changed(); }
        public void Remove(object item) { if (_l.Remove(item)) _changed(); }
        bool ICollection<object>.Remove(object item) { var r = _l.Remove(item); if (r) _changed(); return r; }
        public void RemoveAt(int i) { _l.RemoveAt(i); _changed(); }
        public void Clear() { if (_l.Count == 0) return; _l.Clear(); _changed(); }
        public bool Contains(object item) => _l.Contains(item);
        public int IndexOf(object item) { for (int i = 0; i < _l.Count; i++) if (Equals(_l[i], item)) return i; return -1; }
        public void CopyTo(object[] a, int i) => _l.CopyTo(a, i); void ICollection.CopyTo(Array a, int i) => ((ICollection)_l).CopyTo(a, i);
        public IEnumerator<object> GetEnumerator() => _l.ToList().GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // ---------------------------------------------------------------- ListBox
    public class ListBox : ListControlBase
    {
        private int _sel = -1; private int _itemH = 0; private bool _hotScroll;
        public ListBox() { Items = new ObjectCollection(OnItemsChanged); SetStyle(ControlStyles.Selectable, true); BackColor = Color.FromArgb(34, 34, 38); ForeColor = Color.FromArgb(245, 245, 247); }
        protected override Size DefaultSize => new(120, 96);
        public ObjectCollection Items { get; }
        public virtual DrawMode DrawMode { get; set; }
        public virtual SelectionMode SelectionMode { get; set; } = SelectionMode.One;
        public bool IntegralHeight { get; set; } = true;
        public bool HorizontalScrollbar { get; set; }
        public bool ScrollAlwaysVisible { get; set; }
        public bool Sorted { get; set; }
        public BorderStyle BorderStyle { get; set; } = BorderStyle.Fixed3D;
        public int ColumnWidth { get; set; }
        public int ItemHeight { get => _itemH > 0 ? _itemH : (int)Math.Ceiling(Font.GetHeight()) + 4; set { _itemH = value; Invalidate(); } }
        public int TopIndex { get => Scroll.Pos / Math.Max(1, ItemHeight); set { Scroll.Set(value * ItemHeight); Invalidate(); } }
        public int SelectedIndex { get => _sel; set { if (value < -1 || value >= Items.Count) value = -1; if (_sel == value) return; _sel = value; EnsureVisible(value); OnSelectedIndexChanged(EventArgs.Empty); Invalidate(); } }
        public object? SelectedItem { get => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null; set { SelectedIndex = value == null ? -1 : Items.IndexOf(value); } }
        public object? SelectedValue { get => SelectedItem; set => SelectedItem = value; }
        public SelectedObjectCollection SelectedItems => new(this);
        public SelectedIndexCollection SelectedIndices => new(this);
        public event EventHandler? SelectedIndexChanged, SelectedValueChanged;
        public event DrawItemEventHandler? DrawItem;
        public event MeasureItemEventHandler? MeasureItem;
        public void BeginUpdate() => Updating++;
        public void EndUpdate() { if (Updating > 0) Updating--; if (Updating == 0) { OnItemsChanged(); } }
        public void ClearSelected() => SelectedIndex = -1;
        public void SetSelected(int i, bool v) { if (v) SelectedIndex = i; else if (_sel == i) SelectedIndex = -1; }
        public bool GetSelected(int i) => i == _sel;
        public int IndexFromPoint(Point p) => IndexFromPoint(p.X, p.Y);
        public int IndexFromPoint(int x, int y) { int i = (y + Scroll.Pos) / Math.Max(1, ItemHeight); return y >= 0 && i >= 0 && i < Items.Count ? i : -1; }
        public Rectangle GetItemRectangle(int i) => new(0, i * ItemHeight - Scroll.Pos, Width - (Scroll.Needed ? VScroll.W : 0), ItemHeight);
        public int FindString(string s) { for (int i = 0; i < Items.Count; i++) if (GetItemText(Items[i]).StartsWith(s, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        public int FindStringExact(string s) { for (int i = 0; i < Items.Count; i++) if (string.Equals(GetItemText(Items[i]), s, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        protected virtual void OnSelectedIndexChanged(EventArgs e) { SelectedIndexChanged?.Invoke(this, e); SelectedValueChanged?.Invoke(this, e); }
        protected virtual void OnDrawItem(DrawItemEventArgs e) => DrawItem?.Invoke(this, e);
        protected virtual void OnMeasureItem(MeasureItemEventArgs e) => MeasureItem?.Invoke(this, e);
        private void OnItemsChanged()
        {
            if (Updating > 0) return;
            if (_sel >= Items.Count) _sel = Items.Count - 1;
            Scroll.Total = Items.Count * ItemHeight; Scroll.Page = Height - 2; Scroll.Set(Scroll.Pos); Invalidate();
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); OnItemsChanged(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); OnItemsChanged(); }
        private void EnsureVisible(int i)
        {
            if (i < 0) return; int top = i * ItemHeight; Scroll.Total = Items.Count * ItemHeight; Scroll.Page = Height - 2;
            if (top < Scroll.Pos) Scroll.Set(top); else if (top + ItemHeight > Scroll.Pos + Scroll.Page) Scroll.Set(top + ItemHeight - Scroll.Page);
        }
        internal override bool ConsumesWheel => Scroll.Needed;
        protected override bool IsInputKey(Keys k) => (k & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End;
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Scroll.Needed) { Scroll.Set(Scroll.Pos - Math.Sign(e.Delta) * ItemHeight * 3); Invalidate(); if (e is HandledMouseEventArgs h) h.Handled = true; } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            if (Scroll.Needed && e.X >= Width - VScroll.W - 1) { var t = Scroll.Thumb(1, Height - 2, Width - VScroll.W); if (t.Contains(e.Location)) { Scroll.ThumbGrab = e.Y; Scroll.GrabStartPos = Scroll.Pos; Capture = true; } else { Scroll.Set(Scroll.Pos + (e.Y < t.Y ? -Scroll.Page : Scroll.Page)); Invalidate(); } return; }
            int i = IndexFromPoint(e.X, e.Y); if (i >= 0) SelectedIndex = i;
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Scroll.ThumbGrab >= 0) { Scroll.Drag(e.Y, 1, Height - 2); Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (Scroll.ThumbGrab >= 0) { Scroll.ThumbGrab = -1; Capture = false; Invalidate(); } }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled || Items.Count == 0) return;
            int page = Math.Max(1, Scroll.Page / Math.Max(1, ItemHeight)); int i = _sel < 0 ? 0 : _sel;
            switch (e.KeyCode) { case Keys.Down: i = _sel < 0 ? 0 : i + 1; break; case Keys.Up: i = i - 1; break; case Keys.PageDown: i += page; break; case Keys.PageUp: i -= page; break; case Keys.Home: i = 0; break; case Keys.End: i = Items.Count - 1; break; default: return; }
            SelectedIndex = Math.Clamp(i, 0, Items.Count - 1); e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            int ih = ItemHeight; Scroll.Total = Items.Count * ih; Scroll.Page = Height - 2;
            int first = Scroll.Pos / ih, w = Width - (Scroll.Needed ? VScroll.W : 0);
            var st = g.Save(); g.IntersectClip(new Rectangle(0, 0, w, Height));
            for (int i = first; i < Items.Count; i++)
            {
                int y = i * ih - Scroll.Pos; if (y >= Height) break;
                var r = new Rectangle(0, y, w, ih); bool sel = i == _sel;
                var state = (sel ? DrawItemState.Selected : DrawItemState.None) | (sel && Focused ? DrawItemState.Focus : 0);
                if (DrawMode != DrawMode.Normal) { OnDrawItem(new DrawItemEventArgs(g, Font, r, i, state, sel ? Tint.AccentInk : fore, sel ? Tint.Accent : back)); continue; }
                if (sel) { using var sb = new SolidBrush(Focused ? Tint.Accent : Tint.Mix(back, Tint.Accent, .5f)); g.FillRectangle(sb, r); }
                TextRenderer.DrawText(g, GetItemText(Items[i]), Font, new Rectangle(r.X + 4, r.Y, r.Width - 8, r.Height), sel ? Tint.AccentInk : fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
            g.Restore(st);
            Scroll.Paint(g, 1, Height - 2, Width - VScroll.W, back, Scroll.ThumbGrab >= 0);
            if (BorderStyle != BorderStyle.None) { using var p = new Pen(Focused ? Tint.Accent : Tint.Lift(back, .3f)); g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        }

        public class SelectedObjectCollection : IEnumerable<object>
        {
            private readonly ListBox _o; internal SelectedObjectCollection(ListBox o) { _o = o; }
            public int Count => _o._sel >= 0 ? 1 : 0; public object this[int i] => _o.SelectedItem!;
            public IEnumerator<object> GetEnumerator() { if (_o.SelectedItem is object x) yield return x; }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
        public class SelectedIndexCollection : IEnumerable<int>
        {
            private readonly ListBox _o; internal SelectedIndexCollection(ListBox o) { _o = o; }
            public int Count => _o._sel >= 0 ? 1 : 0; public int this[int i] => _o._sel;
            public IEnumerator<int> GetEnumerator() { if (_o._sel >= 0) yield return _o._sel; }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }

    // ---------------------------------------------------------------- ComboBox
    public class ComboBox : ListControlBase
    {
        private int _sel = -1; private ComboBoxStyle _style = ComboBoxStyle.DropDown; private ComboDropDown? _drop; private bool _hover; private string _text = "";
        private int _itemH = 0, _maxItems = 8, _dropH = 106;
        public ComboBox() { Items = new ObjectCollection(OnItemsChanged); SetStyle(ControlStyles.Selectable, true); BackColor = Color.FromArgb(34, 34, 38); ForeColor = Color.FromArgb(245, 245, 247); }
        protected override Size DefaultSize => new(121, 24);
        public ObjectCollection Items { get; }
        public ComboBoxStyle DropDownStyle { get => _style; set { _style = value; Invalidate(); } }
        public DrawMode DrawMode { get; set; }
        public FlatStyle FlatStyle { get; set; } = FlatStyle.Standard;
        public bool IntegralHeight { get; set; } = true;
        public int DropDownHeight { get => _dropH; set => _dropH = value; }
        public int DropDownWidth { get; set; }
        public int MaxDropDownItems { get => _maxItems; set => _maxItems = Math.Max(1, value); }
        public int ItemHeight { get => _itemH > 0 ? _itemH : (int)Math.Ceiling(Font.GetHeight()) + 4; set { _itemH = value; Invalidate(); } }
        public bool Sorted { get; set; }
        public bool DroppedDown { get => _drop != null; set { if (value) Open(); else CloseDrop(); } }
        public AutoCompleteMode AutoCompleteMode { get; set; }
        public AutoCompleteSource AutoCompleteSource { get; set; }
        public int SelectedIndex { get => _sel; set { if (value < -1 || value >= Items.Count) value = -1; if (_sel == value) return; _sel = value; _text = value >= 0 ? GetItemText(Items[value]) : ""; Invalidate(); OnSelectedIndexChanged(EventArgs.Empty); base.OnTextChanged(EventArgs.Empty); } }
        public object? SelectedItem { get => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null; set { SelectedIndex = value == null ? -1 : Items.IndexOf(value); } }
        public object? SelectedValue { get => SelectedItem; set => SelectedItem = value; }
        public string SelectedText { get => _sel >= 0 ? _text : ""; set { } }
        public int SelectionStart { get; set; }
        public int SelectionLength { get; set; }
        public override string Text { get => _style == ComboBoxStyle.DropDownList ? (_sel >= 0 ? _text : "") : _text; set { value ??= ""; int i = FindStringExact(value); if (i >= 0) SelectedIndex = i; else if (_style != ComboBoxStyle.DropDownList) { _text = value; _sel = -1; Invalidate(); } } }
        public event EventHandler? SelectedIndexChanged, SelectedValueChanged, SelectionChangeCommitted, DropDown, DropDownClosed, DropDownStyleChanged;
        public event DrawItemEventHandler? DrawItem;
        public event MeasureItemEventHandler? MeasureItem;
        public void BeginUpdate() => Updating++;
        public void EndUpdate() { if (Updating > 0) Updating--; if (Updating == 0) OnItemsChanged(); }
        public int FindString(string s) { for (int i = 0; i < Items.Count; i++) if (GetItemText(Items[i]).StartsWith(s, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        public int FindStringExact(string s) { for (int i = 0; i < Items.Count; i++) if (string.Equals(GetItemText(Items[i]), s, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        public void SelectAll() { }
        public void Select(int s, int l) { }
        protected virtual void OnSelectedIndexChanged(EventArgs e) { SelectedIndexChanged?.Invoke(this, e); SelectedValueChanged?.Invoke(this, e); }
        protected virtual void OnSelectionChangeCommitted(EventArgs e) => SelectionChangeCommitted?.Invoke(this, e);
        protected virtual void OnDropDown(EventArgs e) => DropDown?.Invoke(this, e);
        protected virtual void OnDropDownClosed(EventArgs e) => DropDownClosed?.Invoke(this, e);
        protected virtual void OnDrawItem(DrawItemEventArgs e) => DrawItem?.Invoke(this, e);
        protected virtual void OnMeasureItem(MeasureItemEventArgs e) => MeasureItem?.Invoke(this, e);
        private void OnItemsChanged()
        {
            if (Updating > 0) return;
            if (_sel >= Items.Count) { _sel = -1; _text = ""; }
            else if (_sel >= 0) _text = GetItemText(Items[_sel]);
            _drop?.Refresh2(); Invalidate();
        }
        internal void Commit(int index)
        {
            CloseDrop();
            if (index < 0 || index >= Items.Count) return;
            SelectedIndex = index; OnSelectionChangeCommitted(EventArgs.Empty);
        }
        internal void DrawRow(Graphics g, Rectangle r, int index, DrawItemState state, Color fore, Color back)
        {
            if (DrawMode != DrawMode.Normal) { OnDrawItem(new DrawItemEventArgs(g, Font, r, index, state, fore, back)); return; }
            bool sel = (state & DrawItemState.Selected) != 0 && (state & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(sel ? Tint.Accent : back)) g.FillRectangle(b, r);
            if (index >= 0 && index < Items.Count) TextRenderer.DrawText(g, GetItemText(Items[index]), Font, new Rectangle(r.X + 5, r.Y, r.Width - 8, r.Height), sel ? Tint.AccentInk : fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void Open()
        {
            if (_drop != null || Items.Count == 0 || !Enabled) return;
            OnDropDown(EventArgs.Empty);
            _drop = new ComboDropDown(this);
            var o = ClientScreenOrigin(); _drop.PopupOwner = this;
            _drop.ShowAt(new Point(o.X, o.Y + Height - 1));
        }
        internal void CloseDrop() { var d = _drop; if (d == null) return; _drop = null; d.ClosePopup(); d.Dispose(); Invalidate(); OnDropDownClosed(EventArgs.Empty); }
        internal void DropClosedExternally() { if (_drop != null) { _drop = null; Invalidate(); OnDropDownClosed(EventArgs.Empty); } }

        protected override bool IsInputKey(Keys k) => (k & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End;
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { if (_drop != null) CloseDrop(); else Open(); } }
        internal override bool ConsumesWheel => false;
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (_drop == null && Focused && Items.Count > 0) { int i = Math.Clamp(_sel - Math.Sign(e.Delta), 0, Items.Count - 1); if (i != _sel) { SelectedIndex = i; OnSelectionChangeCommitted(EventArgs.Empty); } if (e is HandledMouseEventArgs h) h.Handled = true; } }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled) return;
            if (e.KeyCode is Keys.Space or Keys.F4 || (e.Alt && e.KeyCode == Keys.Down)) { Open(); e.Handled = true; return; }
            int i = _sel; int n = Items.Count; if (n == 0) return;
            switch (e.KeyCode) { case Keys.Down: i = Math.Min(n - 1, i + 1); break; case Keys.Up: i = Math.Max(0, i - 1); break; case Keys.Home: i = 0; break; case Keys.End: i = n - 1; break; default: return; }
            if (i != _sel) { SelectedIndex = i; OnSelectionChangeCommitted(EventArgs.Empty); }
            e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) CloseDrop(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            int aw = Math.Min(24, Height);
            var edit = new Rectangle(1, 1, Width - aw - 1, Height - 2);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            var st = g.Save(); g.IntersectClip(edit);
            if (DrawMode != DrawMode.Normal) OnDrawItem(new DrawItemEventArgs(g, Font, edit, _sel, DrawItemState.ComboBoxEdit | (Focused ? DrawItemState.Focus : 0) | (Enabled ? 0 : DrawItemState.Disabled), fore, back));
            else TextRenderer.DrawText(g, Text, Font, new Rectangle(edit.X + 5, edit.Y, edit.Width - 6, edit.Height), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            g.Restore(st);
            using (var ab = new SolidBrush(_hover && Enabled ? Tint.Lift(back, .1f) : back)) g.FillRectangle(ab, Width - aw, 0, aw, Height);
            using (var bp = new Pen(Focused || _drop != null ? Tint.Accent : Tint.Lift(back, .3f))) g.DrawRectangle(bp, 0, 0, Width - 1, Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var ch = new Pen(Enabled ? Tint.Disabled(ForeColor, back) : Tint.Disabled(fore, back), 1.5f);
            float x = Width - aw / 2f, y = Height / 2f;
            g.DrawLines(ch, new[] { new PointF(x - 4, y - 2), new PointF(x, y + 2), new PointF(x + 4, y - 2) });
        }
    }

    /// <summary>The drop-down list of a ComboBox, a popup layer.</summary>
    internal sealed class ComboDropDown : PopupControl
    {
        private readonly ComboBox _c; private int _hot; private readonly VScroll _sc = new(); private bool _closing;
        public ComboDropDown(ComboBox c)
        {
            _c = c; _hot = c.SelectedIndex; Font = c.Font; BackColor = c.BackColor;
            int ih = c.ItemHeight, n = c.Items.Count;
            int rows = Math.Min(n, c.MaxDropDownItems);
            int h = Math.Min(n * ih, c.DropDownHeight > 0 && c.DropDownHeight < rows * ih + 4 ? c.DropDownHeight : rows * ih) + 2;
            SetBoundsInternal(0, 0, Math.Max(c.DropDownWidth, c.Width), Math.Max(ih + 2, h));
            _sc.Page = Height - 2; _sc.Total = n * ih;
            if (_hot >= 0) { int top = _hot * ih; if (top + ih > _sc.Page) _sc.Set(top + ih - _sc.Page); }
        }
        internal void Refresh2() { _sc.Total = _c.Items.Count * _c.ItemHeight; _sc.Set(_sc.Pos); Invalidate(); }
        internal override void OnPopupClosed() { if (!_closing) { _closing = true; _c.DropClosedExternally(); } }
        internal override bool ConsumesWheel => true;
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); _sc.Set(_sc.Pos - Math.Sign(e.Delta) * _c.ItemHeight * 3); Invalidate(); if (e is HandledMouseEventArgs h) h.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = (e.Y - 1 + _sc.Pos) / _c.ItemHeight; if (i >= _c.Items.Count || e.X >= Width - (_sc.Needed ? VScroll.W : 0)) i = -1; if (i != _hot && !(e.X >= Width - VScroll.W && _sc.Needed)) { _hot = i; Invalidate(); } if (_sc.ThumbGrab >= 0) { _sc.Drag(e.Y, 1, Height - 2); Invalidate(); } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_sc.Needed && e.X >= Width - VScroll.W - 1) { var t = _sc.Thumb(1, Height - 2, Width - VScroll.W); if (t.Contains(e.Location)) { _sc.ThumbGrab = e.Y; _sc.GrabStartPos = _sc.Pos; Capture = true; } }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_sc.ThumbGrab >= 0) { _sc.ThumbGrab = -1; Capture = false; return; }
            if (e.X >= Width - VScroll.W - 1 && _sc.Needed) return;
            int i = (e.Y - 1 + _sc.Pos) / _c.ItemHeight;
            if (i >= 0 && i < _c.Items.Count) { _closing = true; _c.Commit(i); }
        }
        internal override bool OnPopupKey(Keys k)
        {
            int n = _c.Items.Count; if (n == 0) return true;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: _c.CloseDrop(); return true;
                case Keys.Down: _hot = Math.Min(n - 1, _hot + 1); EnsureVisible(); Invalidate(); return true;
                case Keys.Up: _hot = Math.Max(0, _hot - 1); EnsureVisible(); Invalidate(); return true;
                case Keys.Home: _hot = 0; EnsureVisible(); Invalidate(); return true;
                case Keys.End: _hot = n - 1; EnsureVisible(); Invalidate(); return true;
                case Keys.Return: _closing = true; _c.Commit(_hot); return true;
            }
            return true;
        }
        private void EnsureVisible() { int ih = _c.ItemHeight, top = _hot * ih; if (top < _sc.Pos) _sc.Set(top); else if (top + ih > _sc.Pos + _sc.Page) _sc.Set(top + ih - _sc.Page); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var back = _c.BackColor.A == 0 ? Color.Black : _c.BackColor;
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            int ih = _c.ItemHeight, first = _sc.Pos / ih, w = Width - 2 - (_sc.Needed ? VScroll.W : 0);
            var st = g.Save(); g.IntersectClip(new Rectangle(1, 1, w, Height - 2));
            for (int i = first; i < _c.Items.Count; i++)
            {
                int y = 1 + i * ih - _sc.Pos; if (y >= Height) break;
                var r = new Rectangle(1, y, w, ih);
                var state = i == _hot ? DrawItemState.Selected | DrawItemState.Focus : DrawItemState.None;
                _c.DrawRow(g, r, i, state, _c.ForeColor, back);
            }
            g.Restore(st);
            _sc.Paint(g, 1, Height - 2, Width - VScroll.W - 1, back, _sc.ThumbGrab >= 0);
            using var p = new Pen(Tint.Accent); g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }
}
