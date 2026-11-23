using System.Text;

namespace BangBang.Contracts;

public sealed class NativeWriter : IDisposable
{
    private readonly MemoryStream _stream = new();
    private readonly BinaryWriter _writer;
    public NativeWriter() => _writer = new(_stream, new UTF8Encoding(false, true), true);
    public NativeWriter U8(int value) { _writer.Write(checked((byte)value)); return this; }
    public NativeWriter I8(int value) { _writer.Write(checked((sbyte)value)); return this; }
    public NativeWriter U16(int value) { _writer.Write(checked((ushort)value)); return this; }
    public NativeWriter I16(int value) { _writer.Write(checked((short)value)); return this; }
    public NativeWriter U32(long value) { _writer.Write(checked((uint)value)); return this; }
    public NativeWriter I32(int value) { _writer.Write(value); return this; }
    public NativeWriter U64(ulong value) { _writer.Write(value); return this; }
    public NativeWriter F32(float value) { _writer.Write(value); return this; }
    public NativeWriter Raw(ReadOnlySpan<byte> value) { _writer.Write(value); return this; }
    public NativeWriter String(string value)
    {
        byte[] bytes = new UTF8Encoding(false, true).GetBytes(value);
        U16(bytes.Length); _writer.Write(bytes); return this;
    }
    public byte[] Bytes() => _stream.ToArray();
    public void Dispose() { _writer.Dispose(); _stream.Dispose(); }
}
public sealed class NativeReader
{
    private readonly byte[] _bytes;
    private int _position;
    public NativeReader(byte[] bytes) => _bytes = bytes;
    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > _bytes.Length - _position) throw new ArgumentException("Gói yêu cầu bị thiếu dữ liệu.");
        var result = _bytes.AsSpan(_position, count); _position += count; return result;
    }
    public int U8() => Take(1)[0];
    public int U16() => System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
    public int I16() => System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(Take(2));
    public uint U32() => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
    public int Id() => checked((int)U32());
    public int I32() => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    public string String(int maximum = 200)
    {
        int length = U16();
        if (length > maximum) throw new ArgumentException("Chuỗi trong gói yêu cầu quá dài.");
        try { return new UTF8Encoding(false, true).GetString(Take(length)); }
        catch (DecoderFallbackException) { throw new ArgumentException("Chuỗi UTF-8 không hợp lệ."); }
    }
    public void End()
    {
        int remaining = _bytes.Length - _position, padding = (-(6 + _position)) & 7;
        if (remaining != 0 && remaining != padding || _bytes.AsSpan(_position).ContainsAnyExcept((byte)0))
            throw new ArgumentException("Gói yêu cầu có dữ liệu thừa hoặc padding không hợp lệ.");
    }
}
public sealed record ProfileCommand(long ExpectedRevision, string OperationId, ushort MessageId, string Payload);
public sealed record NativeNotification(ushort MessageId, string Payload);
