using System.Collections.Concurrent;

namespace WaferCore;

/// <summary>
/// The tool's brain. Runs the wafer loop on a worker thread and exposes operator commands.
/// NOTE: events are raised on the worker thread, not the caller's thread.
/// </summary>
public class EquipmentController : IDisposable
{
    private readonly Cassette _cassette;
    private readonly ToolStateMachine _machine = new();
    private readonly WaferAnalyzer _analyzer = new();

    // Open = running, closed = paused. Scanner threads wait on it.
    private readonly ManualResetEventSlim _gate = new(true);

    private CancellationTokenSource? _cts;
    private Task? _worker;

    // Tunable for demos and tests
    public int AlignDelayMs { get; set; } = 200;
    public int ScanPointDelayMs { get; set; } = 2;

    // Set to a slot number to simulate a hardware fault on that wafer
    public int? SimulatedFaultSlot { get; set; }

    public event EventHandler<string>? Message;
    public event EventHandler<WaferResult>? WaferCompleted;
    public event EventHandler<ToolStateChangedEventArgs>? ToolStateChanged;

    public EquipmentController(Cassette cassette)
    {
        _cassette = cassette;
        _machine.StateChanged += (s, e) => ToolStateChanged?.Invoke(this, e);
    }

    public ToolState State => _machine.State;
    public Cassette Cassette => _cassette;

    // ---------- Operator commands ----------

    public bool Start()
    {
        if (!_machine.TryTransition(ToolState.Running))
            return false;

        _cts = new CancellationTokenSource();
        _gate.Set();
        var token = _cts.Token;
        _worker = Task.Run(() => ProcessCassette(token));
        return true;
    }

    public bool Pause()
    {
        if (!_machine.TryTransition(ToolState.Paused))
            return false;

        _gate.Reset();      // scanner threads now block at the gate
        return true;
    }

    public bool Resume()
    {
        // The state machine also allows Idle -> Running, so check Paused explicitly.
        if (State != ToolState.Paused)
            return false;
        if (!_machine.TryTransition(ToolState.Running))
            return false;

        _gate.Set();
        return true;
    }

    public void Stop()
    {
        _cts?.Cancel();
        _gate.Set();        // release any thread waiting at the gate
        _worker?.Wait();    // worker never throws (it catches everything), so this is safe
        _machine.TryTransition(ToolState.Idle);
    }

    public bool Reset()
    {
        return State == ToolState.Alarm && _machine.TryTransition(ToolState.Idle);
    }

    /// <summary>Blocks until the worker thread has finished. True if it finished in time.</summary>
    public bool WaitForWorker(int timeoutMs = -1)
    {
        return _worker?.Wait(timeoutMs) ?? true;
    }

    // ---------- Worker thread ----------

    private void ProcessCassette(CancellationToken token)
    {
        try
        {
            Wafer? wafer;
            while ((wafer = _cassette.GetNextWaiting()) != null)
            {
                _gate.Wait(token);                    // hold here while paused
                token.ThrowIfCancellationRequested();
                ProcessWafer(wafer, token);
            }

            Log("Cassette complete");
            _machine.TryTransition(ToolState.Idle);
        }
        catch (OperationCanceledException)
        {
            Log("Stopped by operator");
        }
        catch (Exception ex)
        {
            Log($"ALARM: {ex.Message}");
            _machine.TryTransition(ToolState.Alarm);
        }
    }

    private void ProcessWafer(Wafer wafer, CancellationToken token)
    {
        try
        {
            Log($"{wafer.Id}: aligning");
            wafer.SetState(WaferState.Aligning);

            // A sleep that wakes immediately if Stop() is pressed
            if (token.WaitHandle.WaitOne(AlignDelayMs))
                token.ThrowIfCancellationRequested();

            if (SimulatedFaultSlot == wafer.Slot)
                throw new InvalidOperationException($"Vacuum chuck fault on slot {wafer.Slot}");

            Log($"{wafer.Id}: scanning");
            wafer.SetState(WaferState.Scanning);

            var scanner = new WaferScanner(seed: wafer.Slot, pointDelayMs: ScanPointDelayMs);
            double trueBow = TrueBowFor(wafer);

            using var queue = new BlockingCollection<ScanPoint>(boundedCapacity: 100);

            var producer = Task.Run(() =>
            {
                try { scanner.Scan(wafer, trueBow, queue, _gate, token); }
                finally { queue.CompleteAdding(); }
            });
            var consumer = Task.Run(() => _analyzer.Analyze(wafer.Id, queue, token));

            WaferResult result;
            try
            {
                Task.WaitAll(producer, consumer);
                result = consumer.Result;
            }
            catch (AggregateException ae)
            {
                // Prefer a real error over a cancellation
                throw ae.InnerExceptions.FirstOrDefault(e => e is not OperationCanceledException)
                      ?? new OperationCanceledException(token);
            }

                       wafer.BowMicrons = Math.Round(result.BowMicrons, 1);
            wafer.Result = result;   // set BEFORE the state change, so anyone reacting to Done can already read it
            wafer.SetState(WaferState.Done);
            Log($"{wafer.Id}: done, bow {wafer.BowMicrons:F1} um");
            WaferCompleted?.Invoke(this, result);
        }
        catch (OperationCanceledException)
        {
            wafer.SetState(WaferState.Waiting);       // put it back so it can be re-run
            throw;
        }
        catch (Exception)
        {
            wafer.SetState(WaferState.Failed);
            throw;                                    // ProcessCassette turns this into an Alarm
        }
    }

    // Every slot gets a repeatable "true" bow between -30 and +30 um
    private static double TrueBowFor(Wafer wafer)
    {
        return Math.Round(new Random(wafer.Slot * 31).NextDouble() * 60 - 30, 1);
    }

    private void Log(string text) => Message?.Invoke(this, text);

    public void Dispose()
    {
        Stop();
        _gate.Dispose();
        _cts?.Dispose();
    }
}