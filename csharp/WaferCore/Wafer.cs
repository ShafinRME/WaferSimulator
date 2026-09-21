namespace WaferCore;

/// <summary>
/// Data carried by the StateChanged event: what the state was, and what it is now.
/// </summary>
public class WaferStateChangedEventArgs : EventArgs
{
    public WaferState OldState { get; }
    public WaferState NewState { get; }

    public WaferStateChangedEventArgs(WaferState oldState, WaferState newState)
    {
        OldState = oldState;
        NewState = newState;
    }
}

/// <summary>
/// One wafer sitting in a cassette slot.
/// </summary>
public class Wafer
{
    private WaferState _state;

    public int Slot { get; }
    public string Id { get; }

        // double? means "a number, or null if not measured yet"
    public double? BowMicrons { get; set; }

    // Full scan data, kept so the UI can draw the wafer map. Null until the wafer is scanned.
    public WaferResult? Result { get; set; }

    // Read-only from outside. Only SetState() can change it.
    public WaferState State => _state;

    // Observer pattern: other code subscribes to this event.
    public event EventHandler<WaferStateChangedEventArgs>? StateChanged;

    public Wafer(int slot, WaferState initialState = WaferState.Waiting)
    {
        Slot = slot;
        Id = $"W{slot:D2}";
        _state = initialState;
    }

    public void SetState(WaferState newState)
    {
        if (newState == _state)
            return; // nothing changed, so no event

        var oldState = _state;
        _state = newState;

        // ?. means "only call it if someone is subscribed"
        StateChanged?.Invoke(this, new WaferStateChangedEventArgs(oldState, newState));
    }

    public override string ToString()
    {
        string bow = BowMicrons.HasValue ? $" | bow {BowMicrons.Value:F1} um" : "";
        return $"{Id} (slot {Slot}) - {_state}{bow}";
    }
}