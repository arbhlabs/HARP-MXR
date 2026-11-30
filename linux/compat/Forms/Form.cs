using System.ComponentModel;
using System.Drawing;
using MixDock.Compat.Host;
using SkiaSharp;

namespace System.Windows.Forms
{
    public interface IButtonControl
    {
        DialogResult DialogResult { get; set; }
        void NotifyDefault(bool value);
        void PerformClick();
    }

    internal enum NcPart { Client, Caption, CloseBox, Border }

    /// <summary>A top-level form. The first form shown is the window itself (no chrome); every other form is an overlay layer inside that window with a drawn title bar.</summary>
    public class Form : ContainerControl
    {
        internal const int TitleH = 30, BorderW = 1, CloseW = 34;
        private FormBorderStyle _border = FormBorderStyle.Sizable;
        private bool _open, _modal, _loaded, _closing, _showInTaskbar = true, _controlBox = true, _topMost;
        private DialogResult _result;
        private FormWindowState _state;
        private double _opacity = 1;
        private IButtonControl? _accept, _cancel;
        private Form? _owner;
        private Control? _prevFocus;
        private Icon? _icon;

        public Form()
        {
            SetSelfVisible(false);
            SetStyle(ControlStyles.Selectable, false);
            UpdateChrome();
        }

        // ------------------------------------------------------------------ properties
        protected override Size DefaultSize => new(300, 300);
        public FormBorderStyle FormBorderStyle { get => _border; set { if (_border == value) return; _border = value; UpdateChrome(); } }
        public FormStartPosition StartPosition { get; set; } = FormStartPosition.WindowsDefaultLocation;
        public FormWindowState WindowState
        {
            get => _state;
            set { if (_state == value) return; _state = value; if (IsWindowRoot) Window?.Host?.SetState(value, _border == FormBorderStyle.None); }
        }
        public bool ShowInTaskbar { get => _showInTaskbar; set => _showInTaskbar = value; }
        public bool TopMost { get => _topMost; set => _topMost = value; }
        public double Opacity { get => _opacity; set { _opacity = Math.Clamp(value, 0, 1); } }
        public Icon? Icon { get => _icon; set => _icon = value; }
        public bool ShowIcon { get; set; } = true;
        public bool MaximizeBox { get; set; } = true;
        public bool MinimizeBox { get; set; } = true;
        public bool ControlBox { get => _controlBox; set { _controlBox = value; Invalidate(); } }
        public bool KeyPreview { get; set; }
        public bool Modal => _modal;
        public bool IsMdiContainer { get; set; }
        public Form? MdiParent { get; set; }
        public SizeGripStyle SizeGripStyle { get; set; }
        public Rectangle DesktopBounds { get => Bounds; set => Bounds = value; }
        public Point DesktopLocation { get => Location; set => Location = value; }
        public Rectangle RestoreBounds => Bounds;
        public IButtonControl? AcceptButton { get => _accept; set { _accept = value; } }
        public IButtonControl? CancelButton { get => _cancel; set { _cancel = value; } }
        public Form? Owner { get => _owner; set => _owner = value; }
        public Form[] OwnedForms => Array.Empty<Form>();
        public DialogResult DialogResult { get => _result; set { _result = value; if (_modal && value != DialogResult.None) Close(); } }
        public override string Text { get => base.Text; set { base.Text = value; if (IsWindowRoot) Window?.Host?.SetTitle(value); Invalidate(); } }
        public bool IsRestrictedWindow => false;
        public Size AutoScaleBaseSize { get; set; }
        protected virtual bool ShowWithoutActivation => false;
        protected override bool ScaleChildren => true;
        internal bool IsWindowRoot { get; set; }
        internal bool IsOpen => _open;
        internal bool IsModal => _modal;
        internal bool OffscreenRequested { get; private set; }
        internal bool WantsHiddenWindow => ShowWithoutActivation && _opacity <= 0.01;

        public event EventHandler? Load, Shown, Activated, Deactivate, ResizeBegin, ResizeEnd, MinimumSizeChanged, MaximumSizeChanged, DpiChanged, InputLanguageChanged;
        public event FormClosingEventHandler? FormClosing;
        public event FormClosedEventHandler? FormClosed;
        public event CancelEventHandler? Closing;
        public event EventHandler? Closed;

