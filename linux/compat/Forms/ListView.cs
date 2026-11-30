using System.Collections;
using System.ComponentModel;
using System.Drawing;
using MixDock.Compat.Host;

namespace System.Windows.Forms
{
    public class ColumnHeader : Component
    {
        private int _width = 60; private string _text = "";
        public ColumnHeader() { }
        public ColumnHeader(string text) { _text = text; }
        public string Text { get => _text; set { _text = value; ListView?.Invalidate(); } }
        public int Width { get => _width; set { _width = Math.Max(0, value); ListView?.Invalidate(); } }
        public HorizontalAlignment TextAlign { get; set; }
        public object? Tag { get; set; }
        public string Name { get; set; } = "";
        public int Index => ListView?.Columns.IndexOf(this) ?? -1;
        public ListView? ListView { get; internal set; }
    }

    public class ListViewItem
    {
        public class ListViewSubItem
        {
            private string _text;
            internal ListViewItem? Owner;
            public ListViewSubItem() { _text = ""; }
            public ListViewSubItem(ListViewItem? owner, string? text) { Owner = owner; _text = text ?? ""; }
            public string Text { get => _text; set { _text = value ?? ""; Owner?.ListView?.Invalidate(); } }
            public object? Tag { get; set; }
            public Color ForeColor { get; set; } = Color.Empty;
            public Color BackColor { get; set; } = Color.Empty;
            public Font? Font { get; set; }
            public string Name { get; set; } = "";
            public Rectangle Bounds => Rectangle.Empty;
        }
        public class ListViewSubItemCollection : IList<ListViewSubItem>, IList
        {
            private readonly List<ListViewSubItem> _l = new(); private readonly ListViewItem _o;
            internal ListViewSubItemCollection(ListViewItem o) { _o = o; }
            public int Count => _l.Count; public bool IsReadOnly => false; public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
            public ListViewSubItem this[int i] { get => _l[i]; set { value.Owner = _o; _l[i] = value; _o.ListView?.Invalidate(); } }
            object? IList.this[int i] { get => _l[i]; set => this[i] = (ListViewSubItem)value!; }
            public ListViewSubItem Add(string text) { var s = new ListViewSubItem(_o, text); _l.Add(s); _o.ListView?.Invalidate(); return s; }
            public ListViewSubItem Add(ListViewSubItem s) { s.Owner = _o; _l.Add(s); _o.ListView?.Invalidate(); return s; }
            void ICollection<ListViewSubItem>.Add(ListViewSubItem s) => Add(s);
            int IList.Add(object? v) { Add((ListViewSubItem)v!); return _l.Count - 1; }
            public void AddRange(string[] items) { foreach (var i in items) _l.Add(new ListViewSubItem(_o, i)); _o.ListView?.Invalidate(); }
            public void Insert(int i, ListViewSubItem s) { s.Owner = _o; _l.Insert(i, s); }
            void IList.Insert(int i, object? v) => Insert(i, (ListViewSubItem)v!);
            public bool Remove(ListViewSubItem s) => _l.Remove(s); void IList.Remove(object? v) => Remove((ListViewSubItem)v!);
            public void RemoveAt(int i) => _l.RemoveAt(i); public void Clear() => _l.Clear();
            public bool Contains(ListViewSubItem s) => _l.Contains(s); bool IList.Contains(object? v) => v is ListViewSubItem s && _l.Contains(s);
            public int IndexOf(ListViewSubItem s) => _l.IndexOf(s); int IList.IndexOf(object? v) => v is ListViewSubItem s ? _l.IndexOf(s) : -1;
            public void CopyTo(ListViewSubItem[] a, int i) => _l.CopyTo(a, i); void ICollection.CopyTo(Array a, int i) => ((ICollection)_l).CopyTo(a, i);
            public IEnumerator<ListViewSubItem> GetEnumerator() => _l.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private bool _selected;
        public ListViewItem() { SubItems = new(this); SubItems.Add(""); }
        public ListViewItem(string? text) : this() { SubItems[0].Text = text ?? ""; }
        public ListViewItem(string[] items) : this() { if (items.Length > 0) SubItems[0].Text = items[0]; for (int i = 1; i < items.Length; i++) SubItems.Add(items[i]); }
        public ListViewItem(string[] items, int imageIndex) : this(items) { ImageIndex = imageIndex; }
        public string Text { get => SubItems[0].Text; set => SubItems[0].Text = value; }
        public ListViewSubItemCollection SubItems { get; }
        public object? Tag { get; set; }
        public string Name { get; set; } = "";
        public int ImageIndex { get; set; } = -1;
        public Color ForeColor { get; set; } = Color.Empty;
        public Color BackColor { get; set; } = Color.Empty;
        public Font? Font { get; set; }
        public bool Checked { get; set; }
        public ListView? ListView { get; internal set; }
        public int Index => ListView?.Items.IndexOf(this) ?? -1;
        public bool Selected { get => _selected; set { if (_selected == value) return; if (ListView != null) ListView.SetSelected(this, value); else _selected = value; } }
        internal void SetSelectedRaw(bool v) => _selected = v;
        public bool Focused { get => ListView?.FocusedItem == this; set { if (ListView != null && value) ListView.FocusedItem = this; } }
        public Rectangle Bounds => ListView?.GetItemRect(Index) ?? Rectangle.Empty;
        public void EnsureVisible() => ListView?.EnsureVisible(Index);
        public void Remove() => ListView?.Items.Remove(this);
        public override string ToString() => $"ListViewItem: {{{Text}}}";
    }

