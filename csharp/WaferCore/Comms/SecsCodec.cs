using System.Buffers.Binary;
using System.Text;

namespace WaferCore.Comms;

/// <summary>
/// Converts SecsMessage to and from bytes (HSMS-style framing) and reads/writes whole
/// messages on a stream. TCP is a byte stream, so this class supplies the message boundaries.
/// </summary>
public static class SecsCodec
{
    public const int HeaderLength = 10;
    public const int MaxMessageLength = 1_000_000;   // refuse absurd lengths from a bad or hostile peer

    // ---------- Encode ----------

    /// <summary>Returns the complete frame: 4-byte length prefix + header + body.</summary>
    public static byte[] Encode(SecsMessage message)
    {
        if (message.StreamId > 127)
            throw new ArgumentException("Stream ID must be 0-127 (the W-bit uses the top bit).", nameof(message));

        using var bodyStream = new MemoryStream();
        WriteUInt16(bodyStream, checked((ushort)message.Body.Count));
        foreach (var (key, value) in message.Body)
        {
            WriteString(bodyStream, key);
            WriteString(bodyStream, value);
        }
        byte[] body = bodyStream.ToArray();

        int payloadLength = HeaderLength + body.Length;
        var frame = new byte[4 + payloadLength];

        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, 4), (uint)payloadLength);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), SecsMessage.DefaultSessionId);
        frame[6] = (byte)(message.StreamId | (message.ReplyExpected ? 0x80 : 0));
        frame[7] = message.FunctionId;
        frame[8] = 0;                                   // PType: SECS-II
        frame[9] = 0;                                   // SType: data message
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(10, 4), message.SystemBytes);
        body.CopyTo(frame, 14);

        return frame;
    }

    // ---------- Decode ----------

    /// <summary>Decodes header + body (WITHOUT the 4-byte length prefix). Throws InvalidDataException if malformed.</summary>
    public static SecsMessage Decode(byte[] payload)
    {
        if (payload.Length < HeaderLength)
            throw new InvalidDataException($"Message is {payload.Length} bytes, shorter than the {HeaderLength}-byte header.");

        // Bytes 0-1 are the session ID. This simulator has a single session, so it is not checked.
        bool replyExpected = (payload[2] & 0x80) != 0;
        byte stream = (byte)(payload[2] & 0x7F);
        byte function = payload[3];
        byte pType = payload[4];
        byte sType = payload[5];
        uint systemBytes = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(6, 4));

        if (pType != 0)
            throw new InvalidDataException($"Unsupported PType {pType}.");
        if (sType != 0)
            throw new InvalidDataException($"Unsupported SType {sType}: only data messages are implemented.");

        var body = new Dictionary<string, string>();
        int pos = HeaderLength;

        // A real S1F1 has an empty body, so accept that too.
        if (payload.Length > HeaderLength)
        {
            int fieldCount = ReadUInt16(payload, ref pos);
            for (int i = 0; i < fieldCount; i++)
            {
                string key = ReadString(payload, ref pos);
                string value = ReadString(payload, ref pos);
                body[key] = value;
            }

            if (pos != payload.Length)
                throw new InvalidDataException($"{payload.Length - pos} unexpected trailing bytes.");
        }

        return new SecsMessage(stream, function, replyExpected, systemBytes, body);
    }

    // ---------- Stream I/O ----------

    public static async Task WriteAsync(Stream stream, SecsMessage message, CancellationToken token = default)
    {
        byte[] frame = Encode(message);
        await stream.WriteAsync(frame, token);
        await stream.FlushAsync(token);
    }

    /// <summary>
    /// Reads exactly one message. Returns null if the peer closed the connection cleanly between messages.
    /// Throws EndOfStreamException if the connection closes in the middle of a message.
    /// </summary>
    public static async Task<SecsMessage?> ReadAsync(Stream stream, CancellationToken token = default)
    {
        // A read may return fewer bytes than requested, so loop until we have all 4 length bytes.
        var lengthBytes = new byte[4];
        int got = 0;
        while (got < 4)
        {
            int n = await stream.ReadAsync(lengthBytes.AsMemory(got, 4 - got), token);
            if (n == 0)
            {
                if (got == 0)
                    return null;                        // clean close between messages
                throw new EndOfStreamException("Connection closed inside a length prefix.");
            }
            got += n;
        }

        uint length = BinaryPrimitives.ReadUInt32BigEndian(lengthBytes);
        if (length < HeaderLength || length > MaxMessageLength)
            throw new InvalidDataException($"Invalid message length {length}.");

        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, token);  // loops until full; throws EndOfStreamException if cut short
        return Decode(payload);
    }

    // ---------- Helpers ----------

    private static void WriteUInt16(Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        stream.Write(buffer);
    }

    private static void WriteString(Stream stream, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > ushort.MaxValue)
            throw new ArgumentException("Field is too long for the protocol (max 65535 bytes).");

        WriteUInt16(stream, (ushort)bytes.Length);
        stream.Write(bytes);
    }

    private static int ReadUInt16(byte[] data, ref int pos)
    {
        if (pos + 2 > data.Length)
            throw new InvalidDataException("Message ends in the middle of a length field.");

        int value = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2));
        pos += 2;
        return value;
    }

    private static string ReadString(byte[] data, ref int pos)
    {
        int length = ReadUInt16(data, ref pos);
        if (pos + length > data.Length)
            throw new InvalidDataException("Field data runs past the end of the message.");

        string text = Encoding.UTF8.GetString(data, pos, length);
        pos += length;
        return text;
    }
}