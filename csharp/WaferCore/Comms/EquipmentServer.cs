using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace WaferCore.Comms;

/// <summary>
/// The equipment side of the link: listens on TCP, accepts ONE host at a time, answers its
/// requests, and lets the rest of the program push event and alarm reports to it.
/// </summary>
/// <remarks>
/// All events on this class are raised on background threads, never the UI thread.
/// Design: one task reads incoming messages and one task writes outgoing ones. Everything
/// outgoing (replies and reports) goes through a single queue, so writes never interleave
/// and messages leave in the order they were queued.
/// </remarks>
public sealed class EquipmentServer : IDisposable
{
    private readonly int _requestedPort;
    private readonly string _model;
    private readonly string _softRev;
    private readonly Func<string, int> _commandHandler;   // remote command name -> HCACK code

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private Task? _session;

    // Non-null exactly while a host is connected. volatile: it is read from several threads.
    private volatile Channel<SecsMessage>? _outbox;
    private int _systemCounter;

    public EquipmentServer(int port, string model, string softRev, Func<string, int> commandHandler)
    {
        _requestedPort = port;
        _model = model;
        _softRev = softRev;
        _commandHandler = commandHandler;
    }

    public event EventHandler<string>? Log;
    public event EventHandler<bool>? HostConnectionChanged;   // true = connected, false = gone

    /// <summary>The port actually in use (differs from the requested one if you asked for 0).</summary>
    public int Port { get; private set; }

    public bool HostConnected => _outbox != null;

    // ---------- Lifecycle ----------

    public void Start()
    {
        if (_listener != null)
            throw new InvalidOperationException("The server is already started.");

        // Loopback only: nothing outside this PC can connect.
        var listener = new TcpListener(IPAddress.Loopback, _requestedPort);
        listener.Start();
        _listener = listener;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;

        _cts = new CancellationTokenSource();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, _cts.Token));
        Write($"Listening on 127.0.0.1:{Port}");
    }

    public void Stop()
    {
        var cts = _cts;
        if (cts == null)
            return;                              // never started, or already stopped
        _cts = null;

        cts.Cancel();                            // wakes the accept loop and the session
        _listener?.Stop();
        _listener = null;

        var tasks = new[] { _acceptLoop, _session }.OfType<Task>().ToArray();
        try { Task.WaitAll(tasks, TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { }           // both tasks log their own failures
        cts.Dispose();
        Write("Stopped");
    }

    public void Dispose() => Stop();

    // ---------- Sending (called from any thread) ----------

    /// <summary>Numbers for messages WE start (S6F11, S5F1...). Replies copy the number of their request.</summary>
    public uint NextSystemBytes() => (uint)Interlocked.Increment(ref _systemCounter);

    /// <summary>
    /// Queues a message for the host. Returns false, and discards it, if no host is connected
    /// or the queue is full. Never blocks, so it is safe to call from the scanner thread.
    /// </summary>
    public bool Publish(SecsMessage message)
    {
        var outbox = _outbox;
        return outbox != null && outbox.Writer.TryWrite(message);
    }

    public bool PublishEvent(int ceid, params (string Key, string Value)[] data)
        => Publish(Secs.EventReport(NextSystemBytes(), ceid, data));

    public bool PublishAlarm(int alid, string text, bool isSet)
        => Publish(Secs.AlarmReport(NextSystemBytes(), alid, text, isSet));

    // ---------- Accepting connections ----------

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token);

                if (HostConnected)
                {
                    Write($"Second host from {RemoteOf(client)} rejected (one host at a time)");
                    client.Dispose();
                    continue;
                }

                // Not awaited on purpose: the session runs while we go back to accepting (and rejecting).
                _session = RunSessionAsync(client, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Write($"Accept loop failed: {ex.Message}");
        }
    }

    // ---------- One host session ----------

    private async Task RunSessionAsync(TcpClient client, CancellationToken serverToken)
    {
        using (client)
        {
            client.NoDelay = true;               // send small messages at once (no Nagle delay)
            NetworkStream stream = client.GetStream();
            string remote = RemoteOf(client);

            var outbox = Channel.CreateBounded<SecsMessage>(new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.DropWrite,   // full queue: drop the new message, never block
                SingleReader = true
            });
            _outbox = outbox;    // HostConnected is true from here on. There must be NO await before this line.

            using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
            Task writer = WriteLoopAsync(stream, outbox.Reader, sessionCts.Token);

            Write($"Host connected from {remote}");
            HostConnectionChanged?.Invoke(this, true);

            try
            {
                while (true)
                {
                    SecsMessage? message = await SecsCodec.ReadAsync(stream, sessionCts.Token);
                    if (message == null)
                        break;                   // the host closed the connection cleanly

                    HandleMessage(message, outbox.Writer);
                }
                Write("Host disconnected");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                // A session task must never fail silently, so log whatever ended it.
                Write($"Connection lost: {ex.Message}");
            }
            finally
            {
                _outbox = null;
                outbox.Writer.TryComplete();
                sessionCts.Cancel();
                await writer;                    // WriteLoopAsync handles its own errors
                HostConnectionChanged?.Invoke(this, false);
            }
        }
    }

    private async Task WriteLoopAsync(NetworkStream stream, ChannelReader<SecsMessage> reader, CancellationToken token)
    {
        try
        {
            await foreach (var message in reader.ReadAllAsync(token))
            {
                await SecsCodec.WriteAsync(stream, message, token);
                Write($"EQP -> HOST  {message}");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            Write($"Send failed: {ex.Message}");
        }
    }

    private void HandleMessage(SecsMessage message, ChannelWriter<SecsMessage> outbox)
    {
        Write($"HOST -> EQP  {message}");

        switch ((message.StreamId, message.FunctionId))
        {
            case (1, 1):                         // Are You There?
                outbox.TryWrite(Secs.OnLineData(message, _model, _softRev));
                break;

            case (2, 41):                        // Host command
                string rcmd = message.Get("RCMD").Trim().ToUpperInvariant();
                outbox.TryWrite(Secs.HostCommandAck(message, ExecuteCommand(rcmd)));
                break;

            case (6, 12):                        // the host acknowledging one of our event reports
            case (5, 2):                         // ...or one of our alarm reports
                break;                           // nothing to do in this simulator

            default:
                Write($"Unsupported message {message.Name}");
                if (message.ReplyExpected)
                {
                    // In SECS, function 0 means "abort this transaction".
                    outbox.TryWrite(new SecsMessage(message.StreamId, 0, false, message.SystemBytes,
                                                    new Dictionary<string, string>()));
                }
                break;
        }
    }

    private int ExecuteCommand(string rcmd)
    {
        try
        {
            return _commandHandler(rcmd);
        }
        catch (Exception ex)
        {
            // This is the boundary to code we don't control, so the server must survive it.
            Write($"Command handler failed for {rcmd}: {ex.Message}");
            return Secs.HcackCannotPerformNow;
        }
    }

    private void Write(string text) => Log?.Invoke(this, text);

    private static string RemoteOf(TcpClient client)
    {
        try { return client.Client.RemoteEndPoint?.ToString() ?? "unknown"; }
        catch (SocketException) { return "unknown"; }
        catch (ObjectDisposedException) { return "unknown"; }
    }
}