    public class ListViewItemCollection : IList<ListViewItem>, IList
    {
        private readonly List<ListViewItem> _l = new(); private readonly ListView _o;
        internal ListViewItemCollection(ListView o) { _o = o; }
        public int Count => _l.Count; public bool IsReadOnly => false; public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
        public ListViewItem this[int i] { get => _l[i]; set { _l[i] = value; value.ListView = _o; _o.ItemsChanged(); } }
        object? IList.this[int i] { get => _l[i]; set => this[i] = (ListViewItem)value!; }
        public ListViewItem Add(ListViewItem i) { _l.Add(i); i.ListView = _o; _o.ItemsChanged(); return i; }
        public ListViewItem Add(string text) => Add(new ListViewItem(text));
        void ICollection<ListViewItem>.Add(ListViewItem i) => Add(i);
        int IList.Add(object? v) { Add((ListViewItem)v!); return _l.Count - 1; }
        public void AddRange(ListViewItem[] items) { foreach (var i in items) { _l.Add(i); i.ListView = _o; } _o.ItemsChanged(); }
        public void Insert(int idx, ListViewItem i) { _l.Insert(idx, i); i.ListView = _o; _o.ItemsChanged(); }
        void IList.Insert(int i, object? v) => Insert(i, (ListViewItem)v!);
        public bool Remove(ListViewItem i) { bool r = _l.Remove(i); if (r) { i.ListView = null; _o.ItemsChanged(); } return r; }
        void IList.Remove(object? v) => Remove((ListViewItem)v!);
        public void RemoveAt(int i) { var it = _l[i]; _l.RemoveAt(i); it.ListView = null; _o.ItemsChanged(); }
        public void Clear() { foreach (var i in _l) i.ListView = null; _l.Clear(); _o.ItemsChanged(); }
        public bool Contains(ListViewItem i) => _l.Contains(i); bool IList.Contains(object? v) => v is ListViewItem i && _l.Contains(i);
        public int IndexOf(ListViewItem i) => _l.IndexOf(i); int IList.IndexOf(object? v) => v is ListViewItem i ? _l.IndexOf(i) : -1;
        public void CopyTo(ListViewItem[] a, int i) => _l.CopyTo(a, i); void ICollection.CopyTo(Array a, int i) => ((ICollection)_l).CopyTo(a, i);
        public IEnumerator<ListViewItem> GetEnumerator() => _l.ToList().GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        internal List<ListViewItem> Raw => _l;
    }

