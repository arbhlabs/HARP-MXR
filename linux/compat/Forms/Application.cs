using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using MixDock.Compat.Host;

namespace System.Windows.Forms
{
    /// <summary>The UI thread: a work queue (Invoke/BeginInvoke/await continuations) that the message loop drains.</summary>
    internal static class UiThread
    {
        internal sealed class Pending : IAsyncResult
        {
            public Delegate? Method; public object?[]? Args; public object? Result; public Exception? Error;
            internal readonly ManualResetEventSlim Done = new(false);
            public bool IsCompleted => Done.IsSet; public WaitHandle AsyncWaitHandle => Done.WaitHandle; public object? AsyncState => null; public bool CompletedSynchronously => false;
            public SendOrPostCallback? Callback; public object? State; public bool Sync;
        }
        private static Thread? _ui;
        private static readonly ConcurrentQueue<Pending> Queue = new();
        internal static readonly AutoResetEvent Wake = new(false);
        public static Thread? Thread => _ui;
        public static bool IsUiThread => _ui == null || Environment.CurrentManagedThreadId == _ui.ManagedThreadId;
        public static void Ensure()
        {
            if (_ui != null) return;
            lock (Queue)
            {
                if (_ui != null) return;
                _ui = System.Threading.Thread.CurrentThread;
                if (SynchronizationContext.Current == null) SynchronizationContext.SetSynchronizationContext(new UiSyncContext());
            }
        }
        public static Pending Post(Delegate m, object?[]? args, bool sync = false) { var p = new Pending { Method = m, Args = args, Sync = sync }; Queue.Enqueue(p); WakeUp(); return p; }
        public static void PostCallback(SendOrPostCallback cb, object? state) { Queue.Enqueue(new Pending { Callback = cb, State = state }); WakeUp(); }
        public static void WakeUp() { Wake.Set(); HostState.WakeHost(); }
        public static bool HasWork => !Queue.IsEmpty;
        public static int Drain()
        {
            int n = 0;
            while (Queue.TryDequeue(out var p))
            {
                n++;
                try
                {
                    if (p.Callback != null) p.Callback(p.State);
                    else p.Result = p.Method!.DynamicInvoke(p.Args);
                }
                catch (Exception ex) { p.Error = ex is System.Reflection.TargetInvocationException t && t.InnerException != null ? t.InnerException : ex; if (!p.Sync) Application.OnThreadException(p.Error); }
                finally { p.Done.Set(); }
                if (n > 500) break;
            }
            return n;
        }
    }

