using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using SkiaSharp;

namespace System.Windows.Forms
{
    /// <summary>Base of containers. Scrolling moves the children themselves (as WinForms does): DisplayRectangle starts at the negative scroll offset.</summary>
    public class ScrollableControl : Control
    {
        private bool _autoScroll; private Size _minScroll, _contentSize; private Point _scroll; private Padding _scrollMargin;
        private bool _dragThumb; private int _dragFrom, _dragStartScroll;
        public ScrollableControl() { SetStyle(ControlStyles.Selectable, false); }
        public virtual bool AutoScroll { get => _autoScroll; set { if (_autoScroll == value) return; _autoScroll = value; PerformLayout(); Invalidate(); } }
        public Size AutoScrollMinSize { get => _minScroll; set { _minScroll = value; if (_autoScroll) { PerformLayout(); Invalidate(); } } }
        public Size AutoScrollMargin { get => new(_scrollMargin.Left, _scrollMargin.Top); set => _scrollMargin = new Padding(value.Width, value.Height, value.Width, value.Height); }
        public bool HScroll => _autoScroll && VirtualSize.Width > ClientSize.Width;
        public bool VScroll => _autoScroll && VirtualSize.Height > ClientSize.Height;
        public Point AutoScrollPosition
        {
            get => new(-_scroll.X, -_scroll.Y);
            set { SetScroll(-value.X, -value.Y); }
        }
        protected Size ContentSize { get => _contentSize; set { if (_contentSize == value) return; _contentSize = value; if (_autoScroll) SetScroll(_scroll.X, _scroll.Y); } }
        private Size VirtualSize => new(Math.Max(_minScroll.Width, _contentSize.Width), Math.Max(_minScroll.Height, _contentSize.Height));
        public override Rectangle DisplayRectangle
        {
            get
            {
                var cs = ClientSize;
                if (!_autoScroll) return new Rectangle(0, 0, cs.Width, cs.Height);
                var v = VirtualSize;
                return new Rectangle(-_scroll.X, -_scroll.Y, Math.Max(cs.Width, v.Width), Math.Max(cs.Height, v.Height));
            }
        }
        private void SetScroll(int x, int y)
        {
            var cs = ClientSize; var v = VirtualSize;
            x = Math.Max(0, Math.Min(x, Math.Max(0, v.Width - cs.Width))); y = Math.Max(0, Math.Min(y, Math.Max(0, v.Height - cs.Height)));
            if (x == _scroll.X && y == _scroll.Y) return;
            int dx = _scroll.X - x, dy = _scroll.Y - y; _scroll = new Point(x, y);
            foreach (Control c in Controls.Raw.ToArray()) c.SetBoundsInternal(c.Left + dx, c.Top + dy, c.Width, c.Height);
            Invalidate(true);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_autoScroll && VScroll) { SetScroll(_scroll.X, _scroll.Y - Math.Sign(e.Delta) * 48); if (e is HandledMouseEventArgs h) h.Handled = true; }
        }
        internal override bool ConsumesWheel => _autoScroll && VScroll;
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (_autoScroll) SetScroll(_scroll.X, _scroll.Y); }
        private Rectangle VThumb()
        {
            var cs = ClientSize; var v = VirtualSize; if (!_autoScroll || v.Height <= cs.Height || cs.Height < 10) return Rectangle.Empty;
            int th = Math.Max(24, (int)((long)cs.Height * cs.Height / v.Height)), range = cs.Height - th;
            int ty = (int)((long)_scroll.Y * range / Math.Max(1, v.Height - cs.Height));
            return new Rectangle(cs.Width - 8, ty, 6, th);
        }
        internal override void PaintOverlay(Graphics g)
        {
            var t = VThumb(); if (t.IsEmpty) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(Color.FromArgb(_dragThumb ? 190 : 120, 140, 148, 160));
            g.FillRectangle(b, t);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var t = VThumb(); if (t.IsEmpty || e.Button != MouseButtons.Left) return;
            var hit = new Rectangle(t.X - 4, 0, 12, ClientSize.Height);
            if (!hit.Contains(e.Location)) return;
            if (!t.Contains(e.Location)) { SetScroll(_scroll.X, _scroll.Y + (e.Y < t.Y ? -ClientSize.Height : ClientSize.Height)); return; }
            _dragThumb = true; _dragFrom = e.Y; _dragStartScroll = _scroll.Y; Capture = true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragThumb) return;
            var cs = ClientSize; var v = VirtualSize; var t = VThumb(); int range = Math.Max(1, cs.Height - t.Height);
            SetScroll(_scroll.X, _dragStartScroll + (int)((long)(e.Y - _dragFrom) * (v.Height - cs.Height) / range)); Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (_dragThumb) { _dragThumb = false; Capture = false; Invalidate(); } }
        public void ScrollTo(int y) => SetScroll(_scroll.X, y);
    }

    public class ContainerControl : ScrollableControl
    {
        private Control? _active;
        public ContainerControl() { }
        public Control? ActiveControl { get => _active; set { _active = value; value?.Focus(); } }
        public virtual AutoScaleMode AutoScaleMode { get; set; } = AutoScaleMode.None;
        public SizeF AutoScaleDimensions { get; set; }
        public SizeF CurrentAutoScaleDimensions => new(6, 13);
        public bool ValidateChildren() => true;
        public bool Validate() => true;
        public bool Validate(bool checkAutoValidate) => true;
        protected override bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);
    }

    public class UserControl : ContainerControl
    {
        public UserControl() { }
        public BorderStyle BorderStyle { get; set; }
        protected override Size DefaultSize => new(150, 150);
    }

    public class Panel : ScrollableControl
    {
        private BorderStyle _border;
        public Panel() { }
        public virtual BorderStyle BorderStyle { get => _border; set { if (_border == value) return; _border = value; Invalidate(); } }
        protected override Size DefaultSize => new(200, 100);
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_border == BorderStyle.None) return;
            using var p = new Pen(Color.FromArgb(70, 76, 88));
            e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    public class GroupBox : Panel
    {
        public GroupBox() { }
        public FlatStyle FlatStyle { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            using var p = new Pen(Color.FromArgb(70, 76, 88)); e.Graphics.DrawRectangle(p, 0, 7, Width - 1, Height - 8);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(8, 0, Width - 16, 14), ForeColor, BackColor, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            base.OnPaint(e);
        }
    }


    /// <summary>Lays children out in rows (LeftToRight / RightToLeft) or columns (TopDown / BottomUp), wrapping when WrapContents.</summary>
    public class FlowLayoutPanel : Panel
    {
        private FlowDirection _dir; private bool _wrap = true;
        public FlowLayoutPanel() { }
        public FlowDirection FlowDirection { get => _dir; set { if (_dir == value) return; _dir = value; PerformLayout(); } }
        public bool WrapContents { get => _wrap; set { if (_wrap == value) return; _wrap = value; PerformLayout(); } }
        public override Size GetPreferredSize(Size proposed) => DoFlow(false, proposed);
        internal override void DefaultLayout() => DoFlow(true, Size.Empty);

        private Size DoFlow(bool apply, Size proposed)
        {
            var disp = DisplayRectangle; var pad = Padding;
            bool horizontal = _dir is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
            bool reverse = _dir is FlowDirection.RightToLeft or FlowDirection.BottomUp;
            int availMain = horizontal ? (apply ? ClientSize.Width : (proposed.Width > 0 ? proposed.Width : int.MaxValue / 4)) : (apply ? ClientSize.Height : (proposed.Height > 0 ? proposed.Height : int.MaxValue / 4));
            availMain -= horizontal ? pad.Horizontal : pad.Vertical;
            var items = Controls.Raw.Where(c => c.SelfVisible).ToList();        // flow order = collection order
            var sizes = new List<(int main, int cross)>(); var lines = new List<(int start, int count, int cross, int main)>();
            int lineMain = 0, lineCross = 0, startOfLine = 0;
            foreach (var c in items)
            {
                var mg = c.Margin;
                int m = horizontal ? c.Width + mg.Horizontal : c.Height + mg.Vertical, cr = horizontal ? c.Height + mg.Vertical : c.Width + mg.Horizontal;
                if (_wrap && sizes.Count > startOfLine && lineMain + m > availMain) { lines.Add((startOfLine, sizes.Count - startOfLine, lineCross, lineMain)); startOfLine = sizes.Count; lineMain = 0; lineCross = 0; }
                sizes.Add((m, cr)); lineMain += m; lineCross = Math.Max(lineCross, cr);
            }
            if (sizes.Count > startOfLine) lines.Add((startOfLine, sizes.Count - startOfLine, lineCross, lineMain));
            int cross = 0, totalMain = 0, totalCross = 0;
            foreach (var ln in lines)
            {
                int main = reverse ? availMain - ln.main : 0;
                for (int i = ln.start; i < ln.start + ln.count; i++)
                {
                    var c = items[i]; var mg = c.Margin;
                    int x, y;
                    if (horizontal) { x = disp.X + pad.Left + main + mg.Left; y = disp.Y + pad.Top + cross + mg.Top; }
                    else { y = disp.Y + pad.Top + main + mg.Top; x = disp.X + pad.Left + cross + mg.Left; }
                    if (apply) c.SetBoundsInternal(x, y, c.Width, c.Height);
                    main += sizes[i].main;
                }
                cross += ln.cross; totalMain = Math.Max(totalMain, ln.main); totalCross += ln.cross;
            }
            var content = horizontal ? new Size(totalMain + pad.Horizontal, totalCross + pad.Vertical) : new Size(totalCross + pad.Horizontal, totalMain + pad.Vertical);
            if (apply) ContentSize = AutoScroll ? content : Size.Empty;
            if (apply && AutoSize && Size != content) SetBoundsInternal(Left, Top, content.Width, content.Height);
            return content;
        }
    }

    public class TableLayoutSettings { }
    public class ColumnStyle { public SizeType SizeType { get; set; } public float Width { get; set; } public ColumnStyle() { } public ColumnStyle(SizeType t) { SizeType = t; } public ColumnStyle(SizeType t, float w) { SizeType = t; Width = w; } }
    public class RowStyle { public SizeType SizeType { get; set; } public float Height { get; set; } public RowStyle() { } public RowStyle(SizeType t) { SizeType = t; } public RowStyle(SizeType t, float h) { SizeType = t; Height = h; } }

    public class TableLayoutPanel : Panel
    {
        public TableLayoutPanel() { ColumnStyles = new(this); RowStyles = new(this); }
        private int _cols = 1, _rows = 1;
        public int ColumnCount { get => _cols; set { _cols = Math.Max(1, value); PerformLayout(); } }
        public int RowCount { get => _rows; set { _rows = Math.Max(1, value); PerformLayout(); } }
        public TableStyles<ColumnStyle> ColumnStyles { get; }
        public TableStyles<RowStyle> RowStyles { get; }
        private readonly Dictionary<Control, (int col, int row, int cspan, int rspan)> _cells = new();
        public void SetColumn(Control c, int col) { _cells[c] = (col, Cell(c).row, Cell(c).cspan, Cell(c).rspan); PerformLayout(); }
        public void SetRow(Control c, int row) { _cells[c] = (Cell(c).col, row, Cell(c).cspan, Cell(c).rspan); PerformLayout(); }
        public void SetColumnSpan(Control c, int s) { var k = Cell(c); _cells[c] = (k.col, k.row, s, k.rspan); PerformLayout(); }
        public void SetRowSpan(Control c, int s) { var k = Cell(c); _cells[c] = (k.col, k.row, k.cspan, s); PerformLayout(); }
        public void SetCellPosition(Control c, TableLayoutPanelCellPosition p) { var k = Cell(c); _cells[c] = (p.Column, p.Row, k.cspan, k.rspan); PerformLayout(); }
        private (int col, int row, int cspan, int rspan) Cell(Control c) => _cells.TryGetValue(c, out var v) ? v : (-1, -1, 1, 1);
        public Control? GetControlFromPosition(int col, int row) { foreach (var kv in _cells) if (kv.Value.col == col && kv.Value.row == row) return kv.Key; return null; }
        public int GetColumn(Control c) => Cell(c).col; public int GetRow(Control c) => Cell(c).row;
        public TableLayoutPanelGrowStyle GrowStyle { get; set; }
        internal override void DefaultLayout()
        {
            var disp = DisplayRectangle; var pad = Padding;
            int availW = Math.Max(0, disp.Width - pad.Horizontal), availH = Math.Max(0, disp.Height - pad.Vertical);
            var colW = Sizes(ColumnStyles.Select(s => (s.SizeType, s.Width)).ToList(), _cols, availW, true);
            var rowH = Sizes(RowStyles.Select(s => (s.SizeType, s.Height)).ToList(), _rows, availH, false);
            // auto-place controls without an explicit cell, row-major
            int auto = 0; var items = Controls.Raw.Where(c => c.SelfVisible).ToList();
            foreach (var c in items)
            {
                var k = Cell(c); int col = k.col, row = k.row;
                if (col < 0 || row < 0) { col = auto % _cols; row = auto / _cols; auto++; }
                if (row >= _rows) { rowH = rowH.Concat(Enumerable.Repeat(rowH.Count > 0 ? rowH[^1] : 0, row - rowH.Count + 1)).ToList(); }
                int x = disp.X + pad.Left, y = disp.Y + pad.Top;
                for (int i = 0; i < col && i < colW.Count; i++) x += colW[i];
                for (int i = 0; i < row && i < rowH.Count; i++) y += rowH[i];
                int w = 0, h = 0; for (int i = col; i < col + k.cspan && i < colW.Count; i++) w += colW[i]; for (int i = row; i < row + k.rspan && i < rowH.Count; i++) h += rowH[i];
                var mg = c.Margin;
                if (c.Dock == DockStyle.Fill) c.SetBoundsInternal(x + mg.Left, y + mg.Top, Math.Max(0, w - mg.Horizontal), Math.Max(0, h - mg.Vertical));
                else
                {
                    int cw = c.Width, ch = c.Height; bool l = (c.Anchor & AnchorStyles.Left) != 0, r = (c.Anchor & AnchorStyles.Right) != 0, t = (c.Anchor & AnchorStyles.Top) != 0, b = (c.Anchor & AnchorStyles.Bottom) != 0;
                    int cx = x + mg.Left, cy = y + mg.Top;
                    if (l && r) cw = Math.Max(0, w - mg.Horizontal); else if (r) cx = x + w - mg.Right - cw; else if (!l) cx = x + (w - cw) / 2;
                    if (t && b) ch = Math.Max(0, h - mg.Vertical); else if (b) cy = y + h - mg.Bottom - ch; else if (!t) cy = y + (h - ch) / 2;
                    c.SetBoundsInternal(cx, cy, cw, ch);
                }
            }
        }
        private static List<int> Sizes(List<(SizeType t, float v)> styles, int n, int avail, bool horizontal)
        {
            var res = new int[n]; float pctTotal = 0; int abs = 0, autoCount = 0;
            for (int i = 0; i < n; i++)
            {
                var s = i < styles.Count ? styles[i] : (SizeType.AutoSize, 0f);
                if (s.Item1 == SizeType.Absolute) { res[i] = (int)s.Item2; abs += res[i]; } else if (s.Item1 == SizeType.Percent) pctTotal += s.Item2; else autoCount++;
            }
            int rest = Math.Max(0, avail - abs);
            if (pctTotal > 0) { int used = 0; int last = -1; for (int i = 0; i < n; i++) if (i < styles.Count && styles[i].t == SizeType.Percent) { res[i] = (int)(rest * styles[i].v / pctTotal); used += res[i]; last = i; } if (last >= 0) res[last] += rest - used; }
            else if (autoCount > 0) { int each = rest / autoCount; for (int i = 0; i < n; i++) if (i >= styles.Count || styles[i].t == SizeType.AutoSize) res[i] = each; }
            return res.ToList();
        }
    }
    public struct TableLayoutPanelCellPosition { public int Column { get; set; } public int Row { get; set; } public TableLayoutPanelCellPosition(int c, int r) { Column = c; Row = r; } }
    public enum TableLayoutPanelGrowStyle { FixedSize = 0, AddRows = 1, AddColumns = 2 }
    public class TableStyles<T> : List<T> where T : new()
    {
        private readonly TableLayoutPanel _p; internal TableStyles(TableLayoutPanel p) { _p = p; }
        public new void Add(T s) { base.Add(s); _p.PerformLayout(); }
    }
}