    public class ColumnHeaderCollection : IList<ColumnHeader>, IList
    {
        private readonly List<ColumnHeader> _l = new(); private readonly ListView _o;
        internal ColumnHeaderCollection(ListView o) { _o = o; }
        public int Count => _l.Count; public bool IsReadOnly => false; public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
        public ColumnHeader this[int i] { get => _l[i]; set { _l[i] = value; value.ListView = _o; _o.Invalidate(); } }
        object? IList.this[int i] { get => _l[i]; set => this[i] = (ColumnHeader)value!; }
        public ColumnHeader Add(string text, int width) { var c = new ColumnHeader(text) { Width = width }; Add(c); return c; }
        public ColumnHeader Add(string text) => Add(text, 60);
        public ColumnHeader Add(string text, int width, HorizontalAlignment a) { var c = Add(text, width); c.TextAlign = a; return c; }
        public void Add(ColumnHeader c) { _l.Add(c); c.ListView = _o; _o.Invalidate(); }
        int IList.Add(object? v) { Add((ColumnHeader)v!); return _l.Count - 1; }
        public void AddRange(ColumnHeader[] cs) { foreach (var c in cs) Add(c); }
        public void Insert(int i, ColumnHeader c) { _l.Insert(i, c); c.ListView = _o; _o.Invalidate(); }
        void IList.Insert(int i, object? v) => Insert(i, (ColumnHeader)v!);
        public bool Remove(ColumnHeader c) { var r = _l.Remove(c); _o.Invalidate(); return r; } void IList.Remove(object? v) => Remove((ColumnHeader)v!);
        public void RemoveAt(int i) { _l.RemoveAt(i); _o.Invalidate(); } public void Clear() { _l.Clear(); _o.Invalidate(); }
        public bool Contains(ColumnHeader c) => _l.Contains(c); bool IList.Contains(object? v) => v is ColumnHeader c && _l.Contains(c);
        public int IndexOf(ColumnHeader c) => _l.IndexOf(c); int IList.IndexOf(object? v) => v is ColumnHeader c ? _l.IndexOf(c) : -1;
        public void CopyTo(ColumnHeader[] a, int i) => _l.CopyTo(a, i); void ICollection.CopyTo(Array a, int i) => ((ICollection)_l).CopyTo(a, i);
        public IEnumerator<ColumnHeader> GetEnumerator() => _l.ToList().GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class DrawListViewColumnHeaderEventArgs : EventArgs
    {
        public Graphics Graphics { get; } public Rectangle Bounds { get; } public int ColumnIndex { get; } public ColumnHeader? Header { get; }
        public Color BackColor { get; } public Color ForeColor { get; } public Font? Font { get; } public bool DrawDefault { get; set; }
        public DrawListViewColumnHeaderEventArgs(Graphics g, Rectangle b, int i, ColumnHeader? h, ListViewItemStates s, Color fore, Color back, Font? f) { Graphics = g; Bounds = b; ColumnIndex = i; Header = h; ForeColor = fore; BackColor = back; Font = f; }
        public void DrawBackground() { using var br = new SolidBrush(BackColor); Graphics.FillRectangle(br, Bounds); }
        public void DrawText() => DrawText(TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        public void DrawText(TextFormatFlags f) { if (Header != null) TextRenderer.DrawText(Graphics, Header.Text, Font ?? SystemFonts.DefaultFont, Bounds, ForeColor, f); }
    }
    public delegate void DrawListViewColumnHeaderEventHandler(object? sender, DrawListViewColumnHeaderEventArgs e);
    public class DrawListViewItemEventArgs : EventArgs
    {
        public Graphics Graphics { get; } public ListViewItem Item { get; } public Rectangle Bounds { get; } public int ItemIndex { get; } public ListViewItemStates State { get; }
        public bool DrawDefault { get; set; }
        public DrawListViewItemEventArgs(Graphics g, ListViewItem item, Rectangle b, int i, ListViewItemStates s) { Graphics = g; Item = item; Bounds = b; ItemIndex = i; State = s; }
        public void DrawBackground() { }
        public void DrawText() { }
        public void DrawFocusRectangle() { }
    }
    public delegate void DrawListViewItemEventHandler(object? sender, DrawListViewItemEventArgs e);
    public class DrawListViewSubItemEventArgs : EventArgs
    {
        public Graphics Graphics { get; } public Rectangle Bounds { get; } public ListViewItem? Item { get; } public ListViewItem.ListViewSubItem? SubItem { get; }
        public int ItemIndex { get; } public int ColumnIndex { get; } public ColumnHeader? Header { get; } public ListViewItemStates ItemState { get; } public bool DrawDefault { get; set; }
        public DrawListViewSubItemEventArgs(Graphics g, Rectangle b, ListViewItem item, ListViewItem.ListViewSubItem sub, int itemIndex, int col, ColumnHeader? h, ListViewItemStates s) { Graphics = g; Bounds = b; Item = item; SubItem = sub; ItemIndex = itemIndex; ColumnIndex = col; Header = h; ItemState = s; }
        public void DrawBackground() { }
        public void DrawText() { }
        public void DrawFocusRectangle(Rectangle r) { }
    }
    public delegate void DrawListViewSubItemEventHandler(object? sender, DrawListViewSubItemEventArgs e);
    public class ListViewItemSelectionChangedEventArgs : EventArgs { public ListViewItem Item { get; } public bool IsSelected { get; } public int ItemIndex => Item.Index; public ListViewItemSelectionChangedEventArgs(ListViewItem i, bool s) { Item = i; IsSelected = s; } }
    public delegate void ListViewItemSelectionChangedEventHandler(object? sender, ListViewItemSelectionChangedEventArgs e);

    public class ListView : Control
    {
        private View _view = View.LargeIcon; private ListViewItem? _focused; private readonly VScroll _sc = new(); private bool _headerClickable = true;
        private int _updating; private int _sizing = -1, _sizeStart, _sizeW0;
        public ListView() { Items = new(this); Columns = new(this); SelectedItems = new(this); SetStyle(ControlStyles.Selectable, true); BackColor = Color.FromArgb(34, 34, 38); ForeColor = Color.FromArgb(245, 245, 247); }
        protected override Size DefaultSize => new(121, 97);
        public ListViewItemCollection Items { get; }
        public ColumnHeaderCollection Columns { get; }
        public SelectedListViewItemCollection SelectedItems { get; }
        public SelectedIndexCollection SelectedIndices => new(this);
        public View View { get => _view; set { _view = value; Invalidate(); } }
        public bool FullRowSelect { get; set; }
        public bool HideSelection { get; set; } = true;
        public bool MultiSelect { get; set; } = true;
        public bool OwnerDraw { get; set; }
        public bool GridLines { get; set; }
        public bool CheckBoxes { get; set; }
        public bool LabelEdit { get; set; }
        public bool Scrollable { get; set; } = true;
        public bool HotTracking { get; set; }
        public bool ShowItemToolTips { get; set; }
        public bool UseCompatibleStateImageBehavior { get; set; }
        public BorderStyle BorderStyle { get; set; } = BorderStyle.Fixed3D;
        public ColumnHeaderStyle HeaderStyle { get => _headerClickable ? ColumnHeaderStyle.Clickable : ColumnHeaderStyle.Nonclickable; set { _headerClickable = value != ColumnHeaderStyle.None; _noHeader = value == ColumnHeaderStyle.None; Invalidate(); } }
        private bool _noHeader;
        public ItemActivation Activation { get; set; }
        public ListViewItem? FocusedItem { get => _focused; set { _focused = value; Invalidate(); } }
        public ListViewItem? TopItem => Items.Count > 0 ? Items[Math.Min(Items.Count - 1, _sc.Pos / RowH)] : null;
        public Image? SmallImageList { get; set; }
        public event EventHandler? SelectedIndexChanged, ItemActivate;
        public event ListViewItemSelectionChangedEventHandler? ItemSelectionChanged;
        public event DrawListViewColumnHeaderEventHandler? DrawColumnHeader;
        public event DrawListViewItemEventHandler? DrawItem;
        public event DrawListViewSubItemEventHandler? DrawSubItem;
        public event ColumnClickEventHandler? ColumnClick;
        public event ColumnWidthChangedEventHandler? ColumnWidthChanged;
        protected virtual void OnSelectedIndexChanged(EventArgs e) => SelectedIndexChanged?.Invoke(this, e);

        internal int RowH => Math.Max(20, (int)Math.Ceiling(Font.GetHeight()) + 10);
        internal int HeaderH => _noHeader || _view != View.Details ? 0 : Math.Max(22, (int)Math.Ceiling(Font.GetHeight()) + 10);
        public void BeginUpdate() => _updating++;
        public void EndUpdate() { if (_updating > 0) _updating--; if (_updating == 0) ItemsChanged(); }
        public void Clear() { Items.Clear(); Columns.Clear(); }
        public ListViewItem? GetItemAt(int x, int y) { int i = (y - HeaderH + _sc.Pos) / RowH; return y >= HeaderH && i >= 0 && i < Items.Count ? Items[i] : null; }
        public Rectangle GetItemRect(int i) => new(0, HeaderH + i * RowH - _sc.Pos, Math.Max(1, Math.Min(ClientSize.Width, TotalColumnsWidth)), RowH);
        public ListViewHitTestInfo HitTest(int x, int y) => new(GetItemAt(x, y));
        public ListViewHitTestInfo HitTest(Point p) => HitTest(p.X, p.Y);
        public void EnsureVisible(int i)
        {
            if (i < 0 || i >= Items.Count) return;
            Layout2(); int top = i * RowH;
            if (top < _sc.Pos) _sc.Set(top); else if (top + RowH > _sc.Pos + _sc.Page) _sc.Set(top + RowH - _sc.Page);
            Invalidate();
        }
        internal int TotalColumnsWidth { get { int w = 0; foreach (var c in Columns) w += c.Width; return w; } }
        private void Layout2() { _sc.Total = Items.Count * RowH; _sc.Page = Math.Max(1, Height - 2 - HeaderH); _sc.Set(_sc.Pos); }
        internal void ItemsChanged()
        {
            if (_updating > 0) return;
            if (_focused != null && _focused.ListView != this) _focused = null;
            Layout2(); Invalidate();
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Layout2(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Layout2(); }

        // ---- selection
        internal void SetSelected(ListViewItem item, bool value)
        {
            if (value && !MultiSelect) foreach (var o in Items.Raw) if (o != item && o.Selected) { o.SetSelectedRaw(false); ItemSelectionChanged?.Invoke(this, new ListViewItemSelectionChangedEventArgs(o, false)); }
            item.SetSelectedRaw(value);
            ItemSelectionChanged?.Invoke(this, new ListViewItemSelectionChangedEventArgs(item, value));
            OnSelectedIndexChanged(EventArgs.Empty); Invalidate();
        }
        private int _anchor = -1;
        private void SelectRange(int a, int b)
        {
            int lo = Math.Min(a, b), hi = Math.Max(a, b); bool changed = false;
            for (int i = 0; i < Items.Count; i++)
            {
                var o = Items[i]; bool want = i >= lo && i <= hi;
                if (o.Selected != want) { o.SetSelectedRaw(want); changed = true; ItemSelectionChanged?.Invoke(this, new ListViewItemSelectionChangedEventArgs(o, want)); }
            }
            if (changed) OnSelectedIndexChanged(EventArgs.Empty);
            Invalidate();
        }
        public void SelectAll() { if (Items.Count > 0) SelectRange(0, Items.Count - 1); }
        private void SelectOnly(ListViewItem? item)
        {
            bool changed = false;
            foreach (var o in Items.Raw.ToArray()) if (o != item && o.Selected) { o.SetSelectedRaw(false); changed = true; ItemSelectionChanged?.Invoke(this, new ListViewItemSelectionChangedEventArgs(o, false)); }
            if (item != null && !item.Selected) { item.SetSelectedRaw(true); changed = true; ItemSelectionChanged?.Invoke(this, new ListViewItemSelectionChangedEventArgs(item, true)); }
            _focused = item;
            if (changed) OnSelectedIndexChanged(EventArgs.Empty);
            Invalidate();
        }
        internal override bool ConsumesWheel => _sc.Needed;
        protected override bool IsInputKey(Keys k) => (k & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Return;
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (_sc.Needed) { _sc.Set(_sc.Pos - Math.Sign(e.Delta) * RowH * 3); Invalidate(); if (e is HandledMouseEventArgs h) h.Handled = true; } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
            if (e.Y < HeaderH)
            {
                int x = 0; for (int i = 0; i < Columns.Count; i++) { x += Columns[i].Width; if (Math.Abs(e.X - x) <= 3 && e.Button == MouseButtons.Left) { _sizing = i; _sizeStart = e.X; _sizeW0 = Columns[i].Width; Capture = true; return; } if (e.X < x) { ColumnClick?.Invoke(this, new ColumnClickEventArgs(i)); return; } }
                return;
            }
            if (_sc.Needed && e.X >= Width - VScroll.W - 1) { var t = _sc.Thumb(HeaderH + 1, Height - HeaderH - 2, Width - VScroll.W); if (t.Contains(e.Location)) { _sc.ThumbGrab = e.Y; _sc.GrabStartPos = _sc.Pos; Capture = true; } else { _sc.Set(_sc.Pos + (e.Y < t.Y ? -_sc.Page : _sc.Page)); Invalidate(); } return; }
            var it = GetItemAt(e.X, e.Y);
            if (it == null) return;
            int idx = Items.IndexOf(it);
            if (MultiSelect && e.Button == MouseButtons.Left && (ModifierKeys & Keys.Control) != 0) { it.Selected = !it.Selected; _focused = it; _anchor = idx; Invalidate(); }
            else if (MultiSelect && e.Button == MouseButtons.Left && (ModifierKeys & Keys.Shift) != 0 && _anchor >= 0) { SelectRange(_anchor, idx); _focused = it; }
            else if (e.Button == MouseButtons.Left || !it.Selected) { SelectOnly(it); _anchor = idx; }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_sizing >= 0) { Columns[_sizing].Width = Math.Max(10, _sizeW0 + e.X - _sizeStart); Invalidate(); return; }
            if (_sc.ThumbGrab >= 0) { _sc.Drag(e.Y, HeaderH + 1, Height - HeaderH - 2); Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_sizing >= 0) { var i = _sizing; _sizing = -1; Capture = false; ColumnWidthChanged?.Invoke(this, new ColumnWidthChangedEventArgs(i)); }
            if (_sc.ThumbGrab >= 0) { _sc.ThumbGrab = -1; Capture = false; Invalidate(); }
        }
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); if (SelectedItems.Count > 0) ItemActivate?.Invoke(this, EventArgs.Empty); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled || Items.Count == 0) return;
            int cur = _focused != null ? Items.IndexOf(_focused) : (SelectedItems.Count > 0 ? SelectedItems[0].Index : -1); int page = Math.Max(1, _sc.Page / RowH), i = cur;
            if (MultiSelect && e.KeyCode == Keys.A && e.Control) { SelectAll(); e.Handled = true; return; }
            switch (e.KeyCode) { case Keys.Down: i = cur < 0 ? 0 : cur + 1; break; case Keys.Up: i = cur - 1; break; case Keys.PageDown: i = cur + page; break; case Keys.PageUp: i = cur - page; break; case Keys.Home: i = 0; break; case Keys.End: i = Items.Count - 1; break; case Keys.Return: ItemActivate?.Invoke(this, EventArgs.Empty); e.Handled = true; return; default: return; }
            i = Math.Clamp(i, 0, Items.Count - 1);
            if (MultiSelect && e.Shift && _anchor >= 0) { SelectRange(_anchor, i); _focused = Items[i]; } else { SelectOnly(Items[i]); _anchor = i; }
            EnsureVisible(i); e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            Layout2();
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            int hh = HeaderH, rh = RowH, w = Width - (_sc.Needed ? VScroll.W : 0);
            // rows
            var st = g.Save(); g.IntersectClip(new Rectangle(0, hh, w, Height - hh));
            int first = _sc.Pos / rh;
            for (int i = first; i < Items.Count; i++)
            {
                int y = hh + i * rh - _sc.Pos; if (y >= Height) break;
                var item = Items[i]; var rowRect = new Rectangle(0, y, Math.Max(w, TotalColumnsWidth), rh);
                var state = (item.Selected ? ListViewItemStates.Selected : 0) | (item == _focused ? ListViewItemStates.Focused : 0) | ListViewItemStates.Default;
                bool handled = false;
                if (OwnerDraw)
                {
                    var ie = new DrawListViewItemEventArgs(g, item, rowRect, i, state); DrawItem?.Invoke(this, ie);
                    handled = !ie.DrawDefault;
                    if (handled && _view == View.Details && DrawSubItem != null)
                    {
                        int x = 0;
                        for (int c = 0; c < Columns.Count; c++)
                        {
                            var sub = c < item.SubItems.Count ? item.SubItems[c] : new ListViewItem.ListViewSubItem(item, "");
                            var cr = new Rectangle(x, y, Columns[c].Width, rh);
                            var sst = g.Save(); g.IntersectClip(cr);
                            var se = new DrawListViewSubItemEventArgs(g, cr, item, sub, i, c, Columns[c], state); DrawSubItem(this, se);
                            if (se.DrawDefault) DrawDefaultCell(g, cr, sub.Text, item.Selected, fore, back);
                            g.Restore(sst); x += Columns[c].Width;
                        }
                    }
                }
                if (!handled)
                {
                    if (_view == View.Details && Columns.Count > 0)
                    {
                        int x = 0;
                        for (int c = 0; c < Columns.Count; c++) { var cr = new Rectangle(x, y, Columns[c].Width, rh); DrawDefaultCell(g, cr, c < item.SubItems.Count ? item.SubItems[c].Text : "", item.Selected, item.ForeColor != Color.Empty ? item.ForeColor : fore, back); x += Columns[c].Width; }
                    }
                    else DrawDefaultCell(g, new Rectangle(0, y, w, rh), item.Text, item.Selected, fore, back);
                }
            }
            g.Restore(st);
            // header
            if (hh > 0)
            {
                var st2 = g.Save(); g.IntersectClip(new Rectangle(0, 0, Width, hh));
                int x = 0;
                for (int c = 0; c < Columns.Count; c++)
                {
                    var cr = new Rectangle(x, 0, Columns[c].Width, hh); var hd = Columns[c];
                    var sst = g.Save(); g.IntersectClip(cr);
                    var he = new DrawListViewColumnHeaderEventArgs(g, cr, c, hd, ListViewItemStates.Default, Tint.Disabled(fore, back), Tint.Lift(back, .06f), Font);
                    if (OwnerDraw && DrawColumnHeader != null) { DrawColumnHeader(this, he); if (he.DrawDefault) DrawDefaultHeader(g, cr, hd, back, fore); }
                    else DrawDefaultHeader(g, cr, hd, back, fore);
                    g.Restore(sst); x += Columns[c].Width;
                }
                if (x < Width) { using var hb = new SolidBrush(Tint.Lift(back, .06f)); g.FillRectangle(hb, x, 0, Width - x, hh); }
                g.Restore(st2);
            }
            _sc.Paint(g, hh + 1, Height - hh - 2, Width - VScroll.W, back, _sc.ThumbGrab >= 0);
            if (BorderStyle != BorderStyle.None) { using var p = new Pen(Focused ? Tint.Accent : Tint.Lift(back, .3f)); g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        }
        private void DrawDefaultCell(Graphics g, Rectangle r, string text, bool selected, Color fore, Color back)
        {
            if (selected) { using var sb = new SolidBrush(Focused ? Tint.Accent : Tint.Mix(back, Tint.Accent, .45f)); g.FillRectangle(sb, r); }
            TextRenderer.DrawText(g, text, Font, new Rectangle(r.X + 6, r.Y, r.Width - 8, r.Height), selected ? Tint.AccentInk : fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
        private void DrawDefaultHeader(Graphics g, Rectangle r, ColumnHeader h, Color back, Color fore)
        {
            using (var b = new SolidBrush(Tint.Lift(back, .06f))) g.FillRectangle(b, r);
            using (var p = new Pen(Tint.Lift(back, .2f))) g.DrawLine(p, r.Right - 1, r.Y + 3, r.Right - 1, r.Bottom - 4);
            TextRenderer.DrawText(g, h.Text, Font, new Rectangle(r.X + 6, r.Y, r.Width - 8, r.Height), Tint.Disabled(fore, back), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        public class SelectedListViewItemCollection : IEnumerable<ListViewItem>
        {
            private readonly ListView _o; internal SelectedListViewItemCollection(ListView o) { _o = o; }
            private List<ListViewItem> L => _o.Items.Raw.Where(i => i.Selected).ToList();
            public int Count => _o.Items.Raw.Count(i => i.Selected);
            public ListViewItem this[int i] => L[i];
            public void Clear() { foreach (var i in L) i.Selected = false; }
            public bool Contains(ListViewItem i) => i.Selected && i.ListView == _o;
            public IEnumerator<ListViewItem> GetEnumerator() => L.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
        public class SelectedIndexCollection : IEnumerable<int>
        {
            private readonly ListView _o; internal SelectedIndexCollection(ListView o) { _o = o; }
            private List<int> L => _o.Items.Raw.Select((x, i) => (x, i)).Where(t => t.x.Selected).Select(t => t.i).ToList();
            public int Count => L.Count; public int this[int i] => L[i];
            public IEnumerator<int> GetEnumerator() => L.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
    public class ListViewHitTestInfo { public ListViewItem? Item { get; } public ListViewHitTestInfo(ListViewItem? i) { Item = i; } }
    public class ColumnClickEventArgs : EventArgs { public int Column { get; } public ColumnClickEventArgs(int c) { Column = c; } }
    public delegate void ColumnClickEventHandler(object? sender, ColumnClickEventArgs e);
    public class ColumnWidthChangedEventArgs : EventArgs { public int ColumnIndex { get; } public ColumnWidthChangedEventArgs(int c) { ColumnIndex = c; } }
    public delegate void ColumnWidthChangedEventHandler(object? sender, ColumnWidthChangedEventArgs e);
}