    internal sealed class UiSyncContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => UiThread.PostCallback(d, state);
        public override void Send(SendOrPostCallback d, object? state)
        {
            if (UiThread.IsUiThread) { d(state); return; }
            var p = new UiThread.Pending { Callback = d, State = state }; var gate = new ManualResetEventSlim(false);
            UiThread.PostCallback(_ => { try { d(state); } finally { gate.Set(); } }, null); gate.Wait();
        }
        public override SynchronizationContext CreateCopy() => new UiSyncContext();
    }

    /// <summary>System.Windows.Forms.Timer: fires Tick on the UI thread from the message loop.</summary>
    public class Timer : Component
    {
        internal static readonly List<Timer> Active = new();
        private int _interval = 100; private bool _enabled; internal long Due;
        public Timer() { }
        public Timer(IContainer c) { }
        public event EventHandler? Tick;
        public int Interval { get => _interval; set { if (value < 1) throw new ArgumentOutOfRangeException(nameof(value)); _interval = value; if (_enabled) Due = Now() + _interval; } }
        public bool Enabled { get => _enabled; set { if (value) Start(); else Stop(); } }
        public object? Tag { get; set; }
        public void Start() { UiThread.Ensure(); if (_enabled) return; _enabled = true; Due = Now() + _interval; lock (Active) Active.Add(this); UiThread.WakeUp(); }
        public void Stop() { if (!_enabled) return; _enabled = false; lock (Active) Active.Remove(this); }
        protected virtual void OnTick(EventArgs e) => Tick?.Invoke(this, e);
        internal static long Now() => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;
        protected override void Dispose(bool disposing) { Stop(); base.Dispose(disposing); }
        internal static int RunDue()
        {
            long now = Now(); int n = 0; Timer[] due;
            lock (Active) due = Active.Where(t => t.Due <= now).ToArray();
            foreach (var t in due)
            {
                if (!t._enabled) continue;
                t.Due = Math.Max(now, t.Due) + t._interval; n++;     // schedule first: Tick may Stop() it
                try { t.OnTick(EventArgs.Empty); } catch (Exception ex) { Application.OnThreadException(ex); }
            }
            return n;
        }
        /// <summary>Milliseconds until the next timer is due; -1 = none.</summary>
        internal static int NextDueMs()
        {
            lock (Active) { if (Active.Count == 0) return -1; long now = Now(); long m = Active.Min(t => t.Due); return (int)Math.Max(0, m - now); }
        }
    }

    public static class Application
    {
        private static bool _exit;
        private static int _loopDepth;
        public static event ThreadExceptionEventHandler? ThreadException;
        public static event EventHandler? Idle;
        public static event EventHandler? ApplicationExit;
        public static event EventHandler? ThreadExit;
        private static UnhandledExceptionMode _mode;
        internal static List<Form> Forms = new();
        public static FormCollection OpenForms => new(Forms);
        public static string ExecutablePath => Environment.ProcessPath ?? "";
        public static string StartupPath => AppContext.BaseDirectory.TrimEnd('/', '\\');
        public static string ProductName => "HARP//MXR";
        public static string CompanyName => "ARBH Labs";
        public static string ProductVersion => "1.5.0";
        public static string UserAppDataPath => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public static bool MessageLoop => _loopDepth > 0;
        public static bool UseWaitCursor { get; set; }
        public static bool AllowQuit => true;
        public static bool RenderWithVisualStyles => false;
        public static SynchronizationContext? SynchronizationContext => System.Threading.SynchronizationContext.Current;
        public static void EnableVisualStyles() { }
        public static void SetCompatibleTextRenderingDefault(bool v) { }
        public static void SetHighDpiMode(HighDpiMode m) { }
        public static void SetDefaultFont(Font f) { }
        public static void SetUnhandledExceptionMode(UnhandledExceptionMode m) { _mode = m; }
        public static void SetUnhandledExceptionMode(UnhandledExceptionMode m, bool perThread) { _mode = m; }
        public static void AddMessageFilter(IMessageFilter f) { }
        public static void RemoveMessageFilter(IMessageFilter f) { }
        public static void Exit()
        {
            // like WinForms: every open form is asked to close; a form that cancels (MainForm finishes its audio shutdown first) keeps the loop alive
            bool cancelled = false;
            foreach (var f in Forms.ToArray()) { try { f.Close(); } catch { } if (f.IsOpen) cancelled = true; }
            if (!cancelled) _exit = true;
            UiThread.WakeUp();
        }
        public static void Exit(CancelEventArgs e) => Exit();
        public static void ExitThread() { _exit = true; UiThread.WakeUp(); }

        internal static void OnThreadException(Exception ex)
        {
            if (ex is System.Reflection.TargetInvocationException t && t.InnerException != null) ex = t.InnerException;
            var h = ThreadException;
            if (h != null && _mode != UnhandledExceptionMode.ThrowException) { try { h(null, new ThreadExceptionEventArgs(ex)); } catch { } return; }
            if (_mode == UnhandledExceptionMode.ThrowException || h == null) { Console.Error.WriteLine("Unhandled UI exception: " + ex); }
        }

        public static void Run() { UiThread.Ensure(); _exit = false; RunLoop(() => _exit); }
        public static void Run(Form main)
        {
            UiThread.Ensure(); _exit = false;
            main.Visible = true; UiWindow.StartBenchIfRequested();
            RunLoop(() => _exit || main.IsDisposed || !main.IsOpen);
            ApplicationExit?.Invoke(null, EventArgs.Empty);
            UiWindow.Primary?.Shutdown();
        }
        internal static void RaiseActivate() { (UiWindow.Primary?.TopForm as Form)?.RaiseActivated(); }
        internal static void RaiseDeactivate() { (UiWindow.Primary?.TopForm as Form)?.RaiseDeactivate(); }
        public static void Run(ApplicationContext ctx) { if (ctx.MainForm != null) Run(ctx.MainForm); else Run(); }

        internal static void RunLoop(Func<bool> done, int timeoutMs = -1)
        {
            UiThread.Ensure(); _loopDepth++;
            var sw = Stopwatch.StartNew();
            try
            {
                while (!done())
                {
                    if (timeoutMs >= 0 && sw.ElapsedMilliseconds > timeoutMs) break;
                    PumpOnce(true);
                }
            }
            finally { _loopDepth--; }
        }

        /// <summary>One loop iteration: timers, queued work, window events, paint. Blocks (idle, no CPU) when block is true and nothing is due.</summary>
        internal static void PumpOnce(bool block)
        {
            Timer.RunDue();
            UiThread.Drain();
            var win = UiWindow.Primary;
            int wait = 0;
            if (block && !UiThread.HasWork)
            {
                int next = Timer.NextDueMs();
                wait = next < 0 ? 1000 : next;
                if (win != null && win.NeedsPaint) wait = Math.Min(wait, win.MsUntilFrame());
                if (win != null && win.HasPendingTooltip) wait = Math.Min(wait, 50);
            }
            if (win?.Host != null) win.Host.Poll(wait, win);
            else if (wait > 0) UiThread.Wake.WaitOne(Math.Min(wait, 1000));
            Timer.RunDue();
            UiThread.Drain();
            if (win != null) { win.Tick(); if (win.NeedsPaint && win.MsUntilFrame() == 0) win.PaintFrame(); }
            Idle?.Invoke(null, EventArgs.Empty);
        }
        public static void DoEvents() { if (!UiThread.IsUiThread) return; PumpOnce(false); }
        public static void RaiseIdle(EventArgs e) => Idle?.Invoke(null, e);
    }

    public delegate void ThreadExceptionEventHandler(object? sender, ThreadExceptionEventArgs e);
    public class ThreadExceptionEventArgs : EventArgs { public Exception Exception { get; } public ThreadExceptionEventArgs(Exception e) { Exception = e; } }
    public class ApplicationContext { public Form? MainForm { get; set; } public ApplicationContext() { } public ApplicationContext(Form f) { MainForm = f; } public void ExitThread() { Application.ExitThread(); } }
    public class FormCollection : System.Collections.ReadOnlyCollectionBase
    {
        private readonly List<Form> _l; internal FormCollection(List<Form> l) { _l = l.ToList(); foreach (var f in _l) InnerList.Add(f); }
        public Form? this[int i] => _l[i];
        public Form? this[string name] => _l.FirstOrDefault(f => f.Name == name);
    }
}

namespace MixDock
{
    /// <summary>The WinForms project SDK generates this; the Linux build supplies it by hand.</summary>
    internal static partial class ApplicationConfiguration
    {
        public static void Initialize() { System.Windows.Forms.Application.EnableVisualStyles(); }
    }
}
