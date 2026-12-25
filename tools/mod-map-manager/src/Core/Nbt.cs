using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace ModMapManager.Core;

/// <summary>Reads just enough of Minecraft's level.dat (gzipped NBT) to describe a world. Never writes.</summary>
public static class Nbt
{
    public static Dictionary<string, object?> ReadLevelDat(string path)
    {
        using var file = File.OpenRead(path);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        for (int n; (n = gz.Read(buf)) > 0;)
        {
            ms.Write(buf, 0, n);
            if (ms.Length > 64 << 20) throw new InvalidDataException("level.dat is unreasonably large");
        }
        var r = new Reader(ms.ToArray());
        if (r.U8() != 10) throw new InvalidDataException("level.dat does not start with a compound");
        r.Str();
        return (Dictionary<string, object?>)r.Value(10, 0)!;
    }

    sealed class Reader(byte[] data)
    {
        int _p;
        ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || n > data.Length - _p) throw new InvalidDataException("level.dat ends too early");
            var s = data.AsSpan(_p, n);
            _p += n;
            return s;
        }
        public byte U8() => Take(1)[0];
        int I32() => BinaryPrimitives.ReadInt32BigEndian(Take(4));
        public string Str() => Encoding.UTF8.GetString(Take(BinaryPrimitives.ReadUInt16BigEndian(Take(2))));

        public object? Value(int type, int depth)
        {
            if (depth > 512) throw new InvalidDataException("level.dat is nested too deeply");
            switch (type)
            {
                case 1: return (long)(sbyte)U8();
                case 2: return (long)BinaryPrimitives.ReadInt16BigEndian(Take(2));
                case 3: return (long)I32();
                case 4: return BinaryPrimitives.ReadInt64BigEndian(Take(8));
                case 5: return (double)BinaryPrimitives.ReadSingleBigEndian(Take(4));
                case 6: return BinaryPrimitives.ReadDoubleBigEndian(Take(8));
                case 7: Take(I32()); return null;
                case 8: return Str();
                case 9:
                    int t = U8(), n = I32();
                    if (n > data.Length) throw new InvalidDataException("level.dat has an impossible list");
                    var list = new List<object?>();
                    for (var i = 0; i < n; i++) list.Add(Value(t, depth + 1));
                    return list;
                case 10:
                    var map = new Dictionary<string, object?>();
                    for (int k; (k = U8()) != 0;) { var name = Str(); map[name] = Value(k, depth + 1); }
                    return map;
                case 11: Take(checked(I32() * 4)); return null;
                case 12: Take(checked(I32() * 8)); return null;
                default: throw new InvalidDataException($"level.dat has an unknown tag type {type}");
            }
        }
    }
}