        protected virtual void OnLoad(EventArgs e) => Load?.Invoke(this, e);
        protected virtual void OnShown(EventArgs e) => Shown?.Invoke(this, e);
        protected virtual void OnActivated(EventArgs e) => Activated?.Invoke(this, e);
        protected virtual void OnDeactivate(EventArgs e) => Deactivate?.Invoke(this, e);
        protected virtual void OnFormClosing(FormClosingEventArgs e) { FormClosing?.Invoke(this, e); if (!e.Cancel) { var ce = new CancelEventArgs(); Closing?.Invoke(this, ce); if (ce.Cancel) e.Cancel = true; } }
        protected virtual void OnFormClosed(FormClosedEventArgs e) { FormClosed?.Invoke(this, e); Closed?.Invoke(this, EventArgs.Empty); }
        protected override void OnHandleCreated(EventArgs e) => base.OnHandleCreated(e);
        internal void RaiseActivated() { OnActivated(EventArgs.Empty); }
        internal void RaiseDeactivate() { OnDeactivate(EventArgs.Empty); }

        // ------------------------------------------------------------------ chrome geometry
        internal bool HasChrome => !IsWindowRoot && _border != FormBorderStyle.None;
        internal bool HasTitle => HasChrome && _border is not (FormBorderStyle.None);
        private void UpdateChrome()
        {
            var cs = ClientSize;
            NonClientExtra = HasChrome ? new Size(2 * BorderW, 2 * BorderW + TitleH) : Size.Empty;
            SetBoundsInternal(Left, Top, cs.Width + NonClientExtra.Width, cs.Height + NonClientExtra.Height);
            Invalidate();
        }
        internal override Point ClientOffset => HasChrome ? new Point(BorderW, BorderW + TitleH) : Point.Empty;
        internal NcPart NcHitTest(Point p)
        {
            if (!HasChrome) return NcPart.Client;
            if (p.Y < BorderW + TitleH)
            {
                if (_controlBox && p.X >= Width - BorderW - CloseW) return NcPart.CloseBox;
                return NcPart.Caption;
            }
            if (p.X < BorderW || p.Y >= Height - BorderW || p.X >= Width - BorderW) return NcPart.Border;
            return NcPart.Client;
        }
        internal override void PaintNonClient(SKCanvas c)
        {
            if (!HasChrome) return;
            using var fill = new SKPaint { Color = new SKColor(22, 26, 33) };
            c.DrawRect(new SKRect(0, 0, Width, BorderW + TitleH), fill);
            using var edge = new SKPaint { Color = new SKColor(58, 66, 80), Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            c.DrawRect(new SKRect(.5f, .5f, Width - .5f, Height - .5f), edge);
            using var line = new SKPaint { Color = new SKColor(58, 66, 80) };
            c.DrawRect(new SKRect(0, BorderW + TitleH - 1, Width, BorderW + TitleH), line);
            using var g = Graphics.FromCanvas(c);
            using var f = new Font(FontFamily.GenericSansSerif.Name, 9.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, Text, f, new Rectangle(12, BorderW, Width - 24 - CloseW, TitleH), Color.FromArgb(232, 236, 242), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (_controlBox)
            {
                using var x = new SKPaint { Color = new SKColor(170, 178, 192), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round };
                float cx = Width - BorderW - CloseW / 2f, cy = BorderW + TitleH / 2f;
                c.DrawLine(cx - 5, cy - 5, cx + 5, cy + 5, x); c.DrawLine(cx + 5, cy - 5, cx - 5, cy + 5, x);
            }
        }
        protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified specified)
        {
            if (IsWindowRoot) { x = 0; y = 0; }
            base.SetBoundsCore(x, y, w, h, specified);
            if (IsWindowRoot) { var win = Window; if (win != null) { win.Resize(Width, Height, false); win.Host?.SetMinMax(MinimumSize, MaximumSize); } }
        }

        // ------------------------------------------------------------------ show / hide / close
        protected override void SetVisibleCore(bool value)
        {
            if (value) ShowCore(); else HideCore();
        }
        public void Show(IWin32Window? owner) { _owner = owner as Form; Visible = true; }

        private void ShowCore()
        {
            if (_open || IsDisposed) { if (_open) Activate(); return; }
            UiThread.Ensure(); OffscreenRequested = Left <= -10000 || WantsHiddenWindow;
            var win = UiWindow.Primary;
            bool root = win?.Root == null;
            if (root)
            {
                IsWindowRoot = true;
                var cs = ClientSize; NonClientExtra = Size.Empty; SetBoundsInternal(0, 0, cs.Width, cs.Height);
                win = UiWindow.Create(this);
            }
            if (!_loaded) { _loaded = true; OnHandleCreated(EventArgs.Empty); OnLoad(EventArgs.Empty); }
            _open = true; if (!Application.Forms.Contains(this)) Application.Forms.Add(this);
            base.SetVisibleCore(true);
            PerformLayout();
            if (_opacity > 0.01 || root)
            {
                if (!root) Place(win!);
                win!.AddLayer(this);
                if (root) { win.Host?.SetMinMax(MinimumSize, MaximumSize); if (_state != FormWindowState.Normal) win.Host?.SetState(_state, _border == FormBorderStyle.None); }
            }
            if (!root && _opacity > 0.01)
            {
                _prevFocus = win!.FocusedControl;
                if (!ShowWithoutActivation) { win.Raise(this); Activate(); SelectNextControl(null, true, true, true, false); }
            }
            if (root) Window?.Host?.ShowWindow(!OffscreenRequested);
            Invalidate();
            UiThread.Post(new Action(() => { if (_open && !IsDisposed) OnShown(EventArgs.Empty); }), null);
        }

        private void Place(UiWindow win)
        {
            int ww = win.Width, wh = win.Height;
            if (Width > ww - 8 || Height > wh - 8) SetBoundsInternal(Left, Top, Math.Min(Width, Math.Max(100, ww - 8)), Math.Min(Height, Math.Max(80, wh - 8)));
            int x = Left, y = Top;
            switch (StartPosition)
            {
                case FormStartPosition.Manual: break;
                default: x = (ww - Width) / 2; y = (wh - Height) / 2; break;
            }
            SetBoundsInternal(Math.Max(0, Math.Min(x, ww - Width)), Math.Max(0, Math.Min(y, wh - Height)), Width, Height);
        }

        private void HideCore()
        {
            if (!_open) { base.SetVisibleCore(false); return; }
            _open = false; Application.Forms.Remove(this);
            var win = Window;
            base.SetVisibleCore(false);
            if (win != null)
            {
                win.RemoveLayer(this);
                if (win.FocusedControl == null && _prevFocus != null && !_prevFocus.IsDisposed && _prevFocus.Visible) win.SetFocus(_prevFocus);
                if (IsWindowRoot) win.Host?.ShowWindow(false);
            }
        }

        public void Activate() { var w = Window; if (w == null) return; if (w.TopForm != this && !IsPopup) w.Raise(this); }

        public void Close()
        {
            if (_closing || IsDisposed) return;
            _closing = true;
            try
            {
                var e = new FormClosingEventArgs(CloseReason.UserClosing, false);
                OnFormClosing(e);
                if (e.Cancel) { _result = DialogResult.None; return; }
                HideCore();
                OnFormClosed(new FormClosedEventArgs(CloseReason.UserClosing));
            }
            finally { _closing = false; }
            if (!_modal) Dispose();
        }

        public DialogResult ShowDialog() => ShowDialog(null);
        public DialogResult ShowDialog(IWin32Window? owner)
        {
            if (_open) throw new InvalidOperationException("Form is already visible.");
            _owner = owner as Form ?? owner?.AsForm();
            _result = DialogResult.None; _modal = true;
            try
            {
                Visible = true;
                bool headless = UiWindow.Primary?.IsHeadless ?? true;
                // without a pump driving real input (headless runs) a dialog that nobody closes would hang: give it a few seconds
                Application.RunLoop(() => !_open || IsDisposed, headless ? 4000 : -1);
                if (_open) { _result = DialogResult.Cancel; HideCore(); }
            }
            finally { _modal = false; }
            return _result;
        }

        internal void SyncWindowState(FormWindowState s) { _state = s; }

        // ------------------------------------------------------------------ keys
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if ((keyData & (Keys.Control | Keys.Alt)) == 0)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Return when _accept != null && ((Control)_accept).Enabled && ((Control)_accept).Visible:
                        if (Window?.FocusedControl is IButtonControl && Window.FocusedControl != _accept) return false;
                        _accept.PerformClick(); return true;
                    case Keys.Escape when _cancel != null && ((Control)_cancel).Enabled:
                        _cancel.PerformClick(); return true;
                    case Keys.Tab:
                        return SelectNextControl(Window?.FocusedControl, (keyData & Keys.Shift) == 0, true, true, true);
                }
            }
            return base.ProcessDialogKey(keyData);
        }

        public void CenterToScreen() { var w = Window; if (w != null) SetBoundsInternal((w.Width - Width) / 2, (w.Height - Height) / 2, Width, Height); StartPosition = FormStartPosition.CenterScreen; }
        public void CenterToParent() => CenterToScreen();
        public void SetDesktopBounds(int x, int y, int w, int h) => SetBounds(x, y, w, h);
        public void SetDesktopLocation(int x, int y) => Location = new Point(x, y);

        protected override void Dispose(bool disposing)
        {
            Application.Forms.Remove(this);
            if (_open) { _open = false; Window?.RemoveLayer(this); }
            base.Dispose(disposing);
        }
    }

    public enum SizeGripStyle { Auto = 0, Show = 1, Hide = 2 }

    internal static class Win32WindowExt
    {
        internal static Form? AsForm(this IWin32Window w) => w is Control c ? c.FindForm() : null;
    }
}
