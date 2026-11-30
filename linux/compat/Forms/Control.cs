using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Skia;
using MixDock.Compat.Host;
using SkiaSharp;

namespace System.Windows.Forms
{
    public class CreateParams { public int Style, ExStyle, ClassStyle, X, Y, Width, Height; public string? ClassName, Caption; public IntPtr Parent; public object? Param; }

    /// <summary>The control tree. Geometry, layout (dock/anchor), focus and tree maintenance; input is in Control.Input.cs, painting in Control.Paint.cs.</summary>
    public interface IWin32Window { IntPtr Handle { get; } }

    public partial class Control : Component, IWin32Window
    {
        private static int _nextHandle = 0x1000;
        private readonly IntPtr _handle = (IntPtr)Interlocked.Add(ref _nextHandle, 4);
        private ControlStyles _styles = ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick | ControlStyles.UserMouse;
        private Rectangle _bounds;
        private Size _clientExtra;                      // non-client size delta (title bar and border of an overlay dialog)
        private Control? _parent;
        private readonly ControlCollection _controls;
        private bool _visible = true, _enabled = true, _disposed, _tabStop = true;
        private string _text = "";
        private Color? _back, _fore; private Font? _font; private Cursor? _cursor;
        private DockStyle _dock; private AnchorStyles _anchor = AnchorStyles.Top | AnchorStyles.Left;
        private Padding _padding, _margin = new(3);
        private Size _min, _max;
        private bool _autoSize;
        private int _layoutSuspend; private bool _layoutPending;
        private Size _anchorParentSize;               // parent's display size when this control's anchors were last captured
        internal UiWindow? _window;                    // only set on top-level controls (root form, overlay dialogs, popups)
        internal bool IsPopup;                         // top-level popup (menu, dropdown, tooltip): no activation
        internal int DeviceDpiValue = 96;

        public Control() : this(null, "") { }
        public Control(string? text) : this(null, text ?? "") { }
        public Control(Control? parent, string text) { UiThread.Ensure(); _text = text; _controls = new ControlCollection(this); _bounds = new Rectangle(0, 0, DefaultSize.Width, DefaultSize.Height); if (parent != null) Parent = parent; }
        public Control(string text, int left, int top, int width, int height) : this(null, text) { _bounds = new Rectangle(left, top, width, height); }

        // ------------------------------------------------------------------ identity
        public IntPtr Handle => _handle;
        public bool IsHandleCreated => !_disposed;
        public bool IsDisposed => _disposed;
        public bool Disposing { get; private set; }
        public bool RecreatingHandle => false;
        public string Name { get; set; } = "";
        public object? Tag { get; set; }
        public string? AccessibleName { get; set; }
        public string? AccessibleDescription { get; set; }
        public string? AccessibleDefaultActionDescription { get; set; }
        public AccessibleRole AccessibleRole { get; set; } = AccessibleRole.Default;
        public bool AllowDrop { get; set; }
        public ContextMenuStrip? ContextMenuStrip { get; set; }
        public bool UseWaitCursor { get; set; }
        public int TabIndex { get; set; }
        public bool TabStop { get => _tabStop; set => _tabStop = value; }
        public bool CausesValidation { get; set; } = true;
        public ImeMode ImeMode { get; set; }
        public bool IsAccessible { get; set; }
        public BindingContextDummy? BindingContext => null;
        public int DeviceDpi => DeviceDpiValue;
        public event EventHandler? DpiChangedAfterParent;
        public event EventHandler? DpiChangedBeforeParent;
        public static Keys ModifierKeys => HostState.Modifiers;
        public static MouseButtons MouseButtons => HostState.Buttons;
        public static Point MousePosition => HostState.MousePosition;
        public static bool CheckForIllegalCrossThreadCalls { get; set; }
        public Control? TopLevelControl { get { var c = this; while (c._parent != null) c = c._parent; return c; } }
        public Form? FindForm() { for (var c = this; c != null; c = c._parent) if (c is Form f) return f; return null; }
        public Form? ParentForm => _parent?.FindForm();
        public ControlCollection Controls => _controls;
        public bool HasChildren => _controls.Count > 0;
        protected virtual bool CanEnableIme => false;

