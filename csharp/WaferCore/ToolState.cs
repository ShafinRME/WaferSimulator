namespace WaferCore;

/// <summary>
/// Overall state of the whole tool (not a single wafer).
/// </summary>
public enum ToolState
{
    Idle,       // ready, not scanning
    Running,    // processing wafers
    Paused,     // temporarily halted, can resume
    Alarm       // fault, must be reset to Idle before running again
}