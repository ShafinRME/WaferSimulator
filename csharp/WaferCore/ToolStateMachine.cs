namespace WaferCore;

public class ToolStateChangedEventArgs : EventArgs
{
    public ToolState OldState { get; }
    public ToolState NewState { get; }

    public ToolStateChangedEventArgs(ToolState oldState, ToolState newState)
    {
        OldState = oldState;
        NewState = newState;
    }
}

/// <summary>
/// Thread-safe state machine that only allows legal transitions.
/// </summary>
public class ToolStateMachine
{
    private readonly object _lock = new();
    private ToolState _state = ToolState.Idle;

    // The rules: from each state, which states may we move to?
    private static readonly Dictionary<ToolState, ToolState[]> Allowed = new()
    {
        [ToolState.Idle]    = new[] { ToolState.Running },
        [ToolState.Running] = new[] { ToolState.Paused, ToolState.Idle, ToolState.Alarm },
        [ToolState.Paused]  = new[] { ToolState.Running, ToolState.Idle, ToolState.Alarm },
        [ToolState.Alarm]   = new[] { ToolState.Idle }
    };

    public event EventHandler<ToolStateChangedEventArgs>? StateChanged;

    public ToolState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    public bool CanTransitionTo(ToolState target)
    {
        lock (_lock)
        {
            return Allowed[_state].Contains(target);
        }
    }

    /// <summary>
    /// Attempts the transition. Returns false (and changes nothing) if it is illegal.
    /// </summary>
    public bool TryTransition(ToolState target)
    {
        ToolState oldState;

        lock (_lock)
        {
            if (!Allowed[_state].Contains(target))
                return false;

            oldState = _state;
            _state = target;
        }

        // Raise the event OUTSIDE the lock, so a slow subscriber can't block
        // other threads or cause a deadlock.
        StateChanged?.Invoke(this, new ToolStateChangedEventArgs(oldState, target));
        return true;
    }
}