        // ------------------------------------------------------------------ styles
        protected void SetStyle(ControlStyles flags, bool value) { if (value) _styles |= flags; else _styles &= ~flags; }
        protected bool GetStyle(ControlStyles flag) => (_styles & flag) == flag;
        protected void UpdateStyles() { }
        protected bool DoubleBuffered { get => GetStyle(ControlStyles.OptimizedDoubleBuffer); set => SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, value); }
        protected bool ResizeRedraw { get => GetStyle(ControlStyles.ResizeRedraw); set => SetStyle(ControlStyles.ResizeRedraw, value); }
        protected virtual CreateParams CreateParams => new();
        protected bool IsMirrored => false;
        protected virtual bool ShowFocusCues => true;
        protected virtual bool ShowKeyboardCues => true;
        protected virtual bool CanRaiseEvents => true;
        protected virtual ImeMode DefaultImeMode => ImeMode.NoControl;
        protected virtual Size DefaultSize => Size.Empty;
        protected virtual Size DefaultMinimumSize => Size.Empty;
        protected virtual Size DefaultMaximumSize => Size.Empty;
        protected virtual Padding DefaultMargin => new(3);
        protected virtual Padding DefaultPadding => Padding.Empty;
        protected virtual Cursor DefaultCursor => Cursors.Default;
        protected virtual bool ScaleChildren => true;
        public static Color DefaultBackColor => SystemColors.Control;
        public static Color DefaultForeColor => SystemColors.ControlText;
        public static Font DefaultFont => new(FontFamily.GenericSansSerif.Name, 9f);

        // ------------------------------------------------------------------ geometry
        public Rectangle Bounds { get => _bounds; set => SetBounds(value.X, value.Y, value.Width, value.Height, BoundsSpecified.All); }
        public Point Location { get => _bounds.Location; set => SetBounds(value.X, value.Y, 0, 0, BoundsSpecified.Location); }
        public Size Size { get => _bounds.Size; set => SetBounds(0, 0, value.Width, value.Height, BoundsSpecified.Size); }
        public int Left { get => _bounds.X; set => SetBounds(value, 0, 0, 0, BoundsSpecified.X); }
        public int Top { get => _bounds.Y; set => SetBounds(0, value, 0, 0, BoundsSpecified.Y); }
        public int Width { get => _bounds.Width; set => SetBounds(0, 0, value, 0, BoundsSpecified.Width); }
        public int Height { get => _bounds.Height; set => SetBounds(0, 0, 0, value, BoundsSpecified.Height); }
        public int Right => _bounds.Right;
        public int Bottom => _bounds.Bottom;
        public Size ClientSize
        {
            get => new(Math.Max(0, _bounds.Width - _clientExtra.Width), Math.Max(0, _bounds.Height - _clientExtra.Height));
            set => SetClientSizeCore(value.Width, value.Height);
        }
        public Rectangle ClientRectangle => new(Point.Empty, ClientSize);
        public virtual Rectangle DisplayRectangle => ClientRectangle;
        public Size MinimumSize { get => _min; set { if (_min == value) return; _min = value; SetBounds(_bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, BoundsSpecified.None); } }
        public Size MaximumSize { get => _max; set { if (_max == value) return; _max = value; SetBounds(_bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, BoundsSpecified.None); } }
        public Padding Padding { get => _padding; set { if (_padding == value) return; _padding = value; OnPaddingChanged(EventArgs.Empty); PerformLayout(this, "Padding"); Invalidate(); } }
        public Padding Margin { get => _margin; set { if (_margin == value) return; _margin = value; OnMarginChanged(EventArgs.Empty); _parent?.PerformLayout(this, "Margin"); } }
        internal Size NonClientExtra { get => _clientExtra; set => _clientExtra = value; }
        internal virtual Point ClientOffset => Point.Empty;     // origin of the client area inside this control's bounds

