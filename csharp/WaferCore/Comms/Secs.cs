namespace WaferCore.Comms;

/// <summary>
/// Message catalogue: one factory method per message the tool understands.
/// </summary>
public static class Secs
{
    // Collection event IDs (CEID) the tool can report
    public const int CeidWaferScanComplete = 2001;
    public const int CeidToolStateChanged  = 2002;
    public const int CeidCassetteComplete  = 2003;

    // Alarm ID (ALID)
    public const int AlidProcessFault = 3001;

    // Host command acknowledge codes (HCACK)
    public const int HcackOk               = 0;   // accepted, will be performed
    public const int HcackUnknownCommand   = 1;   // command does not exist
    public const int HcackCannotPerformNow = 2;   // valid command, wrong state right now

    // Remote commands (RCMD)
    public const string CmdStart  = "START";
    public const string CmdStop   = "STOP";
    public const string CmdPause  = "PAUSE";
    public const string CmdResume = "RESUME";
    public const string CmdReset  = "RESET";

    // ---------- S1: equipment status ----------

    public static SecsMessage AreYouThere(uint systemBytes)
        => new(1, 1, true, systemBytes, Fields());

    public static SecsMessage OnLineData(SecsMessage request, string model, string softRev)
        => new(1, 2, false, request.SystemBytes, Fields(("MDLN", model), ("SOFTREV", softRev)));

    // ---------- S2: remote control ----------

    public static SecsMessage HostCommand(uint systemBytes, string rcmd)
        => new(2, 41, true, systemBytes, Fields(("RCMD", rcmd)));

    public static SecsMessage HostCommandAck(SecsMessage request, int hcack)
        => new(2, 42, false, request.SystemBytes,
               Fields(("RCMD", request.Get("RCMD")), ("HCACK", hcack.ToString())));

    // ---------- S6: event reports ----------

    public static SecsMessage EventReport(uint systemBytes, int ceid, params (string Key, string Value)[] data)
    {
        var body = Fields(("CEID", ceid.ToString()));
        foreach (var (key, value) in data)
            body[key] = value;
        return new(6, 11, true, systemBytes, body);
    }

    public static SecsMessage EventAck(SecsMessage request)
        => new(6, 12, false, request.SystemBytes, Fields(("ACKC6", "0")));

    // ---------- S5: alarms ----------

    // ALCD: bit 8 (value 128) means "alarm set"; 0 means "alarm cleared"
    public static SecsMessage AlarmReport(uint systemBytes, int alid, string text, bool isSet)
        => new(5, 1, true, systemBytes,
               Fields(("ALCD", isSet ? "128" : "0"), ("ALID", alid.ToString()), ("ALTX", text)));

    public static SecsMessage AlarmAck(SecsMessage request)
        => new(5, 2, false, request.SystemBytes, Fields(("ACKC5", "0")));

    // Builds a dictionary that keeps fields in the order given
    private static Dictionary<string, string> Fields(params (string Key, string Value)[] items)
    {
        var fields = new Dictionary<string, string>();
        foreach (var (key, value) in items)
            fields[key] = value;
        return fields;
    }
}