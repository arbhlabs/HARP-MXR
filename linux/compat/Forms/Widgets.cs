using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace System.Windows.Forms
{
    /// <summary>Colour helpers shared by the standard widgets (neutrals derive from the control's own BackColor/ForeColor, so any HARP theme works).</summary>
    internal static class Tint
    {
        public static readonly Color Accent = Color.FromArgb(0xF6, 0xAD, 0x55), AccentInk = Color.FromArgb(0x1E, 0x14, 0x07);
        public static Color Mix(Color a, Color b, float t) => Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        public static bool Dark(Color c) => (c.R * 299 + c.G * 587 + c.B * 114) / 1000 < 128;
        public static Color Lift(Color c, float t) => Mix(c, Dark(c) ? Color.White : Color.Black, t);
        public static Color Disabled(Color fore, Color back) => Mix(fore, back, .55f);
        public static TextFormatFlags Align(ContentAlignment a, bool wrap = false, bool ellipsis = true)
        {
            var f = TextFormatFlags.NoPadding;
            f |= a switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => TextFormatFlags.Top,
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
                _ => TextFormatFlags.VerticalCenter,
            };
            f |= a switch
            {
                ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
                _ => TextFormatFlags.Left,
            };
            f |= wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine;
            if (ellipsis && !wrap) f |= TextFormatFlags.EndEllipsis;
            return f;
        }
    }

    public class Label : Control
    {
        private ContentAlignment _align = ContentAlignment.TopLeft; private bool _autoSize; private BorderStyle _border;
        public Label() { SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick, false); SetStyle(ControlStyles.SupportsTransparentBackColor, true); }
        protected override Size DefaultSize => new(100, 23);
        public virtual ContentAlignment TextAlign { get => _align; set { if (_align == value) return; _align = value; Invalidate(); } }
        public override bool AutoSize { get => _autoSize; set { if (_autoSize == value) return; _autoSize = value; Fit(); Invalidate(); } }
        public bool AutoEllipsis { get; set; }
        public bool UseMnemonic { get; set; } = true;
        public bool UseCompatibleTextRendering { get; set; }
        public FlatStyle FlatStyle { get; set; } = FlatStyle.Standard;
        public virtual BorderStyle BorderStyle { get => _border; set { _border = value; Invalidate(); } }
        public Image? Image { get; set; }
        public ContentAlignment ImageAlign { get; set; } = ContentAlignment.MiddleCenter;
        public override Size GetPreferredSize(Size proposed) => string.IsNullOrEmpty(Text) ? new Size(0, (int)Math.Ceiling(Font.GetHeight())) : TextRenderer.MeasureText(Text, Font, proposed.Width > 0 ? proposed : Size.Empty, TextFormatFlags.NoPadding | (proposed.Width > 0 ? TextFormatFlags.WordBreak : 0));
        private void Fit() { if (!_autoSize) return; var s = GetPreferredSize(Size.Empty); if (s.Width != Width || s.Height != Height) SetBoundsInternal(Left, Top, s.Width, s.Height); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, BackColor.A == 0 ? Color.Black : BackColor);
            bool wrap = !_autoSize && !AutoEllipsis && (Text.Contains((char)10) || TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width > Width);
            if (!string.IsNullOrEmpty(Text)) TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fore, Tint.Align(_align, wrap, AutoEllipsis));
            if (_border != BorderStyle.None) { using var p = new Pen(Color.FromArgb(70, 76, 88)); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        }
    }

    public class LinkLabel : Label { public LinkLabel() { } }

    public class FlatButtonAppearance
    {
        public int BorderSize { get; set; } = 1;
        public Color BorderColor { get; set; } = Color.Empty;
        public Color CheckedBackColor { get; set; } = Color.Empty;
        public Color MouseDownBackColor { get; set; } = Color.Empty;
        public Color MouseOverBackColor { get; set; } = Color.Empty;
    }

    public abstract class ButtonBase : Control
    {
        private bool _hover, _down; private ContentAlignment _align = ContentAlignment.MiddleCenter; private FlatStyle _flat = FlatStyle.Standard;
        protected ButtonBase() { SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick, true); }
        public FlatStyle FlatStyle { get => _flat; set { _flat = value; Invalidate(); } }
        public FlatButtonAppearance FlatAppearance { get; } = new();
        public virtual ContentAlignment TextAlign { get => _align; set { _align = value; Invalidate(); } }
        public bool UseVisualStyleBackColor { get; set; } = true;
        public bool UseMnemonic { get; set; } = true;
        public bool AutoEllipsis { get; set; }
        public bool UseCompatibleTextRendering { get; set; }
        public Image? Image { get; set; }
        public ContentAlignment ImageAlign { get; set; } = ContentAlignment.MiddleCenter;
        public TextImageRelation TextImageRelation { get; set; }
        public int ImageIndex { get; set; } = -1;
        public bool IsDefault { get; internal set; }
        protected bool IsHot => _hover; protected bool IsPressed => _down;
        protected override Size DefaultSize => new(75, 23);
        internal override bool HandlesClick(MouseButtons b) => b == MouseButtons.Left;
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) { _down = false; _hover = false; } base.OnEnabledChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space && !e.Handled) { _down = true; Invalidate(); e.Handled = true; } }
        protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode == Keys.Space && _down) { _down = false; Invalidate(); OnClick(EventArgs.Empty); } }
        protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) == Keys.Space;
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { _down = false; base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (this is IButtonControl bc && bc.DialogResult != DialogResult.None && FindForm() is Form f) f.DialogResult = bc.DialogResult;
        }

        internal void PaintFace(Graphics g, Rectangle r, bool on)
        {
            var back = BackColor.A == 0 ? Color.Black : BackColor;
            var fa = FlatAppearance;
            Color fill = back;
            if (_down && Enabled) fill = fa.MouseDownBackColor != Color.Empty ? fa.MouseDownBackColor : Tint.Lift(back, .18f);
            else if (_hover && Enabled) fill = fa.MouseOverBackColor != Color.Empty ? fa.MouseOverBackColor : Tint.Lift(back, .09f);
            else if (on) fill = fa.CheckedBackColor != Color.Empty ? fa.CheckedBackColor : Tint.Mix(back, Tint.Accent, .45f);
            using (var b = new SolidBrush(fill)) g.FillRectangle(b, r);
            int bs = _flat is FlatStyle.Flat or FlatStyle.Popup ? fa.BorderSize : 1;
            if (bs > 0)
            {
                var bc = fa.BorderColor != Color.Empty ? fa.BorderColor : Focused ? Tint.Accent : Tint.Lift(back, .28f);
                using var p = new Pen(bc, bs); g.DrawRectangle(p, r.X + bs / 2, r.Y + bs / 2, r.Width - bs, r.Height - bs);
            }
            var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Inflate(r, -4, 0), fore, Tint.Align(_align, false, true));
        }
    }

    public class Button : ButtonBase, IButtonControl
    {
        public Button() { }
        public DialogResult DialogResult { get; set; }
        public void NotifyDefault(bool value) { IsDefault = value; Invalidate(); }
        public void PerformClick() { if (Enabled && Visible) OnClick(EventArgs.Empty); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); PaintFace(e.Graphics, ClientRectangle, false); }
    }

    public class CheckBox : ButtonBase
    {
        private CheckState _state; private bool _auto = true, _three; private Appearance _appearance; private bool _autoSize;
        public CheckBox() { }
        protected override Size DefaultSize => new(104, 24);
        public bool Checked { get => _state != CheckState.Unchecked; set { var s = value ? CheckState.Checked : CheckState.Unchecked; if (_state == s) return; SetState(s); } }
        public CheckState CheckState { get => _state; set { if (_state == value) return; SetState(value); } }
        public bool ThreeState { get => _three; set => _three = value; }
        public bool AutoCheck { get => _auto; set => _auto = value; }
        public Appearance Appearance { get => _appearance; set { _appearance = value; Invalidate(); } }
        public ContentAlignment CheckAlign { get; set; } = ContentAlignment.MiddleLeft;
        public override bool AutoSize { get => _autoSize; set { _autoSize = value; Fit(); } }
        public event EventHandler? CheckedChanged, CheckStateChanged, AppearanceChanged;
        private void SetState(CheckState s) { bool was = Checked; _state = s; Invalidate(); if (was != Checked) CheckedChanged?.Invoke(this, EventArgs.Empty); CheckStateChanged?.Invoke(this, EventArgs.Empty); }
        public override Size GetPreferredSize(Size proposed) => new(TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 22, Math.Max(18, (int)Math.Ceiling(Font.GetHeight()) + 4));
        private void Fit() { if (!_autoSize) return; var s = GetPreferredSize(Size.Empty); if (s != Size) SetBoundsInternal(Left, Top, s.Width, s.Height); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
        protected override void OnClick(EventArgs e)
        {
            if (_auto) { if (_three) SetState(_state == CheckState.Unchecked ? CheckState.Checked : _state == CheckState.Checked ? CheckState.Indeterminate : CheckState.Unchecked); else SetState(_state == CheckState.Unchecked ? CheckState.Checked : CheckState.Unchecked); }
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            if (_appearance == Appearance.Button) { PaintFace(g, ClientRectangle, Checked); return; }
            int bx = 2, size = 14, by = (Height - size) / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(bx, by, size, size);
            using (var path = RoundRect(box, 3))
            {
                using var fillB = new SolidBrush(Checked ? (Enabled ? Tint.Accent : Tint.Disabled(Tint.Accent, back)) : Tint.Lift(back, .10f));
                g.FillPath(fillB, path);
                using var pen = new Pen(Checked ? Tint.Accent : (Focused || IsHot ? Tint.Accent : Tint.Lift(back, .38f)), 1.2f); g.DrawPath(pen, path);
            }
            if (_state == CheckState.Checked) { using var p = new Pen(Tint.AccentInk, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; g.DrawLines(p, new[] { new PointF(bx + 3.2f, by + 7.4f), new PointF(bx + 6, by + 10.2f), new PointF(bx + 11, by + 4.2f) }); }
            else if (_state == CheckState.Indeterminate) { using var b = new SolidBrush(Tint.Accent); g.FillRectangle(b, bx + 3, by + 6, 8, 2); }
            g.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(bx + size + 6, 0, Width - bx - size - 6, Height), fore, Tint.Align(ContentAlignment.MiddleLeft, false, true));
        }
        private static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = rad * 2; var rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            p.AddArc(rr.X, rr.Y, d, d, 180, 90); p.AddArc(rr.Right - d, rr.Y, d, d, 270, 90); p.AddArc(rr.Right - d, rr.Bottom - d, d, d, 0, 90); p.AddArc(rr.X, rr.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
    }

    public class RadioButton : CheckBox
    {
        public RadioButton() { }
        protected override void OnClick(EventArgs e) { if (!Checked) { if (Parent != null) foreach (Control c in Parent.Controls) if (c is RadioButton r && r != this) r.Checked = false; Checked = true; } }
    }

    // ---------------------------------------------------------------- TextBox
    public class TextBoxBase : Control
    {
        private int _caret, _anchor, _scrollX; private int _max = 32767; private bool _readOnly, _blink = true; private Timer? _blinkTimer;
        private BorderStyle _border = BorderStyle.Fixed3D; private HorizontalAlignment _align; private bool _multiline;
        public TextBoxBase() { SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick, true); Cursor = Cursors.IBeam; BackColor = Color.FromArgb(34, 34, 38); ForeColor = Color.FromArgb(245, 245, 247); }
        protected override Size DefaultSize => new(100, 23);
        public override Cursor Cursor { get => base.Cursor; set => base.Cursor = value; }
        public BorderStyle BorderStyle { get => _border; set { _border = value; Invalidate(); } }
        public virtual int MaxLength { get => _max; set => _max = value <= 0 ? int.MaxValue : value; }
        public bool ReadOnly { get => _readOnly; set { _readOnly = value; Invalidate(); } }
        public virtual bool Multiline { get => _multiline; set => _multiline = value; }
        public bool AcceptsReturn { get; set; }
        public bool AcceptsTab { get; set; }
        public bool WordWrap { get; set; } = true;
        public HorizontalAlignment TextAlign { get => _align; set { _align = value; Invalidate(); } }
        public int SelectionStart { get => Math.Min(_caret, _anchor); set { _caret = _anchor = Math.Clamp(value, 0, Text.Length); Invalidate(); } }
        public virtual int SelectionLength { get => Math.Abs(_caret - _anchor); set { int s = SelectionStart; _anchor = s; _caret = Math.Clamp(s + value, 0, Text.Length); Invalidate(); } }
        public virtual string SelectedText { get => Text.Substring(SelectionStart, SelectionLength); set { ReplaceSelection(value); } }
        public bool HideSelection { get; set; } = true;
        public bool ShortcutsEnabled { get; set; } = true;
        public bool Modified { get; set; }
        public virtual string[] Lines { get => Text.Split('\n'); set => Text = string.Join("\n", value); }
        public int TextLength => Text.Length;
        public event EventHandler? ReadOnlyChanged, ModifiedChanged;
        public override string Text { get => base.Text; set { value ??= ""; if (value.Length > _max) value = value[.._max]; if (base.Text == value) return; base.Text = value; _caret = _anchor = Math.Min(_caret, value.Length); } }
        public void Clear() { Text = ""; _caret = _anchor = 0; }
        public void SelectAll() { _anchor = 0; _caret = Text.Length; Invalidate(); }
        public void DeselectAll() { _anchor = _caret; Invalidate(); }
        public void Select(int start, int length) { _anchor = Math.Clamp(start, 0, Text.Length); _caret = Math.Clamp(start + length, 0, Text.Length); Invalidate(); }
        public void AppendText(string s) { Text += s; _caret = _anchor = Text.Length; }
        public void Copy() { if (SelectionLength > 0) Clipboard.SetText(SelectedText); }
        public void Cut() { if (SelectionLength > 0 && !_readOnly) { Clipboard.SetText(SelectedText); ReplaceSelection(""); } }
        public void Paste() { if (!_readOnly) { var t = Clipboard.GetText(); if (t.Length > 0) ReplaceSelection(Multiline ? t : t.Replace("\r", "").Replace("\n", " ")); } }
        public void ScrollToCaret() { }
        public void Undo() { }
        public bool CanUndo => false;
        internal char PasswordMask;

        private void ReplaceSelection(string s)
        {
            int a = SelectionStart, len = SelectionLength; var t = Text;
            string nt = t.Remove(a, len).Insert(a, s ?? "");
            if (nt.Length > _max) { s = (s ?? "")[..Math.Max(0, (s ?? "").Length - (nt.Length - _max))]; nt = t.Remove(a, len).Insert(a, s); }
            int c = a + s.Length; Text = nt; _caret = _anchor = c; Modified = true; ResetBlink(); EnsureVisible(); Invalidate();
        }
        private string Shown => PasswordMask != 0 ? new string(PasswordMask, Text.Length) : Text;
        private Rectangle Inner => _border == BorderStyle.None ? new Rectangle(2, 0, Width - 4, Height) : new Rectangle(5, 0, Width - 10, Height);
        private int XOf(int idx) => idx <= 0 ? 0 : TextRenderer.MeasureText(Shown[..Math.Min(idx, Shown.Length)], Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        private void EnsureVisible()
        {
            int cx = XOf(_caret), w = Inner.Width;
            if (cx - _scrollX > w - 2) _scrollX = cx - w + 2; if (cx - _scrollX < 0) _scrollX = cx;
            int total = XOf(Shown.Length); if (total - _scrollX < w && total > w) _scrollX = total - w; if (total <= w) _scrollX = 0;
        }
        private int IndexAt(int x)
        {
            x += _scrollX - Inner.X; var s = Shown; int lo = 0;
            for (int i = 0; i <= s.Length; i++) { int px = XOf(i); if (px >= x) { int prev = i > 0 ? XOf(i - 1) : 0; return (x - prev < px - x) && i > 0 ? i - 1 : i; } lo = i; }
            return lo;
        }
        protected override bool IsInputKey(Keys keyData) { var k = keyData & Keys.KeyCode; return k is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Back or Keys.Delete || (_multiline && AcceptsReturn && k == Keys.Return); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); StartBlink(); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _blinkTimer?.Stop(); Invalidate(); }
        private void StartBlink() { _blink = true; _blinkTimer ??= MakeBlink(); _blinkTimer.Start(); }
        private Timer MakeBlink() { var t = new Timer { Interval = 530 }; t.Tick += (_, _) => { if (!Focused) { t.Stop(); return; } _blink = !_blink; Invalidate(); }; return t; }
        private void ResetBlink() { _blink = true; _blinkTimer?.Stop(); _blinkTimer?.Start(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _caret = IndexAt(e.X); if ((ModifierKeys & Keys.Shift) == 0) _anchor = _caret; if (e.Clicks == 2) { SelectAll(); }
            ResetBlink(); Invalidate(); Capture = true;
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Capture && (MouseButtons & MouseButtons.Left) != 0) { _caret = IndexAt(e.X); EnsureVisible(); Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Capture = false; }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.Handled || _readOnly || e.KeyChar < 32 || e.KeyChar == 127) return;
            ReplaceSelection(e.KeyChar.ToString()); e.Handled = true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            bool shift = e.Shift, ctrl = e.Control; int len = Text.Length;
            void Move(int to) { _caret = Math.Clamp(to, 0, len); if (!shift) _anchor = _caret; ResetBlink(); EnsureVisible(); Invalidate(); e.Handled = true; }
            switch (e.KeyCode)
            {
                case Keys.Left: if (!shift && SelectionLength > 0) Move(SelectionStart); else Move(ctrl ? WordLeft(_caret) : _caret - 1); break;
                case Keys.Right: if (!shift && SelectionLength > 0) Move(SelectionStart + SelectionLength); else Move(ctrl ? WordRight(_caret) : _caret + 1); break;
                case Keys.Home: Move(0); break;
                case Keys.End: Move(len); break;
                case Keys.Back: if (_readOnly) break; if (SelectionLength > 0) ReplaceSelection(""); else if (_caret > 0) { _anchor = _caret - 1; ReplaceSelection(""); } e.Handled = true; break;
                case Keys.Delete: if (_readOnly) break; if (SelectionLength > 0) ReplaceSelection(""); else if (_caret < len) { _anchor = _caret + 1; ReplaceSelection(""); } e.Handled = true; break;
                case Keys.A when ctrl: SelectAll(); e.Handled = true; break;
                case Keys.C when ctrl: Copy(); e.Handled = true; break;
                case Keys.X when ctrl: Cut(); e.Handled = true; break;
                case Keys.V when ctrl: Paste(); e.Handled = true; break;
                case Keys.Insert when shift: Paste(); e.Handled = true; break;
            }
        }
        private int WordLeft(int i) { var t = Text; while (i > 0 && t[i - 1] == ' ') i--; while (i > 0 && t[i - 1] != ' ') i--; return i; }
        private int WordRight(int i) { var t = Text; while (i < t.Length && t[i] != ' ') i++; while (i < t.Length && t[i] == ' ') i++; return i; }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); EnsureVisible(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            if (_border != BorderStyle.None) { using var p = new Pen(Focused ? Tint.Accent : Tint.Lift(back, .3f)); g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
            var r = Inner; var st = g.Save(); g.IntersectClip(new Rectangle(r.X, 1, r.Width, Height - 2));
            var s = Shown; int sx = r.X - _scrollX;
            if (s.Length == 0 && !string.IsNullOrEmpty(PlaceholderTextCore)) TextRenderer.DrawText(g, PlaceholderTextCore, Font, new Rectangle(r.X, 0, r.Width, Height), Tint.Disabled(ForeColor, back), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            else
            {
                int a = SelectionStart, l = SelectionLength;
                if (l > 0 && Focused)
                {
                    int x0 = sx + XOf(a), x1 = sx + XOf(a + l);
                    using var sb = new SolidBrush(Tint.Accent); g.FillRectangle(sb, x0, 3, x1 - x0, Height - 6);
                    TextRenderer.DrawText(g, s, Font, new Rectangle(sx, 0, 100000, Height), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
                    var st2 = g.Save(); g.IntersectClip(new Rectangle(x0, 0, x1 - x0, Height));
                    TextRenderer.DrawText(g, s, Font, new Rectangle(sx, 0, 100000, Height), Tint.AccentInk, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
                    g.Restore(st2);
                }
                else TextRenderer.DrawText(g, s, Font, new Rectangle(sx, 0, 100000, Height), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
            }
            if (Focused && _blink && SelectionLength == 0 && !_readOnly) { using var cp = new Pen(fore); int cx = sx + XOf(_caret); g.DrawLine(cp, cx, 4, cx, Height - 5); }
            g.Restore(st);
        }
        internal virtual string PlaceholderTextCore => "";
    }

    public class TextBox : TextBoxBase
    {
        private string _placeholder = "";
        public TextBox() { }
        public string PlaceholderText { get => _placeholder; set { _placeholder = value ?? ""; Invalidate(); } }
        internal override string PlaceholderTextCore => _placeholder;
        public char PasswordChar { get => PasswordMask; set { PasswordMask = value; Invalidate(); } }
        public bool UseSystemPasswordChar { get => PasswordMask != 0; set { PasswordMask = value ? '•' : '\0'; Invalidate(); } }
        public CharacterCasing CharacterCasing { get; set; }
        public ScrollBars ScrollBars { get; set; }
        public AutoCompleteMode AutoCompleteMode { get; set; }
        public AutoCompleteSource AutoCompleteSource { get; set; }
    }
    public enum CharacterCasing { Normal = 0, Upper = 1, Lower = 2 }
    public enum AutoCompleteMode { None = 0, Suggest = 1, Append = 2, SuggestAppend = 3 }
    public enum AutoCompleteSource { None = 128 }
    public class RichTextBox : TextBox { }

    // ---------------------------------------------------------------- NumericUpDown
    public class NumericUpDown : Control
    {
        private decimal _value, _min, _max = 100, _inc = 1; private int _places; private string _edit = ""; private bool _editing; private bool _hoverUp, _hoverDown;
        private bool _readOnly;
        public NumericUpDown() { SetStyle(ControlStyles.Selectable, true); BackColor = Color.FromArgb(34, 34, 38); ForeColor = Color.FromArgb(245, 245, 247); }
        protected override Size DefaultSize => new(120, 23);
        public decimal Value { get => _value; set { value = Math.Min(_max, Math.Max(_min, value)); if (_value == value) { Invalidate(); return; } _value = value; _editing = false; ValueChanged?.Invoke(this, EventArgs.Empty); Invalidate(); } }
        public decimal Minimum { get => _min; set { _min = value; if (_max < _min) _max = _min; Value = _value; } }
        public decimal Maximum { get => _max; set { _max = value; if (_min > _max) _min = _max; Value = _value; } }
        public decimal Increment { get => _inc; set => _inc = value; }
        public int DecimalPlaces { get => _places; set { _places = Math.Max(0, value); Invalidate(); } }
        public bool ReadOnly { get => _readOnly; set => _readOnly = value; }
        public bool ThousandsSeparator { get; set; }
        public bool Hexadecimal { get; set; }
        public HorizontalAlignment TextAlign { get; set; }
        public BorderStyle BorderStyle { get; set; } = BorderStyle.Fixed3D;
        public LeftRightAlignment UpDownAlign { get; set; } = LeftRightAlignment.Right;
        public bool InterceptArrowKeys { get; set; } = true;
        public event EventHandler? ValueChanged;
        public override string Text { get => _value.ToString("F" + _places, System.Globalization.CultureInfo.CurrentCulture); set { if (decimal.TryParse(value, out var d)) Value = d; } }
        public void UpButton() => Value += _inc;
        public void DownButton() => Value -= _inc;
        public void BeginInit() { } public void EndInit() { }
        private int ButtonW => Math.Min(20, Height);
        protected override bool IsInputKey(Keys k) => (k & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Back or Keys.Delete or Keys.Left or Keys.Right;
        internal override bool ConsumesWheel => true;
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Focused) { Value += Math.Sign(e.Delta) * _inc; if (e is HandledMouseEventArgs h) h.Handled = true; } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            if (e.X >= Width - ButtonW) { Commit(); if (e.Y < Height / 2) UpButton(); else DownButton(); }
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); bool u = e.X >= Width - ButtonW && e.Y < Height / 2, d = e.X >= Width - ButtonW && e.Y >= Height / 2; if (u != _hoverUp || d != _hoverDown) { _hoverUp = u; _hoverDown = d; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hoverUp = _hoverDown = false; Invalidate(); }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e); if (e.Handled || _readOnly) return;
            if (char.IsDigit(e.KeyChar) || e.KeyChar == '-' || e.KeyChar == '.' || e.KeyChar == ',') { if (!_editing) { _editing = true; _edit = ""; } _edit += e.KeyChar; e.Handled = true; Invalidate(); }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled) return;
            switch (e.KeyCode)
            {
                case Keys.Up: Commit(); UpButton(); e.Handled = true; break;
                case Keys.Down: Commit(); DownButton(); e.Handled = true; break;
                case Keys.Back: if (_editing && _edit.Length > 0) { _edit = _edit[..^1]; Invalidate(); } else { _editing = true; _edit = Text; if (_edit.Length > 0) _edit = _edit[..^1]; Invalidate(); } e.Handled = true; break;
                case Keys.Return: Commit(); break;
            }
        }
        protected override void OnLostFocus(EventArgs e) { Commit(); base.OnLostFocus(e); }
        private void Commit() { if (!_editing) return; _editing = false; if (decimal.TryParse(_edit, out var d)) Value = d; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; var back = BackColor.A == 0 ? Color.Black : BackColor; var fore = Enabled ? ForeColor : Tint.Disabled(ForeColor, back);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(Focused ? Tint.Accent : Tint.Lift(back, .3f))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            string t = _editing ? _edit : Text;
            TextRenderer.DrawText(g, t, Font, new Rectangle(6, 0, Width - ButtonW - 8, Height), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int bx = Width - ButtonW, mid = Height / 2;
            using (var bb = new SolidBrush(Tint.Lift(back, .08f))) g.FillRectangle(bb, bx, 1, ButtonW - 1, Height - 2);
            if (_hoverUp) { using var hb = new SolidBrush(Tint.Lift(back, .2f)); g.FillRectangle(hb, bx, 1, ButtonW - 1, mid - 1); }
            if (_hoverDown) { using var hb = new SolidBrush(Tint.Lift(back, .2f)); g.FillRectangle(hb, bx, mid, ButtonW - 1, Height - mid - 1); }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var ap = new Pen(fore, 1.4f); float cx = bx + ButtonW / 2f;
            g.DrawLines(ap, new[] { new PointF(cx - 3, mid / 2f + 1.5f), new PointF(cx, mid / 2f - 1.5f), new PointF(cx + 3, mid / 2f + 1.5f) });
            g.DrawLines(ap, new[] { new PointF(cx - 3, mid + mid / 2f - 1.5f), new PointF(cx, mid + mid / 2f + 1.5f), new PointF(cx + 3, mid + mid / 2f - 1.5f) });
        }
    }
}