        public void SetBounds(int x, int y, int w, int h) => SetBounds(x, y, w, h, BoundsSpecified.All);
        public void SetBounds(int x, int y, int w, int h, BoundsSpecified specified)
        {
            int cx = (specified & BoundsSpecified.X) != 0 ? x : _bounds.X, cy = (specified & BoundsSpecified.Y) != 0 ? y : _bounds.Y;
            int cw = (specified & BoundsSpecified.Width) != 0 ? w : _bounds.Width, ch = (specified & BoundsSpecified.Height) != 0 ? h : _bounds.Height;
            SetBoundsCore(cx, cy, cw, ch, specified);
            if (specified != BoundsSpecified.None) CaptureAnchor();
        }
        internal void SetBoundsInternal(int x, int y, int w, int h) => SetBoundsCore(x, y, w, h, BoundsSpecified.All);
        protected virtual void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified specified)
        {
            var min = new Size(Math.Max(_min.Width, MinWidthHeight.Width), Math.Max(_min.Height, MinWidthHeight.Height));
            if (min.Width > 0 && w < min.Width) w = min.Width; if (min.Height > 0 && h < min.Height) h = min.Height;
            if (_max.Width > 0 && w > _max.Width) w = _max.Width; if (_max.Height > 0 && h > _max.Height) h = _max.Height;
            if (w < 0) w = 0; if (h < 0) h = 0;
            var old = _bounds; var nb = new Rectangle(x, y, w, h);
            if (old == nb) return;
            Invalidate();   // old area
            _bounds = nb;
            if (old.Location != nb.Location) { OnLocationChanged(EventArgs.Empty); OnMove(EventArgs.Empty); }
            if (old.Size != nb.Size)
            {
                OnSizeChanged(EventArgs.Empty); OnClientSizeChanged(EventArgs.Empty);
                if (GetStyle(ControlStyles.ResizeRedraw)) Invalidate();
                PerformLayout(this, "Bounds");
                _parent?.OnChildSizeChanged(this);
            }
            Invalidate();
            _parent?.Invalidate(old.Size == nb.Size && false ? nb : Rectangle.Union(old, nb), false, true);
        }
        private static Size MinWidthHeight => Size.Empty;
        protected virtual void SetClientSizeCore(int w, int h) { SetBounds(_bounds.X, _bounds.Y, w + _clientExtra.Width, h + _clientExtra.Height, BoundsSpecified.Size); }
        internal virtual void OnChildSizeChanged(Control child) { if (_autoSize) PerformLayout(child, "Bounds"); }
        protected virtual void ScaleControl(SizeF factor, BoundsSpecified specified) { }
        public void Scale(SizeF f) { }
        public void Scale(float f) { }
        protected virtual void OnDpiChangedBeforeParent(EventArgs e) => DpiChangedBeforeParent?.Invoke(this, e);
        protected virtual void OnDpiChangedAfterParent(EventArgs e) => DpiChangedAfterParent?.Invoke(this, e);

        public Point PointToClient(Point p)
        {
            var o = ClientScreenOrigin(); return new Point(p.X - o.X, p.Y - o.Y);
        }
        public Point PointToScreen(Point p) { var o = ClientScreenOrigin(); return new Point(p.X + o.X, p.Y + o.Y); }
        public Rectangle RectangleToScreen(Rectangle r) => new(PointToScreen(r.Location), r.Size);
        public Rectangle RectangleToClient(Rectangle r) => new(PointToClient(r.Location), r.Size);
        /// <summary>Position of this control's client origin in "screen" (window) coordinates.</summary>
        internal Point ClientScreenOrigin()
        {
            int x = 0, y = 0;
            for (var c = this; c != null; c = c._parent)
            {
                var co = c.ClientOffset; x += co.X; y += co.Y;
                if (c._parent != null) { x += c._bounds.X; y += c._bounds.Y; }
                else if (!(c is Form f && f.IsWindowRoot)) { x += c._bounds.X; y += c._bounds.Y; }
            }
            return new Point(x, y);
        }

        // ------------------------------------------------------------------ appearance state
        public virtual string Text { get => _text; set { value ??= ""; if (_text == value) return; _text = value; OnTextChanged(EventArgs.Empty); } }
        public virtual Color BackColor { get => _back ?? _parent?.BackColor ?? DefaultBackColor; set { if (_back == value) return; _back = value; OnBackColorChanged(EventArgs.Empty); } }
        public virtual Color ForeColor { get => _fore ?? _parent?.ForeColor ?? DefaultForeColor; set { if (_fore == value) return; _fore = value; OnForeColorChanged(EventArgs.Empty); } }
        public virtual Font Font { get => _font ?? _parent?.Font ?? DefaultFont; set { if (_font == value) return; _font = value; OnFontChanged(EventArgs.Empty); } }
        public virtual Cursor Cursor { get => _cursor ?? _parent?.Cursor ?? DefaultCursor; set { if (_cursor == value) return; _cursor = value; OnCursorChanged(EventArgs.Empty); } }
        public virtual Image? BackgroundImage { get; set; }
        public virtual ImageLayout BackgroundImageLayout { get; set; }
        public virtual RightToLeft RightToLeft { get; set; }
        public void ResetBackColor() { _back = null; OnBackColorChanged(EventArgs.Empty); }
        public void ResetForeColor() { _fore = null; OnForeColorChanged(EventArgs.Empty); }
        public void ResetFont() { _font = null; OnFontChanged(EventArgs.Empty); }
        public void ResetText() { Text = ""; }
        public virtual bool Visible
        {
            get => _visible && (_parent == null || _parent.Visible);
            set => SetVisibleCore(value);
        }
        internal bool SelfVisible => _visible;
        internal void SetSelfVisible(bool v) { _visible = v; }
        protected virtual void SetVisibleCore(bool value)
        {
            if (_visible == value) { return; }
            _visible = value; OnVisibleChanged(EventArgs.Empty);
            if (value) { PerformLayout(this, "Visible"); }
            Invalidate(); _parent?.Invalidate(_bounds, false, true);
            if (_parent != null) _parent.PerformLayout(this, "Visible");
            if (!value && Window?.FocusedControl is Control fc && (fc == this || IsAncestorOf(fc))) Window.ClearFocus();
        }
        public void Show() => Visible = true;
        public void Hide() => Visible = false;
        public bool Enabled
        {
            get => _enabled && (_parent == null || _parent.Enabled);
            set { if (_enabled == value) return; _enabled = value; OnEnabledChanged(EventArgs.Empty); foreach (Control c in _controls) c.OnParentEnabledChanged(EventArgs.Empty); Invalidate(); }
        }
        private void OnParentEnabledChanged(EventArgs e) { OnEnabledChanged(e); foreach (Control c in _controls) c.OnParentEnabledChanged(e); }
        public virtual DockStyle Dock { get => _dock; set { if (_dock == value) return; _dock = value; OnDockChanged(EventArgs.Empty); _parent?.PerformLayout(this, "Dock"); } }
        public virtual AnchorStyles Anchor { get => _anchor; set { if (_anchor == value) return; _anchor = value; CaptureAnchor(); OnAnchorChanged(EventArgs.Empty); _parent?.PerformLayout(this, "Anchor"); } }
        public virtual bool AutoSize { get => _autoSize; set { if (_autoSize == value) return; _autoSize = value; OnAutoSizeChanged(EventArgs.Empty); PerformLayout(this, "AutoSize"); _parent?.PerformLayout(this, "AutoSize"); } }
        public virtual Size GetPreferredSize(Size proposedSize) => _bounds.Size;
        public Size PreferredSize => GetPreferredSize(Size.Empty);
        public virtual LayoutEngineDummy? LayoutEngine => null;

        // ------------------------------------------------------------------ tree
        public Control? Parent
        {
            get => _parent;
            set
            {
                if (_parent == value) return;
                if (value == this) throw new ArgumentException("A control cannot be its own parent.");
                if (_parent != null) _parent._controls.Remove(this);
                if (value != null) value._controls.Add(this);
            }
        }
        internal void SetParentInternal(Control? p)
        {
            var oldWin = Window; _parent = p;
            CaptureAnchor();
            OnParentChanged(EventArgs.Empty);
            if (p != null) { OnVisibleChanged(EventArgs.Empty); OnFontChanged(EventArgs.Empty); OnBackColorChanged(EventArgs.Empty); OnForeColorChanged(EventArgs.Empty); OnEnabledChanged(EventArgs.Empty); }
            else oldWin?.ControlRemoved(this);
        }
        public bool Contains(Control? c) { for (; c != null; c = c._parent) if (c == this) return true; return false; }
        internal bool IsAncestorOf(Control c) { for (var p = c._parent; p != null; p = p._parent) if (p == this) return true; return false; }
        public void BringToFront() { if (_parent == null) { Window?.Raise(this); return; } _parent._controls.SetIndex(this, 0); _parent.Invalidate(_bounds, false, true); }
        public void SendToBack() { if (_parent == null) return; _parent._controls.SetIndex(this, _parent._controls.Count - 1); _parent.Invalidate(_bounds, false, true); }
        public int GetChildIndex(Control c) => _controls.IndexOf(c);
        public void SetChildIndex(Control c, int i) { _controls.SetIndex(c, i); }
        public Control? GetChildAtPoint(Point p) { foreach (Control c in _controls) if (c._visible && c._bounds.Contains(p)) return c; return null; }
        public Control? GetChildAtPoint(Point p, GetChildAtPointSkip skip) => GetChildAtPoint(p);
        internal UiWindow? Window { get { var t = TopLevelControl; return t?._window; } }

        public class ControlCollection : IList<Control>, System.Collections.IList
        {
            private readonly List<Control> _l = new(); private readonly Control _owner;
            public ControlCollection(Control owner) { _owner = owner; }
            public Control Owner => _owner;
            public int Count => _l.Count;
            public bool IsReadOnly => false;
            public bool IsFixedSize => false; public bool IsSynchronized => false; public object SyncRoot => _l;
            public virtual Control this[int i] { get => _l[i]; set => throw new NotSupportedException(); }
            public virtual Control? this[string name] => _l.FirstOrDefault(c => c.Name == name);
            object? System.Collections.IList.this[int i] { get => _l[i]; set => throw new NotSupportedException(); }
            public virtual void Add(Control c)
            {
                if (c == null) return;
                if (c.Contains(_owner) && c != _owner) throw new ArgumentException("Cannot add a control that is an ancestor.");
                if (c._parent != null) c._parent._controls.RemoveCore(c);
                _l.Add(c); c.SetParentInternal(_owner);
                _owner.OnControlAdded(new ControlEventArgs(c));
                if (_owner._handleRaised) c.RaiseHandleTree();
                _owner.PerformLayout(c, "Parent"); _owner.Invalidate(c._bounds, false, true);
            }
            public virtual void Add(Control c, int column, int row) { Add(c); if (_owner is TableLayoutPanel t) t.SetCellPosition(c, new TableLayoutPanelCellPosition(column, row)); }
            public virtual void AddRange(Control[] cs) { _owner.SuspendLayout(); foreach (var c in cs) Add(c); _owner.ResumeLayout(true); }
            int System.Collections.IList.Add(object? v) { Add((Control)v!); return _l.Count - 1; }
            void System.Collections.IList.Insert(int i, object? v) => Insert(i, (Control)v!);
            void System.Collections.IList.Remove(object? v) => Remove((Control)v!);
            bool System.Collections.IList.Contains(object? v) => v is Control c && _l.Contains(c);
            int System.Collections.IList.IndexOf(object? v) => v is Control c ? _l.IndexOf(c) : -1;
            public void Insert(int i, Control c) { Add(c); SetIndex(c, i); }
            internal void RemoveCore(Control c) { if (_l.Remove(c)) { c.SetParentInternal(null); _owner.OnControlRemoved(new ControlEventArgs(c)); } }
            public virtual void Remove(Control? c) { if (c == null || !_l.Contains(c)) return; var r = c._bounds; RemoveCore(c); _owner.PerformLayout(c, "Parent"); _owner.Invalidate(r, false, true); }
            bool ICollection<Control>.Remove(Control c) { if (!_l.Contains(c)) return false; Remove(c); return true; }
            public void RemoveAt(int i) => Remove(_l[i]);
            public void RemoveByKey(string k) { var c = this[k]; if (c != null) Remove(c); }
            public virtual void Clear() { _owner.SuspendLayout(); foreach (var c in _l.ToArray()) Remove(c); _owner.ResumeLayout(true); }
            public bool Contains(Control c) => _l.Contains(c);
            public bool ContainsKey(string k) => this[k] != null;
            public int IndexOf(Control c) => _l.IndexOf(c);
            public void CopyTo(Control[] a, int i) => _l.CopyTo(a, i);
            public void CopyTo(Array a, int i) => ((System.Collections.ICollection)_l).CopyTo(a, i);
            public Control[] Find(string key, bool recursive) { var r = new List<Control>(); void W(Control p) { foreach (var c in p._controls._l) { if (c.Name == key) r.Add(c); if (recursive) W(c); } } W(_owner); return r.ToArray(); }
            internal void SetIndex(Control c, int i) { int cur = _l.IndexOf(c); if (cur < 0) return; i = Math.Clamp(i, 0, _l.Count - 1); if (cur == i) return; _l.RemoveAt(cur); _l.Insert(i, c); _owner.PerformLayout(c, "ChildIndex"); }
            public IEnumerator<Control> GetEnumerator() => _l.ToList().GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
            internal List<Control> Raw => _l;
        }

        // ------------------------------------------------------------------ layout
        public void SuspendLayout() { _layoutSuspend++; }
        public void ResumeLayout() => ResumeLayout(true);
        public void ResumeLayout(bool performLayout)
        {
            if (_layoutSuspend > 0) _layoutSuspend--;
            if (_layoutSuspend == 0 && performLayout && _layoutPending) PerformLayout();
        }
        public void PerformLayout() => PerformLayout(null, null);
        public void PerformLayout(Control? affected, string? prop)
        {
            if (_layoutSuspend > 0) { _layoutPending = true; return; }
            if (_inLayout) { _layoutPending = true; return; }
            _layoutPending = false; _inLayout = true;
            try { OnLayout(new LayoutEventArgs(affected, prop)); }
            finally { _inLayout = false; }
            Invalidate();
        }
        private bool _inLayout;
        protected virtual void OnLayout(LayoutEventArgs e) { DefaultLayout(); Layout?.Invoke(this, e); }
        public void CaptureAnchorPublic() => CaptureAnchor();
        internal void CaptureAnchor() { if (_parent != null) _anchorParentSize = _parent.DisplayRectangle.Size; }

        /// <summary>Dock then anchor (the WinForms default layout engine). Controls are docked from the back of the z-order to the front.</summary>
        internal virtual void DefaultLayout()
        {
            var disp = DisplayRectangle;
            var remaining = new Rectangle(disp.X + _padding.Left, disp.Y + _padding.Top, Math.Max(0, disp.Width - _padding.Horizontal), Math.Max(0, disp.Height - _padding.Vertical));
            var list = _controls.Raw;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var c = list[i];
                if (!c._visible) continue;
                switch (c._dock)
                {
                    case DockStyle.Top: c.SetBoundsInternal(remaining.X, remaining.Y, remaining.Width, c.Height); remaining = new Rectangle(remaining.X, remaining.Y + c.Height, remaining.Width, Math.Max(0, remaining.Height - c.Height)); break;
                    case DockStyle.Bottom: c.SetBoundsInternal(remaining.X, remaining.Bottom - c.Height, remaining.Width, c.Height); remaining = new Rectangle(remaining.X, remaining.Y, remaining.Width, Math.Max(0, remaining.Height - c.Height)); break;
                    case DockStyle.Left: c.SetBoundsInternal(remaining.X, remaining.Y, c.Width, remaining.Height); remaining = new Rectangle(remaining.X + c.Width, remaining.Y, Math.Max(0, remaining.Width - c.Width), remaining.Height); break;
                    case DockStyle.Right: c.SetBoundsInternal(remaining.Right - c.Width, remaining.Y, c.Width, remaining.Height); remaining = new Rectangle(remaining.X, remaining.Y, Math.Max(0, remaining.Width - c.Width), remaining.Height); break;
                    case DockStyle.Fill: c.SetBoundsInternal(remaining.X, remaining.Y, remaining.Width, remaining.Height); break;
                    default: c.ApplyAnchor(disp.Size); break;
                }
            }
        }
        private void ApplyAnchor(Size parentDisplay)
        {
            if (_anchorParentSize.IsEmpty) { _anchorParentSize = parentDisplay; return; }
            if ((_anchor & (AnchorStyles.Right | AnchorStyles.Bottom)) == 0 && (_anchor & (AnchorStyles.Left | AnchorStyles.Top)) == (AnchorStyles.Left | AnchorStyles.Top)) return;
            int dx = parentDisplay.Width - _anchorParentSize.Width, dy = parentDisplay.Height - _anchorParentSize.Height;
            if (dx == 0 && dy == 0) return;
            int x = _bounds.X, y = _bounds.Y, w = _bounds.Width, h = _bounds.Height;
            bool l = (_anchor & AnchorStyles.Left) != 0, r = (_anchor & AnchorStyles.Right) != 0, t = (_anchor & AnchorStyles.Top) != 0, b = (_anchor & AnchorStyles.Bottom) != 0;
            if (r && !l) x += dx; else if (r && l) w += dx; else if (!l && !r) x += dx / 2;
            if (b && !t) y += dy; else if (b && t) h += dy; else if (!t && !b) y += dy / 2;
            _anchorParentSize = parentDisplay;
            SetBoundsInternal(x, y, w, h);
        }
        public virtual event LayoutEventHandler? Layout;

        // ------------------------------------------------------------------ invalidate
        public void Invalidate() => Invalidate(false);
        public void Invalidate(bool invalidateChildren) => Invalidate(ClientRectangle, invalidateChildren, false);
        public void Invalidate(Rectangle r) => Invalidate(r, false, false);
        public void Invalidate(Rectangle r, bool invalidateChildren) => Invalidate(r, invalidateChildren, false);
        public void Invalidate(Region r) => Invalidate();
        internal void Invalidate(Rectangle r, bool children, bool inParentCoords)
        {
            if (_disposed) return;
            var win = Window; if (win == null) return;
            // r is in this control's client coordinates, or (inParentCoords) the same coordinates as this control's children bounds
            var o = ClientScreenOrigin();
            var rr = new Rectangle(r.X + o.X, r.Y + o.Y, r.Width, r.Height);
            if (MixDock.Compat.Host.UiStats.On) MixDock.Compat.Host.UiStats.Note(this, rr);
            win.Invalidate(rr);
        }
        public void Update() { Window?.PaintNow(); }
        public virtual void Refresh() { Invalidate(true); Update(); }

        // ------------------------------------------------------------------ invoke
        public bool InvokeRequired => !UiThread.IsUiThread;
        public IAsyncResult BeginInvoke(Delegate method) => BeginInvoke(method, null);
        public IAsyncResult BeginInvoke(Delegate method, params object?[]? args) => UiThread.Post(method, args);
        public object? EndInvoke(IAsyncResult r) { r.AsyncWaitHandle.WaitOne(); return ((UiThread.Pending)r).Result; }
        public object? Invoke(Delegate method) => Invoke(method, null);
        public object? Invoke(Delegate method, params object?[]? args)
        {
            if (UiThread.IsUiThread) return method.DynamicInvoke(args);
            var p = UiThread.Post(method, args, true); p.AsyncWaitHandle.WaitOne();
            if (p.Error != null) throw new System.Reflection.TargetInvocationException(p.Error);
            return p.Result;
        }
        public T Invoke<T>(Func<T> f) => (T)Invoke((Delegate)f)!;
        public void Invoke(Action a) => Invoke((Delegate)a);

        // ------------------------------------------------------------------ misc
        public void CreateControl() { }
        protected virtual void CreateHandle() { }
        protected virtual void DestroyHandle() { }
        protected void RecreateHandle() { }
        public Graphics CreateGraphics() => Graphics.FromHwnd(_handle);
        public virtual void ResetCursor() { _cursor = null; }
        public bool Capture
        {
            get => Window?.CaptureControl == this;
            set { var w = Window; if (w == null) return; if (value) w.SetCapture(this); else if (w.CaptureControl == this) w.ReleaseCapture(); }
        }
        public virtual bool Focused => Window?.FocusedControl == this;
        public virtual bool ContainsFocus => Window?.FocusedControl is Control f && (f == this || IsAncestorOf(f));
        public bool CanFocus => _visible && Enabled && Visible;
        public bool CanSelect => GetStyle(ControlStyles.Selectable) && Enabled && Visible;
        public bool Focus() { if (!CanFocus) return false; var w = Window; if (w == null) { _pendingFocus = true; return false; } w.SetFocus(this); return true; }
        internal bool _pendingFocus;
        public void Select() { if (CanSelect || this is Form) Focus(); }
        protected virtual void Select(bool directed, bool forward) => Select();
        public bool SelectNextControl(Control? ctl, bool forward, bool tabStopOnly, bool nested, bool wrap)
        {
            var all = new List<Control>(); void Collect(Control p) { var l = p._controls.Raw.ToList(); l.Sort((a, b) => a.TabIndex != b.TabIndex ? a.TabIndex.CompareTo(b.TabIndex) : p._controls.IndexOf(b).CompareTo(p._controls.IndexOf(a))); foreach (var c in l) { if (c.Visible && c.Enabled && c.CanSelect && (!tabStopOnly || c.TabStop)) all.Add(c); if (nested || !(c is Form)) Collect(c); } }
            Collect(this);
            if (all.Count == 0) return false;
            int i = ctl == null ? -1 : all.IndexOf(ctl);
            int n = forward ? i + 1 : i - 1;
            if (n >= all.Count) { if (!wrap) return false; n = 0; } if (n < 0) { if (!wrap) return false; n = all.Count - 1; }
            all[n].Focus(); return true;
        }
        public Control? GetNextControl(Control? ctl, bool forward) => null;
        public void ScrollControlIntoView() { }
        public virtual bool PreProcessMessage(ref Message m) => false;
        public void DrawToBitmap(Bitmap bitmap, Rectangle targetBounds)
        {
            using var canvas = new SKCanvas(bitmap.Sk);
            canvas.Save(); canvas.Translate(targetBounds.X, targetBounds.Y);
            canvas.ClipRect(new SKRect(0, 0, Math.Min(targetBounds.Width, Math.Max(_bounds.Width, 1)), Math.Min(targetBounds.Height, Math.Max(_bounds.Height, 1))));
            PaintTree(canvas, null, true);
            canvas.Restore();
        }
        public Rectangle RectangleToScreenPublic(Rectangle r) => RectangleToScreen(r);
        protected virtual void WndProc(ref Message m) { }
        protected virtual void DefWndProc(ref Message m) { }
        protected virtual void OnNotifyMessage(Message m) { }
        protected virtual bool ProcessCmdKey(ref Message msg, Keys keyData) => false;
        protected virtual bool ProcessDialogKey(Keys keyData) => false;
        protected virtual bool ProcessDialogChar(char c) => false;
        protected virtual bool ProcessMnemonic(char c) => false;
        protected virtual bool ProcessKeyPreview(ref Message m) => false;
        protected virtual bool IsInputKey(Keys keyData) => false;
        protected virtual bool IsInputChar(char c) => false;
        public static bool IsKeyLocked(Keys k) => false;
        protected virtual AccessibleObject? CreateAccessibilityInstance() => null;

        protected override void Dispose(bool disposing)
        {
            if (_disposed) return;
            Disposing = true;
            if (disposing)
            {
                var w = Window; if (w != null) { w.ControlRemoved(this); }
                foreach (var c in _controls.Raw.ToArray()) { c.Dispose(); }
                _parent?._controls.RemoveCore(this);
                Invalidate();
            }
            _disposed = true;
            base.Dispose(disposing);
        }
        public override string ToString() => $"{GetType().FullName}, Text: {Text}";
    }

    public class AccessibleObject { }
    public enum BoundsSpecified { None = 0, X = 1, Y = 2, Location = 3, Width = 4, Height = 8, Size = 12, All = 15 }
    public enum GetChildAtPointSkip { None = 0, Invisible = 1, Disabled = 2, Transparent = 4 }
    public enum ImeMode { Inherit = -1, NoControl = 0, On = 1, Off = 2, Disable = 3 }
    public class BindingContextDummy { }
    public class IContainerControlDummy { }
    public class LayoutEngineDummy { }
}
