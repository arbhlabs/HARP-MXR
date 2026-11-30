using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms
{
    public partial class Control
    {
        // ---- events (WinForms names)
        public event EventHandler? Click, DoubleClick, MouseEnter, MouseLeave, MouseHover, MouseCaptureChanged, GotFocus, LostFocus, Enter, Leave,
            TextChanged, BackColorChanged, ForeColorChanged, FontChanged, CursorChanged, EnabledChanged, VisibleChanged, ParentChanged, Resize, SizeChanged,
            ClientSizeChanged, LocationChanged, Move, DockChanged, AnchorChanged, AutoSizeChanged, PaddingChanged, MarginChanged, HandleCreated, HandleDestroyed,
            Validated, BackgroundImageChanged, StyleChanged, SystemColorsChanged, RightToLeftChanged, TabStopChanged, TabIndexChanged, ContextMenuStripChanged,
            DragLeave, QueryAccessibilityHelp2, DpiChanged2;
        public event MouseEventHandler? MouseDown, MouseUp, MouseMove, MouseWheel, MouseClick, MouseDoubleClick;
        public event KeyEventHandler? KeyDown, KeyUp;
        public event KeyPressEventHandler? KeyPress;
        public event PreviewKeyDownEventHandler? PreviewKeyDown;
        public event PaintEventHandler? Paint;
        public event ControlEventHandler? ControlAdded, ControlRemoved;
        public event CancelEventHandler? Validating;
        public event DragEventHandler? DragEnter, DragOver, DragDrop;
        public event EventHandler<HelpEventArgs>? HelpRequested2;
        public event UICuesEventHandler? ChangeUICues;
        public event InvalidateEventHandler? Invalidated;

        // ---- virtuals
        protected virtual void OnClick(EventArgs e) => Click?.Invoke(this, e);
        protected virtual void OnDoubleClick(EventArgs e) => DoubleClick?.Invoke(this, e);
        protected virtual void OnMouseClick(MouseEventArgs e) => MouseClick?.Invoke(this, e);
        protected virtual void OnMouseDoubleClick(MouseEventArgs e) => MouseDoubleClick?.Invoke(this, e);
        protected virtual void OnMouseDown(MouseEventArgs e) => MouseDown?.Invoke(this, e);
        protected virtual void OnMouseUp(MouseEventArgs e) => MouseUp?.Invoke(this, e);
        protected virtual void OnMouseMove(MouseEventArgs e) => MouseMove?.Invoke(this, e);
        protected virtual void OnMouseWheel(MouseEventArgs e) => MouseWheel?.Invoke(this, e);
        protected virtual void OnMouseEnter(EventArgs e) => MouseEnter?.Invoke(this, e);
        protected virtual void OnMouseLeave(EventArgs e) => MouseLeave?.Invoke(this, e);
        protected virtual void OnMouseHover(EventArgs e) => MouseHover?.Invoke(this, e);
        protected virtual void OnMouseCaptureChanged(EventArgs e) => MouseCaptureChanged?.Invoke(this, e);
        protected virtual void OnKeyDown(KeyEventArgs e) => KeyDown?.Invoke(this, e);
        protected virtual void OnKeyUp(KeyEventArgs e) => KeyUp?.Invoke(this, e);
        protected virtual void OnKeyPress(KeyPressEventArgs e) => KeyPress?.Invoke(this, e);
        protected virtual void OnPreviewKeyDown(PreviewKeyDownEventArgs e) => PreviewKeyDown?.Invoke(this, e);
        protected virtual void OnGotFocus(EventArgs e) => GotFocus?.Invoke(this, e);
        protected virtual void OnLostFocus(EventArgs e) => LostFocus?.Invoke(this, e);
        protected virtual void OnEnter(EventArgs e) => Enter?.Invoke(this, e);
        protected virtual void OnLeave(EventArgs e) => Leave?.Invoke(this, e);
        protected virtual void OnValidating(CancelEventArgs e) => Validating?.Invoke(this, e);
        protected virtual void OnValidated(EventArgs e) => Validated?.Invoke(this, e);
        protected virtual void OnTextChanged(EventArgs e) { TextChanged?.Invoke(this, e); Invalidate(); }
        protected virtual void OnBackColorChanged(EventArgs e) { BackColorChanged?.Invoke(this, e); Invalidate(); foreach (Control c in _controls) c.OnParentBackColorChanged(e); }
        protected virtual void OnForeColorChanged(EventArgs e) { ForeColorChanged?.Invoke(this, e); Invalidate(); foreach (Control c in _controls) c.OnParentForeColorChanged(e); }
        protected virtual void OnFontChanged(EventArgs e) { FontChanged?.Invoke(this, e); foreach (Control c in _controls) c.OnParentFontChanged(e); PerformLayout(this, "Font"); Invalidate(); }
        private void OnParentBackColorChanged(EventArgs e) { if (_back == null) OnBackColorChanged(e); }
        private void OnParentForeColorChanged(EventArgs e) { if (_fore == null) OnForeColorChanged(e); }
        private void OnParentFontChanged(EventArgs e) { if (_font == null) OnFontChanged(e); }
        protected virtual void OnCursorChanged(EventArgs e) => CursorChanged?.Invoke(this, e);
        protected virtual void OnEnabledChanged(EventArgs e) { EnabledChanged?.Invoke(this, e); Invalidate(); }
        protected virtual void OnVisibleChanged(EventArgs e) { VisibleChanged?.Invoke(this, e); foreach (Control c in _controls) if (c._visible) c.OnVisibleChanged(e); }
        protected virtual void OnParentChanged(EventArgs e) => ParentChanged?.Invoke(this, e);
        protected virtual void OnResize(EventArgs e) => Resize?.Invoke(this, e);
        protected virtual void OnSizeChanged(EventArgs e) { SizeChanged?.Invoke(this, e); OnResize(e); }
        protected virtual void OnClientSizeChanged(EventArgs e) => ClientSizeChanged?.Invoke(this, e);
        protected virtual void OnLocationChanged(EventArgs e) => LocationChanged?.Invoke(this, e);
        protected virtual void OnMove(EventArgs e) => Move?.Invoke(this, e);
        protected virtual void OnDockChanged(EventArgs e) => DockChanged?.Invoke(this, e);
        protected virtual void OnAnchorChanged(EventArgs e) => AnchorChanged?.Invoke(this, e);
        protected virtual void OnAutoSizeChanged(EventArgs e) => AutoSizeChanged?.Invoke(this, e);
        protected virtual void OnPaddingChanged(EventArgs e) => PaddingChanged?.Invoke(this, e);
        protected virtual void OnMarginChanged(EventArgs e) => MarginChanged?.Invoke(this, e);
        protected virtual void OnHandleCreated(EventArgs e) => HandleCreated?.Invoke(this, e);
        protected virtual void OnHandleDestroyed(EventArgs e) => HandleDestroyed?.Invoke(this, e);
        protected virtual void OnControlAdded(ControlEventArgs e) => ControlAdded?.Invoke(this, e);
        protected virtual void OnControlRemoved(ControlEventArgs e) => ControlRemoved?.Invoke(this, e);
        protected virtual void OnSystemColorsChanged(EventArgs e) => SystemColorsChanged?.Invoke(this, e);
        protected virtual void OnBackgroundImageChanged(EventArgs e) => BackgroundImageChanged?.Invoke(this, e);
        protected virtual void OnContextMenuStripChanged(EventArgs e) => ContextMenuStripChanged?.Invoke(this, e);
        protected virtual void OnDragEnter(DragEventArgs e) => DragEnter?.Invoke(this, e);
        protected virtual void OnDragOver(DragEventArgs e) => DragOver?.Invoke(this, e);
        protected virtual void OnDragDrop(DragEventArgs e) => DragDrop?.Invoke(this, e);
        protected virtual void OnDragLeave(EventArgs e) => DragLeave?.Invoke(this, e);
        protected virtual void OnInvalidated(InvalidateEventArgs e) => Invalidated?.Invoke(this, e);
        protected virtual void OnDpiChanged(DpiChangedEventArgs e) { }
        protected virtual void OnPaint(PaintEventArgs e) => Paint?.Invoke(this, e);
        protected virtual void OnPaintBackground(PaintEventArgs e)
        {
            var c = BackColor;
            if (c.A == 0 && !GetStyle(ControlStyles.Opaque)) return;       // transparent: parent paint shows through
            if (GetStyle(ControlStyles.SupportsTransparentBackColor) && c.A < 255) { using var b = new SolidBrush(c); e.Graphics.FillRectangle(b, e.ClipRectangle); return; }
            using var br = new SolidBrush(c.A == 255 ? c : Color.FromArgb(255, c)); e.Graphics.FillRectangle(br, e.ClipRectangle);
        }
        protected virtual void OnQueryContinueDrag(QueryContinueDragEventArgs e) { }
        protected virtual void OnGiveFeedback(GiveFeedbackEventArgs e) { }
        protected virtual void OnChangeUICues(UICuesEventArgs e) => ChangeUICues?.Invoke(this, e);
        protected virtual void OnImeModeChanged(EventArgs e) { }
        protected virtual void OnTabStopChanged(EventArgs e) => TabStopChanged?.Invoke(this, e);
        protected virtual void OnTabIndexChanged(EventArgs e) => TabIndexChanged?.Invoke(this, e);
        protected virtual void OnRightToLeftChanged(EventArgs e) => RightToLeftChanged?.Invoke(this, e);
        protected virtual void OnStyleChanged(EventArgs e) => StyleChanged?.Invoke(this, e);
        protected virtual void OnCreateControl() { }
        protected void InvokeOnClick(Control? c, EventArgs e) => c?.OnClick(e);
        protected void RaiseKeyEvent(object key, KeyEventArgs e) { }
        protected void RaiseMouseEvent(object key, MouseEventArgs e) { }
        protected void InvokePaint(Control c, PaintEventArgs e) => c.OnPaint(e);
        protected void InvokePaintBackground(Control c, PaintEventArgs e) => c.OnPaintBackground(e);
        protected virtual void NotifyInvalidate(Rectangle r) { }

        // handlers used by the input router (internal entry points that fire the protected virtuals)
        internal void RaiseMouseDown(MouseEventArgs e) => OnMouseDown(e);
        internal void RaiseMouseUp(MouseEventArgs e) => OnMouseUp(e);
        internal void RaiseMouseMove(MouseEventArgs e) => OnMouseMove(e);
        internal void RaiseMouseWheel(MouseEventArgs e) => OnMouseWheel(e);
        internal void RaiseMouseEnter() => OnMouseEnter(EventArgs.Empty);
        internal void RaiseMouseLeave() => OnMouseLeave(EventArgs.Empty);
        internal void RaiseClick(MouseEventArgs e) { OnClick(e); OnMouseClick(e); }
        internal void RaiseDoubleClick(MouseEventArgs e) { OnDoubleClick(e); OnMouseDoubleClick(e); }
        internal void RaiseCaptureChanged() => OnMouseCaptureChanged(EventArgs.Empty);
        internal void RaiseKeyDown(KeyEventArgs e) => OnKeyDown(e);
        internal void RaiseKeyUp(KeyEventArgs e) => OnKeyUp(e);
        internal void RaiseKeyPress(KeyPressEventArgs e) => OnKeyPress(e);
        internal void RaiseGotFocus() { OnEnter(EventArgs.Empty); OnGotFocus(EventArgs.Empty); }
        internal void RaiseLostFocus() { OnLostFocus(EventArgs.Empty); OnLeave(EventArgs.Empty); }
        internal bool InputKey(Keys k) => IsInputKey(k);
        internal bool DialogKey(Keys k) => ProcessDialogKey(k);
        internal bool CmdKey(Keys k) { var m = new Message(); return ProcessCmdKey(ref m, k); }
        internal void RaiseParentVisible() { }
        internal void RaiseHandleCreated() => OnHandleCreated(EventArgs.Empty);
        internal bool _handleRaised;
        /// <summary>WinForms raises HandleCreated on every control once its window exists. Controls start their timers there
        /// (the waveform strips do), so the whole tree gets it when the form is first shown, and late additions get it on Add.</summary>
        internal void RaiseHandleTree()
        {
            if (!_handleRaised) { _handleRaised = true; try { OnHandleCreated(EventArgs.Empty); } catch (Exception ex) { Application.OnThreadException(ex); } }
            foreach (var c in _controls.Cast<Control>().ToArray()) c.RaiseHandleTree();
        }
        internal void RaiseDragEnter(DragEventArgs e) => OnDragEnter(e);
        internal void RaiseDragDrop(DragEventArgs e) => OnDragDrop(e);
        internal void RaiseDpi(int dpi) { DeviceDpiValue = dpi; OnDpiChanged(new DpiChangedEventArgs(96, dpi)); foreach (Control c in _controls) c.RaiseDpi(dpi); }
        internal void InvokeDpiBefore() => OnDpiChangedBeforeParent(EventArgs.Empty);
    }

    public class DpiChangedEventArgs : EventArgs { public int DeviceDpiOld { get; } public int DeviceDpiNew { get; } public bool Cancel { get; set; } public DpiChangedEventArgs(int o, int n) { DeviceDpiOld = o; DeviceDpiNew = n; } }
    public class HelpEventArgs : EventArgs { public Point MousePos { get; } public bool Handled { get; set; } public HelpEventArgs(Point p) { MousePos = p; } }
    public class InvalidateEventArgs : EventArgs { public Rectangle InvalidRect { get; } public InvalidateEventArgs(Rectangle r) { InvalidRect = r; } }
    public delegate void InvalidateEventHandler(object? sender, InvalidateEventArgs e);
    public class UICuesEventArgs : EventArgs { }
    public delegate void UICuesEventHandler(object? sender, UICuesEventArgs e);
    public class QueryContinueDragEventArgs : EventArgs { }
    public class GiveFeedbackEventArgs : EventArgs { }
    public delegate void PreviewKeyDownEventHandler(object? sender, PreviewKeyDownEventArgs e);
}
