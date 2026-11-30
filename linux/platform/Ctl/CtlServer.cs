using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MixDock.Linux;

/// <summary>The control socket: `harp-mxr --ctl &lt;command&gt;` talks to the running app through `$XDG_RUNTIME_DIR/harp-mxr.sock` (another node prefix
/// gives `&lt;prefix&gt;.sock`). One request per connection: a JSON array of strings (or a plain space-separated line) ending in \n; one JSON object
/// reply ending in \n. Replies always carry `"ok": true|false`; failures carry `"error"`.</summary>
public sealed class CtlServer : IDisposable
{
    public const int HandlerTimeoutMs = 25000, ReadTimeoutMs = 3000;
    readonly string _path; readonly Func<string[], Task<string>> _handle;
    Socket? _listener; Thread? _thread; volatile bool _stop; bool _owned;
    public string Path => _path;

    public CtlServer(string path, Func<string[], Task<string>> handler) { _path = path; _handle = handler; }

    // ---- wire format (pure)
    public static string[] ParseRequest(string line)
    {
        line = line.Trim();
        if (line.StartsWith('['))
        {
            try { return JsonSerializer.Deserialize<string[]>(line) ?? Array.Empty<string>(); } catch (JsonException) { }
        }
        return Tokenize(line);
    }
    /// <summary>Space separated, "double" and 'single' quotes group, backslash escapes inside double quotes.</summary>
    public static string[] Tokenize(string line)
    {
        var l = new List<string>(); var sb = new StringBuilder(); char q = '\0'; bool any = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q != '\0')
            {
                if (c == q) q = '\0';
                else if (c == '\\' && q == '"' && i + 1 < line.Length) sb.Append(line[++i]);
                else sb.Append(c);
            }
            else if (c is '"' or '\'') { q = c; any = true; }
            else if (char.IsWhiteSpace(c)) { if (sb.Length > 0 || any) { l.Add(sb.ToString()); sb.Clear(); any = false; } }
            else sb.Append(c);
        }
        if (sb.Length > 0 || any) l.Add(sb.ToString());
        return l.ToArray();
    }
    public static string SerializeRequest(string[] args) => JsonSerializer.Serialize(args);

    public static string Ok(object? payload = null) => Reply(true, null, payload);
    public static string Fail(string error, object? payload = null) => Reply(false, error, payload);
    static string Reply(bool ok, string? error, object? payload)
    {
        var d = new Dictionary<string, object?> { ["ok"] = ok };
        if (error != null) d["error"] = error;
        if (payload is IDictionary<string, object?> extra) foreach (var kv in extra) d[kv.Key] = kv.Value;
        else if (payload != null) d["result"] = payload;
        return JsonSerializer.Serialize(d);
    }
    public static bool ReplyIsOk(string json)
    {
        try { using var doc = JsonDocument.Parse(json); return doc.RootElement.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True; }
        catch (JsonException) { return false; }
    }

    // ---- client side
    /// <summary>Sends one command; returns the reply line, or null when nothing is listening / it did not answer.</summary>
    public static string? Send(string socketPath, string[] args, int timeoutMs = HandlerTimeoutMs + 3000)
    {
        try
        {
            using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { ReceiveTimeout = timeoutMs, SendTimeout = 3000 };
            s.Connect(new UnixDomainSocketEndPoint(socketPath));
            s.Send(Encoding.UTF8.GetBytes(SerializeRequest(args) + "\n"));
            var sb = new StringBuilder(); var buf = new byte[4096];
            while (true)
            {
                int n = s.Receive(buf);
                if (n <= 0) break;
                sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                if (sb.ToString().Contains('\n')) break;
            }
            var reply = sb.ToString().Trim();
            return reply.Length == 0 ? null : reply;
        }
        catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>True when a live HARP//MXR answers on the socket.</summary>
    public static bool Probe(string socketPath) => File.Exists(socketPath) && Send(socketPath, new[] { "ping" }, 1500) != null;

    // ---- server side
    /// <summary>Binds the socket. False when a live instance already owns it (single instance); a stale socket file is replaced.</summary>
    public bool Start()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
        if (File.Exists(_path))
        {
            if (Probe(_path)) return false;
            try { File.Delete(_path); } catch { }
        }
        var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            s.Bind(new UnixDomainSocketEndPoint(_path));
            try { File.SetUnixFileMode(_path, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            s.Listen(8);
        }
        catch (SocketException) { s.Dispose(); return false; }
        _listener = s; _owned = true;
        _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "HARP-MXR ctl" };
        _thread.Start();
        return true;
    }

    void AcceptLoop()
    {
        while (!_stop)
        {
            Socket c;
            try { c = _listener!.Accept(); }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { if (_stop) break; Thread.Sleep(100); continue; }
            _ = Task.Run(() => Serve(c));
        }
    }

    async Task Serve(Socket c)
    {
        using (c)
        {
            string reply;
            try
            {
                c.ReceiveTimeout = ReadTimeoutMs; c.SendTimeout = 3000;
                var sb = new StringBuilder(); var buf = new byte[4096];
                while (sb.Length < 65536)
                {
                    int n = c.Receive(buf);
                    if (n <= 0) break;
                    sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                    if (sb.ToString().Contains('\n')) break;
                }
                var args = ParseRequest(sb.ToString());
                if (args.Length == 0) reply = Fail("empty command");
                else
                {
                    var work = Task.Run(() => _handle(args));
                    reply = await Task.WhenAny(work, Task.Delay(HandlerTimeoutMs)) == work ? await work : Fail($"'{args[0]}' timed out");
                }
            }
            catch (Exception ex) { reply = Fail(ex.Message); }
            try { c.Send(Encoding.UTF8.GetBytes(reply + "\n")); } catch { }
        }
    }

    public void Dispose()
    {
        _stop = true;
        try { _listener?.Dispose(); } catch { }
        try { _thread?.Join(500); } catch { }
        if (_owned) { try { File.Delete(_path); } catch { } _owned = false; }
    }
}

/// <summary>`harp-mxr --ctl &lt;command...&gt;`: prints the JSON reply, exits 0 when it says ok, 1 otherwise. Never starts a UI.</summary>
public static class CtlClient
{
    public static int Run(string[] args, TextWriter @out)
    {
        if (args.Length == 0) { @out.WriteLine(CtlServer.Fail("usage: harp-mxr --ctl <command> [args]  (status, sources, source a|b <id|name>, release a|b, load a|b <file>, play|pause a|b, pause-all, crossfader <0..1>, automix on|off, mix-now, quit)")); return 1; }
        var reply = CtlServer.Send(XdgPaths.SocketPath(), args);
        if (reply == null) { @out.WriteLine(CtlServer.Fail("HARP//MXR is not running")); return 1; }
        @out.WriteLine(reply);
        return CtlServer.ReplyIsOk(reply) ? 0 : 1;
    }
}
