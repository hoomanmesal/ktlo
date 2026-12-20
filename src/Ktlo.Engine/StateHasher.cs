using System.Text;

namespace Ktlo.Engine;

/// <summary>FNV-1a 64 over little-endian bytes. Strings are UTF-8 followed by a zero byte.</summary>
public struct StateHasher
{
    private const ulong OffsetBasis = 0xCBF29CE484222325UL;
    private const ulong Prime = 0x100000001B3UL;

    // Stored XOR the offset basis, so default(StateHasher) starts at the right value.
    private ulong _stored;

    public readonly ulong Value => _stored ^ OffsetBasis;

    internal void AddByte(byte b)
    {
        ulong h = Value;
        h ^= b;
        h *= Prime;
        _stored = h ^ OffsetBasis;
    }

    public void Add(int v) => AddLittleEndian((uint)v, 4);
    public void Add(long v) => AddLittleEndian((ulong)v, 8);
    public void Add(ulong v) => AddLittleEndian(v, 8);
    public void Add(bool v) => AddByte(v ? (byte)1 : (byte)0);

    public void Add(string v)
    {
        foreach (var b in Encoding.UTF8.GetBytes(v)) AddByte(b);
        AddByte(0);
    }

    private void AddLittleEndian(ulong v, int count)
    {
        for (int i = 0; i < count; i++) AddByte((byte)(v >> (8 * i)));
    }
}
