namespace WaferCore.Comms;

/// <summary>
/// One SECS-style message. Example: S6F11 (event report) with a few key=value fields.
/// </summary>
public record SecsMessage(
    byte StreamId,
    byte FunctionId,
    bool ReplyExpected,                       // the "W-bit"
    uint SystemBytes,                         // transaction number; a reply copies it from its request
    IReadOnlyDictionary<string, string> Body)
{
    public const ushort DefaultSessionId = 1;

    public string Name => $"S{StreamId}F{FunctionId}";

    public string Get(string key, string fallback = "")
        => Body.TryGetValue(key, out var value) ? value : fallback;

    public override string ToString()
    {
        string head = $"{Name}{(ReplyExpected ? " W" : "")} [sys {SystemBytes}]";
        return Body.Count == 0
            ? head
            : head + "  " + string.Join(", ", Body.Select(kv => $"{kv.Key}={kv.Value}"));
    }
}