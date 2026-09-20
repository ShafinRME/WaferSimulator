namespace WaferCore;

/// <summary>
/// Every state a wafer can be in while moving through the tool.
/// Mirrors a real cassette-to-cassette (C2C) process flow.
/// </summary>
public enum WaferState
{
    Empty,      // slot has no wafer
    Waiting,    // wafer is in the cassette, not yet processed
    Aligning,   // robot is aligning the wafer (notch/flat finding)
    Scanning,   // laser is scanning the wafer surface
    Done,       // scan finished successfully
    Failed      // an error happened during processing
}