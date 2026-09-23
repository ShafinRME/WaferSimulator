using WaferCore.Comms;
using Xunit;

namespace WaferCore.Tests;

public class SecsCodecTests
{
    [Fact]
    public void EncodeThenDecode_RoundTrips()
    {
        var original = Secs.EventReport(42, Secs.CeidWaferScanComplete, ("WAFER", "W01"), ("BOW_UM", "25.3"));

        byte[] frame = SecsCodec.Encode(original);
        var decoded = SecsCodec.Decode(frame[4..]);   // strip the 4-byte length prefix

        Assert.Equal(original.StreamId, decoded.StreamId);
        Assert.Equal(original.FunctionId, decoded.FunctionId);
        Assert.Equal(original.ReplyExpected, decoded.ReplyExpected);
        Assert.Equal(original.SystemBytes, decoded.SystemBytes);
        Assert.Equal(original.Get("WAFER"), decoded.Get("WAFER"));
        Assert.Equal(original.Get("BOW_UM"), decoded.Get("BOW_UM"));
    }

    [Fact]
    public void EncodeThenDecode_EmptyBody_RoundTrips()
    {
        var original = Secs.AreYouThere(1);

        byte[] frame = SecsCodec.Encode(original);
        var decoded = SecsCodec.Decode(frame[4..]);

        Assert.Equal("S1F1", decoded.Name);
        Assert.True(decoded.ReplyExpected);
        Assert.Empty(decoded.Body);
    }

    [Fact]
    public void WBit_IsEncodedInTopBitOfStreamByte()
    {
        var withReply = new SecsMessage(1, 1, true, 1, new Dictionary<string, string>());
        byte[] frame = SecsCodec.Encode(withReply);

        // Byte 6 of the frame is (W-bit | stream). 0x80 = W-bit set.
        Assert.Equal(0x81, frame[6]);
    }

    [Fact]
    public void Decode_TooShort_ThrowsInvalidDataException()
    {
        byte[] tooShort = new byte[5];   // shorter than the 10-byte header
        Assert.Throws<InvalidDataException>(() => SecsCodec.Decode(tooShort));
    }

    [Fact]
    public void Decode_TrailingGarbage_ThrowsInvalidDataException()
    {
        byte[] frame = SecsCodec.Encode(Secs.AreYouThere(1));
        byte[] payload = frame[4..];
        byte[] corrupted = payload.Concat(new byte[] { 0xFF, 0xFF, 0xFF }).ToArray();

        Assert.Throws<InvalidDataException>(() => SecsCodec.Decode(corrupted));
    }

    [Theory]
    [InlineData(Secs.CmdStart)]
    [InlineData(Secs.CmdStop)]
    [InlineData(Secs.CmdPause)]
    public void HostCommand_CarriesRcmdField(string command)
    {
        var message = Secs.HostCommand(1, command);
        Assert.Equal(command, message.Get("RCMD"));
        Assert.Equal("S2F41", message.Name);
    }

    [Fact]
    public async Task ReadAsync_ReturnsNull_OnCleanClose()
    {
        using var stream = new MemoryStream();   // empty stream = "connection closed immediately"
        var result = await SecsCodec.ReadAsync(stream);
        Assert.Null(result);
    }

    [Fact]
    public async Task ReadAsync_ThrowsEndOfStream_WhenCutMidMessage()
    {
        byte[] whole = SecsCodec.Encode(Secs.EventReport(1, Secs.CeidWaferScanComplete, ("WAFER", "W01")));
        using var stream = new MemoryStream(whole[..^3]);   // last 3 bytes missing

        await Assert.ThrowsAsync<EndOfStreamException>(() => SecsCodec.ReadAsync(stream));
    }
}