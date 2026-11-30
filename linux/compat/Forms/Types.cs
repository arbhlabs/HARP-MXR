using HostState = MixDock.Compat.Host.HostState;
using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms
{
    [Flags]
    public enum Keys
    {
        KeyCode = 0xFFFF, Modifiers = unchecked((int)0xFFFF0000), None = 0, LButton = 1, RButton = 2, Cancel = 3, MButton = 4,
        Back = 8, Tab = 9, LineFeed = 10, Clear = 12, Return = 13, Enter = 13, ShiftKey = 16, ControlKey = 17, Menu = 18, Pause = 19, Capital = 20, CapsLock = 20,
        Escape = 27, Space = 32, Prior = 33, PageUp = 33, Next = 34, PageDown = 34, End = 35, Home = 36, Left = 37, Up = 38, Right = 39, Down = 40,
        Select = 41, Print = 42, Execute = 43, Snapshot = 44, PrintScreen = 44, Insert = 45, Delete = 46, Help = 47,
        D0 = 48, D1 = 49, D2 = 50, D3 = 51, D4 = 52, D5 = 53, D6 = 54, D7 = 55, D8 = 56, D9 = 57,
        A = 65, B = 66, C = 67, D = 68, E = 69, F = 70, G = 71, H = 72, I = 73, J = 74, K = 75, L = 76, M = 77, N = 78, O = 79, P = 80, Q = 81, R = 82, S = 83, T = 84, U = 85, V = 86, W = 87, X = 88, Y = 89, Z = 90,
        LWin = 91, RWin = 92, Apps = 93, Sleep = 95,
        NumPad0 = 96, NumPad1 = 97, NumPad2 = 98, NumPad3 = 99, NumPad4 = 100, NumPad5 = 101, NumPad6 = 102, NumPad7 = 103, NumPad8 = 104, NumPad9 = 105,
        Multiply = 106, Add = 107, Separator = 108, Subtract = 109, Decimal = 110, Divide = 111,
        F1 = 112, F2 = 113, F3 = 114, F4 = 115, F5 = 116, F6 = 117, F7 = 118, F8 = 119, F9 = 120, F10 = 121, F11 = 122, F12 = 123,
        F13 = 124, F14 = 125, F15 = 126, F16 = 127, F17 = 128, F18 = 129, F19 = 130, F20 = 131, F21 = 132, F22 = 133, F23 = 134, F24 = 135,
        NumLock = 144, Scroll = 145, LShiftKey = 160, RShiftKey = 161, LControlKey = 162, RControlKey = 163, LMenu = 164, RMenu = 165,
        Oem1 = 186, OemSemicolon = 186, Oemplus = 187, Oemcomma = 188, OemMinus = 189, OemPeriod = 190, OemQuestion = 191, Oem2 = 191,
        Oemtilde = 192, OemOpenBrackets = 219, OemPipe = 220, OemCloseBrackets = 221, OemQuotes = 222, Oem8 = 223, OemBackslash = 226,
        Shift = 0x10000, Control = 0x20000, Alt = 0x40000,
    }
    [Flags] public enum MouseButtons { None = 0, Left = 0x100000, Right = 0x200000, Middle = 0x400000, XButton1 = 0x800000, XButton2 = 0x1000000 }
    public enum DialogResult { None = 0, OK = 1, Cancel = 2, Abort = 3, Retry = 4, Ignore = 5, Yes = 6, No = 7, TryAgain = 10, Continue = 11 }
    public enum DockStyle { None = 0, Top = 1, Bottom = 2, Left = 3, Right = 4, Fill = 5 }
    [Flags] public enum AnchorStyles { None = 0, Top = 1, Bottom = 2, Left = 4, Right = 8 }
    public enum BorderStyle { None = 0, FixedSingle = 1, Fixed3D = 2 }
    public enum FlatStyle { Flat = 0, Popup = 1, Standard = 2, System = 3 }
    public enum FormBorderStyle { None = 0, FixedSingle = 1, Fixed3D = 2, FixedDialog = 3, Sizable = 4, FixedToolWindow = 5, SizableToolWindow = 6 }
    public enum FormStartPosition { Manual = 0, CenterScreen = 1, WindowsDefaultLocation = 2, WindowsDefaultBounds = 3, CenterParent = 4 }
    public enum FormWindowState { Normal = 0, Minimized = 1, Maximized = 2 }
    public enum FormClosingReasonDummy { None }
    public enum CloseReason { None = 0, WindowsShutDown = 1, MdiFormClosing = 2, UserClosing = 3, TaskManagerClosing = 4, FormOwnerClosing = 5, ApplicationExitCall = 6 }
    public enum AutoScaleMode { None = 0, Font = 1, Dpi = 2, Inherit = 3 }
    public enum AutoSizeMode { GrowAndShrink = 0, GrowOnly = 1 }
    public enum UnhandledExceptionMode { Automatic = 0, ThrowException = 1, CatchException = 2 }
    public enum HighDpiMode { DpiUnaware = 0, SystemAware = 1, PerMonitor = 2, PerMonitorV2 = 3, DpiUnawareGdiScaled = 4 }
    public enum SizeType { AutoSize = 0, Absolute = 1, Percent = 2 }
    public enum FlowDirection { LeftToRight = 0, TopDown = 1, RightToLeft = 2, BottomUp = 3 }
    public enum DrawMode { Normal = 0, OwnerDrawFixed = 1, OwnerDrawVariable = 2 }
    public enum ComboBoxStyle { Simple = 0, DropDown = 1, DropDownList = 2 }
    public enum SelectionMode { None = 0, One = 1, MultiSimple = 2, MultiExtended = 3 }
    public enum View { LargeIcon = 0, Details = 1, SmallIcon = 2, List = 3, Tile = 4 }
    public enum HorizontalAlignment { Left = 0, Right = 1, Center = 2 }
    public enum LeftRightAlignment { Left = 0, Right = 1 }
    public enum ScrollBars { None = 0, Horizontal = 1, Vertical = 2, Both = 3 }
    public enum CheckState { Unchecked = 0, Checked = 1, Indeterminate = 2 }
    public enum Appearance { Normal = 0, Button = 1 }
    public enum ImageLayout { None = 0, Tile = 1, Center = 2, Stretch = 3, Zoom = 4 }
    public enum RightToLeft { No = 0, Yes = 1, Inherit = 2 }
    public enum TextImageRelation { Overlay = 0, ImageAboveText = 1, TextAboveImage = 2, ImageBeforeText = 4, TextBeforeImage = 8 }
    public enum ColumnHeaderStyle { None = 0, Nonclickable = 1, Clickable = 2 }
    public enum DragDropEffects { None = 0, Copy = 1, Move = 2, Link = 4, Scroll = int.MinValue, All = -2147483645 }
    public enum MessageBoxButtons { OK = 0, OKCancel = 1, AbortRetryIgnore = 2, YesNoCancel = 3, YesNo = 4, RetryCancel = 5, CancelTryContinue = 6 }
    public enum MessageBoxIcon { None = 0, Hand = 0x10, Stop = 0x10, Error = 0x10, Question = 0x20, Exclamation = 0x30, Warning = 0x30, Asterisk = 0x40, Information = 0x40 }
    public enum MessageBoxDefaultButton { Button1 = 0, Button2 = 0x100, Button3 = 0x200, Button4 = 0x300 }
    [Flags] public enum MessageBoxOptions { DefaultDesktopOnly = 0x20000, RightAlign = 0x80000, RtlReading = 0x100000, ServiceNotification = 0x200000 }
    public enum AccessibleRole { None = 0, Default = -1, TitleBar = 1, MenuBar = 2, ScrollBar = 3, Grip = 4, Sound = 5, Cursor = 6, Caret = 7, Alert = 8, Window = 9, Client = 10, MenuPopup = 11, MenuItem = 12, ToolTip = 13, Application = 14, Document = 15, Pane = 16, Chart = 17, Dialog = 18, Border = 19, Grouping = 20, Separator = 21, ToolBar = 22, StatusBar = 23, Table = 24, ColumnHeader = 25, RowHeader = 26, Column = 27, Row = 28, Cell = 29, Link = 30, HelpBalloon = 31, Character = 32, List = 33, ListItem = 34, Outline = 35, OutlineItem = 36, PageTab = 37, PropertyPage = 38, Indicator = 39, Graphic = 40, StaticText = 41, Text = 42, PushButton = 43, CheckButton = 44, RadioButton = 45, ComboBox = 46, DropList = 47, ProgressBar = 48, Dial = 49, HotkeyField = 50, Slider = 51, SpinButton = 52, Diagram = 53, Animation = 54, Equation = 55, ButtonDropDown = 56, ButtonMenu = 57, ButtonDropDownGrid = 58, WhiteSpace = 59, PageTabList = 60, Clock = 61 }
    [Flags]
    public enum ControlStyles
    {
        ContainerControl = 1, UserPaint = 2, Opaque = 4, ResizeRedraw = 16, FixedWidth = 0x20, FixedHeight = 0x40, StandardClick = 0x100, Selectable = 0x200,
        UserMouse = 0x400, SupportsTransparentBackColor = 0x800, StandardDoubleClick = 0x1000, AllPaintingInWmPaint = 0x2000, CacheText = 0x4000,
        EnableNotifyMessage = 0x8000, DoubleBuffer = 0x10000, OptimizedDoubleBuffer = 0x20000, UseTextForAccessibility = 0x40000,
    }
    [Flags]
    public enum DrawItemState { None = 0, Selected = 1, Grayed = 2, Disabled = 4, Checked = 8, Focus = 16, Default = 32, HotLight = 64, Inactive = 128, NoAccelerator = 256, NoFocusRect = 512, ComboBoxEdit = 4096 }
    public enum ItemActivation { Standard = 0, OneClick = 1, TwoClick = 2 }
    public enum ListViewItemStates { Default = 1, Selected = 2, Focused = 4, Hot = 8 }
    public enum ToolStripDropDownCloseReason { AppFocusChange = 0, AppClicked = 1, ItemClicked = 2, Keyboard = 3, CloseCalled = 4 }
    public enum ToolStripItemDisplayStyle { None = 0, Text = 1, Image = 2, ImageAndText = 3 }
    public enum ScrollEventType { SmallDecrement, SmallIncrement, LargeDecrement, LargeIncrement, ThumbPosition, ThumbTrack, First, Last, EndScroll }
    public enum Orientation { Horizontal = 0, Vertical = 1 }
    public enum TickStyle { None = 0, TopLeft = 1, BottomRight = 2, Both = 3 }
    public enum DataGridViewDummy { None }

    public struct Padding : IEquatable<Padding>
    {
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
        public static readonly Padding Empty = new();
        public Padding(int all) { Left = Top = Right = Bottom = all; }
        public Padding(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
        public int All { get => Left == Top && Top == Right && Right == Bottom ? Left : -1; set { Left = Top = Right = Bottom = value; } }
        public int Horizontal => Left + Right;
        public int Vertical => Top + Bottom;
        public Size Size => new(Horizontal, Vertical);
        public static Padding Add(Padding a, Padding b) => a + b;
        public static Rectangle operator +(Padding a, Rectangle r) => r;
        public static Padding operator +(Padding a, Padding b) => new(a.Left + b.Left, a.Top + b.Top, a.Right + b.Right, a.Bottom + b.Bottom);
        public static Padding operator -(Padding a, Padding b) => new(a.Left - b.Left, a.Top - b.Top, a.Right - b.Right, a.Bottom - b.Bottom);
        public static bool operator ==(Padding a, Padding b) => a.Equals(b);
        public static bool operator !=(Padding a, Padding b) => !a.Equals(b);
        public bool Equals(Padding o) => Left == o.Left && Top == o.Top && Right == o.Right && Bottom == o.Bottom;
        public override bool Equals(object? o) => o is Padding p && Equals(p);
        public override int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);
        public override string ToString() => $"{{Left={Left},Top={Top},Right={Right},Bottom={Bottom}}}";
    }

    public struct Message
    {
        public IntPtr HWnd; public int Msg; public IntPtr WParam, LParam, Result;
        public static Message Create(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam) => new() { HWnd = hWnd, Msg = msg, WParam = wparam, LParam = lparam };
        public override string ToString() => $"msg=0x{Msg:x}";
    }
    public interface IMessageFilter { bool PreFilterMessage(ref Message m); }

    public class MouseEventArgs : EventArgs
    {
        public MouseButtons Button { get; }
        public int Clicks { get; }
        public int X { get; }
        public int Y { get; }
        public int Delta { get; }
        public Point Location => new(X, Y);
        public MouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta) { Button = button; Clicks = clicks; X = x; Y = y; Delta = delta; }
    }
    public class HandledMouseEventArgs : MouseEventArgs
    {
        public bool Handled { get; set; }
        public HandledMouseEventArgs(MouseButtons b, int c, int x, int y, int d) : base(b, c, x, y, d) { }
        public HandledMouseEventArgs(MouseButtons b, int c, int x, int y, int d, bool h) : base(b, c, x, y, d) { Handled = h; }
    }
    public class KeyEventArgs : EventArgs
    {
        public Keys KeyData { get; }
        public bool Handled { get; set; }
        public bool SuppressKeyPress { get; set; }
        public KeyEventArgs(Keys keyData) { KeyData = keyData; }
        public Keys KeyCode => KeyData & Keys.KeyCode;
        public Keys Modifiers => KeyData & Keys.Modifiers;
        public bool Control => (KeyData & Keys.Control) != 0;
        public bool Shift => (KeyData & Keys.Shift) != 0;
        public bool Alt => (KeyData & Keys.Alt) != 0;
        public int KeyValue => (int)(KeyData & Keys.KeyCode);
    }
    public delegate void KeyEventHandler(object? sender, KeyEventArgs e);
    public class KeyPressEventArgs : EventArgs
    {
        public char KeyChar { get; set; } public bool Handled { get; set; }
        public KeyPressEventArgs(char c) { KeyChar = c; }
    }
    public delegate void KeyPressEventHandler(object? sender, KeyPressEventArgs e);
    public class PreviewKeyDownEventArgs : EventArgs
    {
        public Keys KeyData { get; } public bool IsInputKey { get; set; }
        public PreviewKeyDownEventArgs(Keys k) { KeyData = k; }
        public Keys KeyCode => KeyData & Keys.KeyCode;
    }
    public delegate void MouseEventHandler(object? sender, MouseEventArgs e);
    public delegate void PaintEventHandler(object? sender, PaintEventArgs e);
    public class PaintEventArgs : EventArgs, IDisposable
    {
        public Graphics Graphics { get; }
        public Rectangle ClipRectangle { get; }
        public PaintEventArgs(Graphics g, Rectangle clip) { Graphics = g; ClipRectangle = clip; }
        public void Dispose() { }
    }
    public class LayoutEventArgs : EventArgs
    {
        public Control? AffectedControl { get; } public string? AffectedProperty { get; }
        public LayoutEventArgs(Control? c, string? p) { AffectedControl = c; AffectedProperty = p; }
    }
    public delegate void LayoutEventHandler(object? sender, LayoutEventArgs e);
    public class ControlEventArgs : EventArgs { public Control? Control { get; } public ControlEventArgs(Control? c) { Control = c; } }
    public delegate void ControlEventHandler(object? sender, ControlEventArgs e);
    public class FormClosingEventArgs : CancelEventArgs
    {
        public CloseReason CloseReason { get; }
        public FormClosingEventArgs(CloseReason r, bool cancel) : base(cancel) { CloseReason = r; }
    }
    public delegate void FormClosingEventHandler(object? sender, FormClosingEventArgs e);
    public class FormClosedEventArgs : EventArgs { public CloseReason CloseReason { get; } public FormClosedEventArgs(CloseReason r) { CloseReason = r; } }
    public delegate void FormClosedEventHandler(object? sender, FormClosedEventArgs e);

    public class DrawItemEventArgs : EventArgs
    {
        public Graphics Graphics { get; }
        public Font? Font { get; }
        public Rectangle Bounds { get; }
        public int Index { get; }
        public DrawItemState State { get; }
        public Color ForeColor { get; }
        public Color BackColor { get; }
        public DrawItemEventArgs(Graphics g, Font? f, Rectangle r, int index, DrawItemState state) : this(g, f, r, index, state, SystemColors.WindowText, SystemColors.Window) { }
        public DrawItemEventArgs(Graphics g, Font? f, Rectangle r, int index, DrawItemState state, Color fore, Color back) { Graphics = g; Font = f; Bounds = r; Index = index; State = state; ForeColor = fore; BackColor = back; }
        public virtual void DrawBackground() { using var b = new SolidBrush(BackColor); Graphics.FillRectangle(b, Bounds); }
        public virtual void DrawFocusRectangle() { if ((State & DrawItemState.Focus) == 0) return; using var p = new Pen(ForeColor) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot }; Graphics.DrawRectangle(p, Bounds.X, Bounds.Y, Bounds.Width - 1, Bounds.Height - 1); }
    }
    public delegate void DrawItemEventHandler(object? sender, DrawItemEventArgs e);
    public class MeasureItemEventArgs : EventArgs
    {
        public Graphics Graphics { get; } public int Index { get; } public int ItemHeight { get; set; } public int ItemWidth { get; set; }
        public MeasureItemEventArgs(Graphics g, int index) { Graphics = g; Index = index; }
        public MeasureItemEventArgs(Graphics g, int index, int h) { Graphics = g; Index = index; ItemHeight = h; }
    }
    public delegate void MeasureItemEventHandler(object? sender, MeasureItemEventArgs e);

    public class ScrollEventArgs : EventArgs
    {
        public int NewValue { get; set; } public int OldValue { get; } public ScrollEventType Type { get; }
        public ScrollEventArgs(ScrollEventType t, int v) { Type = t; NewValue = v; OldValue = v; }
        public ScrollEventArgs(ScrollEventType t, int o, int n) { Type = t; NewValue = n; OldValue = o; }
    }
    public delegate void ScrollEventHandler(object? sender, ScrollEventArgs e);

    public interface IDataObject
    {
        object? GetData(string format); object? GetData(Type t); bool GetDataPresent(string format); string[] GetFormats();
    }
    public class DataObject : IDataObject
    {
        private readonly Dictionary<string, object?> _d = new();
        public DataObject() { }
        public DataObject(string format, object? data) { _d[format] = data; }
        public object? GetData(string f) => _d.GetValueOrDefault(f);
        public object? GetData(Type t) => GetData(t.FullName ?? "");
        public bool GetDataPresent(string f) => _d.ContainsKey(f);
        public string[] GetFormats() => _d.Keys.ToArray();
        public void SetData(string f, object? d) { _d[f] = d; }
    }
    public static class DataFormats { public const string FileDrop = "FileDrop", Text = "Text", UnicodeText = "UnicodeText"; }
    public class DragEventArgs : EventArgs
    {
        public IDataObject? Data { get; } public int X { get; } public int Y { get; } public DragDropEffects Effect { get; set; } public DragDropEffects AllowedEffect { get; } public int KeyState { get; }
        public DragEventArgs(IDataObject? d, int ks, int x, int y, DragDropEffects allowed, DragDropEffects effect) { Data = d; KeyState = ks; X = x; Y = y; AllowedEffect = allowed; Effect = effect; }
    }
    public delegate void DragEventHandler(object? sender, DragEventArgs e);

    public class Cursor : IDisposable
    {
        public string Name { get; }
        internal int SdlId { get; }
        internal Cursor(string name, int sdl) { Name = name; SdlId = sdl; }
        public static Cursor Current { get; set; } = Cursors.Default;
        public static Point Position { get => HostState.MousePosition; set { } }
        public static void Hide() { }
        public static void Show() { }
        public Size Size => new(16, 16);
        public IntPtr Handle => IntPtr.Zero;
        public void Dispose() { }
        public override string ToString() => $"[Cursor: {Name}]";
    }
    public static class Cursors
    {
        // SDL_SystemCursor ids
        public static readonly Cursor Default = new("Default", 0), IBeam = new("IBeam", 1), WaitCursor = new("WaitCursor", 2), Cross = new("Cross", 3),
            SizeNWSE = new("SizeNWSE", 5), SizeNESW = new("SizeNESW", 6), SizeWE = new("SizeWE", 7), SizeNS = new("SizeNS", 8), SizeAll = new("SizeAll", 9),
            No = new("No", 10), Hand = new("Hand", 11), Arrow = Default, AppStarting = WaitCursor, Help = Default, HSplit = SizeNS, VSplit = SizeWE,
            UpArrow = Default, PanEast = SizeWE, PanWest = SizeWE, PanNorth = SizeNS, PanSouth = SizeNS;
    }

    public class Screen
    {
        public Rectangle Bounds { get; }
        public Rectangle WorkingArea { get; }
        public bool Primary => true;
        public string DeviceName => "DISPLAY1";
        public int BitsPerPixel => 32;
        private Screen(Rectangle r) { Bounds = WorkingArea = r; }
        public static Screen PrimaryScreen => new(HostState.DisplayBounds);
        public static Screen[] AllScreens => new[] { PrimaryScreen };
        public static Screen FromControl(Control c) => PrimaryScreen;
        public static Screen FromPoint(Point p) => PrimaryScreen;
        public static Screen FromRectangle(Rectangle r) => PrimaryScreen;
        public static Screen FromHandle(IntPtr h) => PrimaryScreen;
        public static Rectangle GetWorkingArea(Control c) => PrimaryScreen.WorkingArea;
        public static Rectangle GetBounds(Control c) => PrimaryScreen.Bounds;
    }

    public static class SystemInformation
    {
        public static Size PrimaryMonitorSize => HostState.DisplayBounds.Size;
        public static Rectangle WorkingArea => HostState.DisplayBounds;
        public static int VerticalScrollBarWidth => 12; public static int HorizontalScrollBarHeight => 12;
        public static int CaptionHeight => 32; public static int BorderSize_ => 1;
        public static Size BorderSize => new(1, 1); public static Size FrameBorderSize => new(1, 1);
        public static int DoubleClickTime => 400; public static Size DoubleClickSize => new(4, 4);
        public static bool UserInteractive => true; public static int MouseWheelScrollLines => 3;
        public static bool HighContrast => false;
    }

    public static class Clipboard
    {
        public static void SetText(string s) { HostState.ClipboardSet(s); }
        public static string GetText() => HostState.ClipboardGet();
        public static bool ContainsText() => GetText().Length > 0;
        public static void Clear() => SetText("");
        public static void SetDataObject(object o) { if (o is string s) SetText(s); }
        public static void SetDataObject(object o, bool copy) => SetDataObject(o);
    }
}
