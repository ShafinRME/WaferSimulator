using System.Net.Sockets;

namespace WaferCore.Comms;

/// <summary>
/// The host side of the link: connects to one piece of equipment, sends requests and
/// waits for their replies, while a background task delivers anything the equipment
/// sends on its own (event reports, alarms) through the Unsolicited event.
/// </summary>
public sealed class HostClient : IAsyncDisposable
{
    private readonly TcpClient _client = new();
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _readLoop;

    // A reply is matched to its request by system bytes. Whoever is waiting for a given
    // system bytes value gets exactly one TaskCompletionSource here.
    private readonly Dictionary<uint, TaskCompletionSource<SecsMessage>> _pending = new();
    private readonly object _pendingLock = new();

    private int _systemCounter;

    /// <summary>Raised (on the reader thread) for anything the equipment sent that nobody is waiting for.</summary>
    public event EventHandler<SecsMessage>? Unsolicited;

    public event EventHandler<string>? Log;

    public bool IsConnected => _client.Connected;

    public async Task ConnectAsync(string hostName, int port, CancellationToken token = default)
    {
        await _client.ConnectAsync(hostName, port, token);
        _client.NoDelay = true;
        _stream = _client.GetStream();

        _cts = new CancellationTokenSource();
        _readLoop = Task.Run(() => ReadLoopAsync(_cts.Token));
        Write($"Connected to {hostName}:{port}");
    }

    public uint NextSystemBytes() => (uint)Interlocked.Increment(ref _systemCounter);

    /// <summary>Sends a request and waits for the reply with the same system bytes, or times out.</summary>
    public async Task<SecsMessage> SendAsync(SecsMessage request, TimeSpan timeout, CancellationToken token = default)
    {
        if (_stream == null)
            throw new InvalidOperationException("Not connected.");

        var tcs = new TaskCompletionSource<SecsMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pendingLock)
            _pending[request.SystemBytes] = tcs;

        try
        {
            await SecsCodec.WriteAsync(_stream, request, token);
            Write($"HOST -> EQP  {request}");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(timeout);
            await using var _ = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException($"No reply to {request.Name} within {timeout.TotalSeconds:F0}s.")));

            return await tcs.Task;
        }
        finally
        {
            lock (_pendingLock)
                _pending.Remove(request.SystemBytes);
        }
    }

    private async Task ReadLoopAsync(CancellationToken token)
    {
        try
        {
            while (true)
            {
                SecsMessage? message = await SecsCodec.ReadAsync(_stream!, token);
                if (message == null)
                {
                    Write("Equipment closed the connection");
                    break;
                }

                TaskCompletionSource<SecsMessage>? waiter = null;
                lock (_pendingLock)
                {
                    if (_pending.TryGetValue(message.SystemBytes, out var found))
                        waiter = found;
                }

                if (waiter != null)
                    waiter.TrySetResult(message);          // completes the matching SendAsync call
                else
                    Unsolicited?.Invoke(this, message);     // an event report or alarm nobody asked for
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Write($"Connection lost: {ex.Message}");
        }
        finally
        {
            // Anyone still waiting for a reply must not hang forever just because the link died.
            lock (_pendingLock)
            {
                foreach (var waiter in _pending.Values)
                    waiter.TrySetException(new IOException("Connection closed while waiting for a reply."));
                _pending.Clear();
            }
        }
    }

    private void Write(string text) => Log?.Invoke(this, text);

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _client.Close();
        if (_readLoop != null)
        {
            try { await _readLoop; } catch { /* already logged inside the loop */ }
        }
        _cts?.Dispose();
    }
}