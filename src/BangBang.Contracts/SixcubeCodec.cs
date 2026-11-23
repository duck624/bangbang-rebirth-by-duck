using System.Buffers.Binary;

namespace BangBang.Contracts;

public sealed record SixcubeFrame(ushort MessageId, byte[] Payload);
/// <summary>Source client framing only, not a claim that all native messages are ported.</summary>
public sealed class SixcubeDecoder
{
    private readonly byte[] _pending = new byte[ushort.MaxValue];
    private int _count;
    public bool HandshakeComplete { get; private set; }
    public IReadOnlyList<SixcubeFrame> Push(ReadOnlySpan<byte> bytes)
    {
        var output = new List<SixcubeFrame>();
        // Drain complete frames as bytes arrive, accepting concatenated large
        // messages without ever retaining more than one bounded native frame.
        foreach (byte value in bytes)
        {
            if (_count == _pending.Length) throw new InvalidDataException("Native frame buffer exceeded.");
            _pending[_count++] = value;
            if (!HandshakeComplete)
            {
                if (_count < 2) continue;
                if (_pending[0] != 0 || _pending[1] != 0) throw new InvalidDataException("Missing 00 00 handshake.");
                HandshakeComplete = true; _count = 0; continue;
            }
            if (_count < 2) continue;
            int length = BinaryPrimitives.ReadUInt16LittleEndian(_pending);
            if (length < 8) throw new InvalidDataException("Invalid Sixcube length.");
            if (_count == length)
            {
                if (BinaryPrimitives.ReadUInt32LittleEndian(_pending.AsSpan(4)) != 0)
                    throw new InvalidDataException("Unsupported Sixcube header flags.");
                output.Add(new(BinaryPrimitives.ReadUInt16LittleEndian(_pending.AsSpan(2)), _pending.AsSpan(8, length - 8).ToArray()));
                _count = 0;
            }
        }
        return output;
    }
    public static byte[] Encode(ushort message, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > ushort.MaxValue - 8) throw new ArgumentOutOfRangeException(nameof(payload));
        byte[] frame = new byte[payload.Length + 8];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2), message);
        payload.CopyTo(frame.AsSpan(8)); return frame;
    }
}
