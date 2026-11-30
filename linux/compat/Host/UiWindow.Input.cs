using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MixDock.Compat.Host
{
    /// <summary>Input routing: SDL events (already translated to WinForms terms by SdlHost) to the Control tree.</summary>
    internal sealed partial class UiWindow
    {
        private Control? _hover;
        private readonly Dictionary<MouseButtons, Control> _downOn = new();
        private readonly HashSet<MouseButtons> _dblDown = new();
        private Form? _dragForm; private Point _dragGrab;
        private Form? _ncDown;

        // ------------------------------------------------------------------ hit testing
        /// <summary>Deepest control at window point `p` among the layers that can receive input (the modal form blocks everything below it).</summary>
        internal Control? HitAt(Point p, out Control? layer, out NcPart nc)
        {
            layer = null; nc = NcPart.Client;
            int modal = ModalIndex;
            for (int i = Layers.Count - 1; i >= 0; i--)
            {
                var l = Layers[i];
                if (!l.SelfVisible) continue;
                var lb = LayerBounds(l);
                if (!lb.Contains(p)) { if (i == modal) return null; continue; }
                if (i < modal) return null;
                layer = l;
                if (l is Form f && !f.IsWindowRoot)
                {
                    nc = f.NcHitTest(new Point(p.X - lb.X, p.Y - lb.Y));
                    if (nc != NcPart.Client) return null;
                }
                var o = l.ClientScreenOrigin();
                return Deepest(l, new Point(p.X - o.X, p.Y - o.Y));
            }
            return null;
        }
        private static Control Deepest(Control c, Point local)
        {
            while (true)
            {
                Control? next = null;
                foreach (var ch in c.Controls.Raw)        // front to back
                {
                    if (!ch.SelfVisible || !ch.Bounds.Contains(local)) continue;
                    next = ch; break;
                }
                if (next == null) return c;
                var co = next.ClientOffset;
                local = new Point(local.X - next.Left - co.X, local.Y - next.Top - co.Y);
                c = next;
            }
        }

        // ------------------------------------------------------------------ mouse
        public void OnMouseMove(int x, int y)
        {
            var p = new Point(x, y); HostState.MousePosition = p;
            if (_dragForm != null) { _dragForm.SetBoundsInternal(p.X - _dragGrab.X, p.Y - _dragGrab.Y, _dragForm.Width, _dragForm.Height); ClampLayer(_dragForm); return; }
            var hit = HitAt(p, out var layer, out var nc);
            SetHover(hit);
            Host?.SetCursor(nc == NcPart.Client ? (CaptureControl ?? hit)?.Cursor : Cursors.Default);
            var t = CaptureControl ?? hit;
            if (t == null || t.IsDisposed || !t.Enabled) return;
            var lp = t.PointToClient(p);
            try { t.RaiseMouseMove(new MouseEventArgs(HostState.Buttons, 0, lp.X, lp.Y, 0)); } catch (Exception ex) { Application.OnThreadException(ex); }
        }

        public void OnMouseLeaveWindow() { SetHover(null); }

        private void SetHover(Control? c)
        {
            if (c == _hover) { return; }
            var old = _hover; _hover = c; _hoverSince = Stopwatch.GetTimestamp(); _tipExpired = false; HideTip();
            try { if (old != null && !old.IsDisposed && old.Enabled) old.RaiseMouseLeave(); } catch (Exception ex) { Application.OnThreadException(ex); }
            try { if (c != null && c.Enabled) c.RaiseMouseEnter(); } catch (Exception ex) { Application.OnThreadException(ex); }
        }

        public void OnMouseDown(int x, int y, MouseButtons b, int clicks)
        {
            var p = new Point(x, y); HostState.MousePosition = p; HostState.Buttons |= b;
            HideTip(); _tipExpired = true;
            if (CloseAutoPopups(p)) return;
            var hit = HitAt(p, out var layer, out var nc);
            if (layer == null) return;
            if (layer is Form lf && !lf.IsWindowRoot && !layer.IsPopup) { if (Layers.IndexOf(layer) < Layers.Count - 1) Raise(layer); lf.Activate(); }
            if (nc != NcPart.Client && layer is Form f)
            {
                if (nc == NcPart.Caption && b == MouseButtons.Left) { _dragForm = f; _dragGrab = new Point(p.X - f.Left, p.Y - f.Top); }
                else if (nc == NcPart.CloseBox && b == MouseButtons.Left) _ncDown = f;
                return;
            }
            if (hit == null || hit.IsDisposed) return;
            if (!hit.Enabled) return;
            if (hit.CanSelect) SetFocus(hit); else if (hit is Form) { }
            if (CaptureControl == null) SetCapture(hit);
            var target = CaptureControl ?? hit;
            _downOn[b] = target;
            var lp = target.PointToClient(p);
            var e = new MouseEventArgs(b, clicks, lp.X, lp.Y, 0);
            try
            {
                target.RaiseMouseDown(e);
                if (clicks >= 2) { _dblDown.Add(b); target.RaiseDoubleClick(e); }
            }
            catch (Exception ex) { Application.OnThreadException(ex); }
        }

        public void OnMouseUp(int x, int y, MouseButtons b)
        {
            var p = new Point(x, y); HostState.MousePosition = p; HostState.Buttons &= ~b;
            if (_dragForm != null && b == MouseButtons.Left) { _dragForm = null; return; }
            if (_ncDown != null && b == MouseButtons.Left)
            {
                var f = _ncDown; _ncDown = null;
                HitAt(p, out var l, out var nc);
                if (l == f && nc == NcPart.CloseBox) f.Close();
                return;
            }
            var hit = HitAt(p, out _, out _);
            var target = CaptureControl ?? hit;
            _downOn.TryGetValue(b, out var downTarget); _downOn.Remove(b);
            bool dbl = _dblDown.Remove(b);
            if (target != null && !target.IsDisposed && target.Enabled)
            {
                var lp = target.PointToClient(p);
                var e = new MouseEventArgs(b, dbl ? 2 : 1, lp.X, lp.Y, 0);
                try
                {
                    target.RaiseMouseUp(e);
                    if (!dbl && downTarget == target && hit == target && target.HandlesClick(b)) target.RaiseClick(e);
                    if (b == MouseButtons.Right && downTarget != null && hit == downTarget) ShowContextMenu(hit, p);
                }
                catch (Exception ex) { Application.OnThreadException(ex); }
            }
            if (HostState.Buttons == MouseButtons.None && CaptureControl != null) ReleaseCapture();
            if (HostState.Buttons == MouseButtons.None) OnMouseMove(x, y);   // hover/cursor refresh after capture ends
        }

        private void ShowContextMenu(Control? c, Point p)
        {
            for (; c != null; c = c.Parent)
                if (c.ContextMenuStrip is ContextMenuStrip m) { m.Show(c, c.PointToClient(p)); return; }
        }

        public void OnWheel(int dx, int dy)
        {
            if (dy == 0) return;
            var p = HostState.MousePosition;
            var hit = HitAt(p, out _, out _); if (hit == null) return;
            for (var c = hit; c != null; c = c.Parent)
            {
                if (!c.Enabled) return;
                var lp = c.PointToClient(p);
                var e = new HandledMouseEventArgs(MouseButtons.None, 0, lp.X, lp.Y, dy * 120);
                try { c.RaiseMouseWheel(e); } catch (Exception ex) { Application.OnThreadException(ex); }
                if (e.Handled || c.ConsumesWheel) return;
            }
        }

        /// <summary>A click outside every auto-closing popup closes them all (and is swallowed). Returns true when swallowed.</summary>
        private bool CloseAutoPopups(Point p)
        {
            List<PopupControl>? pops = null;
            foreach (var l in Layers) if (l is PopupControl { AutoClose: true } pc) (pops ??= new()).Add(pc);
            if (pops == null) return false;
            foreach (var pc in pops) if (pc.SelfVisible && pc.Bounds.Contains(p)) return false;
            foreach (var pc in pops) pc.ClosePopup();
            return true;
        }
        internal void CloseAllPopups() { foreach (var l in Layers.ToArray()) if (l is PopupControl { AutoClose: true } pc) pc.ClosePopup(); }

        /// <summary>Window lost focus / input grab ended: nothing is held any more.</summary>
        public void OnFocusLost()
        {
            HostState.Buttons = MouseButtons.None; HostState.Modifiers = Keys.None; _downOn.Clear(); _dblDown.Clear(); _dragForm = null;
            if (CaptureControl != null) ReleaseCapture();
            CloseAllPopups(); HideTip();
            Application.RaiseDeactivate();
        }
        public void OnFocusGained() { Application.RaiseActivate(); }

        // ------------------------------------------------------------------ keyboard
        public void OnKeyDown(Keys code, bool repeat)
        {
            HostState.Modifiers = HostState.Modifiers & Keys.Modifiers;
            var data = code | HostState.Modifiers;
            if (code is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin) { }
            // popup menus / dropdowns own the keyboard while open
            for (int i = Layers.Count - 1; i >= 0; i--)
            {
                if (Layers[i] is PopupControl { AutoClose: true } pc) { if (pc.OnPopupKey(data)) return; break; }
                if (!Layers[i].IsPopup) break;
            }
            var target = KeyTarget(); if (target == null) return;
            try
            {
                for (var c = target; c != null; c = c.Parent) if (c.CmdKey(data)) return;
                var form = target.FindForm();
                var e = new KeyEventArgs(data);
                if (form != null && form.KeyPreview && form != target) { form.RaiseKeyDown(e); if (e.Handled) return; }
                target.RaiseKeyDown(e);
                if (e.Handled || e.SuppressKeyPress) return;
                if (!target.InputKey(data)) for (var c = target; c != null; c = c.Parent) if (c.DialogKey(data)) return;
                char ch = code switch { Keys.Back => '\b', Keys.Return => '\r', Keys.Tab => '\t', Keys.Escape => (char)27, _ => '\0' };
                if (ch != '\0' && (HostState.Modifiers & (Keys.Control | Keys.Alt)) == 0) RaiseKeyPress(target, form, ch);
            }
            catch (Exception ex) { Application.OnThreadException(ex); }
        }
        public void OnKeyUp(Keys code)
        {
            var target = KeyTarget(); if (target == null) return;
            var e = new KeyEventArgs(code | HostState.Modifiers);
            try
            {
                var form = target.FindForm();
                if (form != null && form.KeyPreview && form != target) { form.RaiseKeyUp(e); if (e.Handled) return; }
                target.RaiseKeyUp(e);
            }
            catch (Exception ex) { Application.OnThreadException(ex); }
        }
        public void OnText(string s)
        {
            var target = KeyTarget(); if (target == null) return;
            var form = target.FindForm();
            foreach (char ch in s) { try { RaiseKeyPress(target, form, ch); } catch (Exception ex) { Application.OnThreadException(ex); } }
        }
        private static void RaiseKeyPress(Control target, Form? form, char ch)
        {
            var e = new KeyPressEventArgs(ch);
            if (form != null && form.KeyPreview && form != target) { form.RaiseKeyPress(e); if (e.Handled) return; }
            target.RaiseKeyPress(e);
        }

        // ------------------------------------------------------------------ drag and drop of files
        public void OnDropFiles(string[] files)
        {
            if (files.Length == 0) return;
            var p = HostState.MousePosition;
            var hit = HitAt(p, out _, out _) ?? TopForm; if (hit == null) return;
            for (var c = hit; c != null; c = c.Parent)
            {
                if (!c.AllowDrop) continue;
                var data = new DataObject(DataFormats.FileDrop, files);
                var allowed = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
                try
                {
                    var enter = new DragEventArgs(data, 0, p.X, p.Y, allowed, DragDropEffects.None);
                    c.RaiseDragEnter(enter);
                    if (enter.Effect == DragDropEffects.None) continue;
                    c.RaiseDragDrop(new DragEventArgs(data, 0, p.X, p.Y, allowed, enter.Effect));
                }
                catch (Exception ex) { Application.OnThreadException(ex); }
                return;
            }
        }

        // ------------------------------------------------------------------ tooltips
        private Control? _tipTarget; private PopupControl? _tipPopup; private long _hoverSince, _tipShownAt; private bool _tipExpired;
        public bool HasPendingTooltip => _hover != null && !_tipExpired && !_hover.IsDisposed && ToolTip.Find(_hover, out _) != null;

        /// <summary>Per loop iteration: show a tooltip once the pointer rested, hide it after AutoPopDelay.</summary>
        public void Tick()
        {
            if (_hover == null || _tipExpired) return;
            var tip = ToolTip.Find(_hover, out var text);
            if (tip == null || !tip.Active || string.IsNullOrEmpty(text) || !_hover.Enabled && !tip.ShowAlways) { return; }
            double since = (Stopwatch.GetTimestamp() - _hoverSince) / TicksPerMs;
            if (_tipPopup == null)
            {
                if (since >= tip.InitialDelay) { _tipTarget = _hover; _tipPopup = tip.CreatePopup(text!); ShowPopup(_tipPopup, new Point(HostState.MousePosition.X + 12, HostState.MousePosition.Y + 20)); _tipShownAt = Stopwatch.GetTimestamp(); }
            }
            else if ((Stopwatch.GetTimestamp() - _tipShownAt) / TicksPerMs >= tip.AutoPopDelay) { HideTip(); _tipExpired = true; }
        }
        internal void HideTip() { var t = _tipPopup; _tipPopup = null; _tipTarget = null; if (t != null) { RemoveLayer(t); t.Dispose(); } }

        // ------------------------------------------------------------------ popups
        /// <summary>Place a popup layer at window coordinates, clamped into the window, above everything.</summary>
        internal void ShowPopup(PopupControl popup, Point at)
        {
            var sz = popup.Size;
            int x = Math.Max(0, Math.Min(at.X, Width - sz.Width)), y = at.Y;
            if (y + sz.Height > Height) y = Math.Max(0, Math.Min(Height - sz.Height, at.Y - sz.Height - 22));
            popup.SetBoundsInternal(x, y, sz.Width, sz.Height);
            popup.Visible = true;
            AddLayer(popup);
        }
    }
}
