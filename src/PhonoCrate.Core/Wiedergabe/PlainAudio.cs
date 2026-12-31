using System.Buffers.Binary;

namespace PhonoCrate.Core;

/// <summary>Sieht am Anfang einer Datei nach, ob sie eines der wenigen Formate enthält, die PhonoCrate selbst liest. Alles andere geht über ffmpeg, egal welche Endung die Datei trägt.</summary>
public static class PlainAudio
{
    public delegate int Reader(long position, Span<byte> target);

    /// <summary>FLAC, MP3, Ogg sowie unkomprimierte WAV- und AIFF-Dateien.</summary>
    public static bool Is(long length, Reader read)
    {
        Span<byte> head = stackalloc byte[12];
        for (long at = 0; ;)
        {
            var n = read(at, head);
            if (n < 12) return false;
            // Vor der Musik dürfen Angaben im ID3-Format stehen.
            if (head[..3].SequenceEqual("ID3"u8) && at < length)
            {
                at += 10 + ((head[6] & 0x7F) << 21 | (head[7] & 0x7F) << 14 | (head[8] & 0x7F) << 7 | head[9] & 0x7F);
                continue;
            }
            if (head[..4].SequenceEqual("fLaC"u8) || head[..4].SequenceEqual("OggS"u8)) return true;
            if (head[0] == 0xFF && (head[1] & 0xE0) == 0xE0) return true;
            if (head[..4].SequenceEqual("RIFF"u8) && head[8..].SequenceEqual("WAVE"u8)) return Chunks(length, at + 12, read, "fmt "u8, false);
            if (head[..4].SequenceEqual("FORM"u8) && (head[8..].SequenceEqual("AIFF"u8) || head[8..].SequenceEqual("AIFC"u8))) return Chunks(length, at + 12, read, "COMM"u8, true);
            return false;
        }
    }

    public static bool Is(string path)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Is(f.Length, (at, target) => { f.Position = at; return f.ReadAtLeast(target, target.Length, false); });
    }

    /// <summary>Jeder Abschnitt, der das Format beschreibt, muss unkomprimierte Werte nennen, und mindestens einer muss da sein.</summary>
    private static bool Chunks(long length, long at, Reader read, ReadOnlySpan<byte> wanted, bool aiff)
    {
        Span<byte> chunk = stackalloc byte[8], body = stackalloc byte[26];
        var found = false;
        for (var n = 0; n < 1000 && at + 8 <= length && read(at, chunk) == 8; n++)
        {
            long size = aiff ? BinaryPrimitives.ReadUInt32BigEndian(chunk[4..]) : BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            if (chunk[..4].SequenceEqual(wanted))
            {
                var got = body[..read(at + 8, body[..(int)Math.Min(size, body.Length)])];
                if (!(aiff ? PlainAiff(got) : PlainWave(got))) return false;
                found = true;
            }
            at += 8 + size + (size & 1);
        }
        return found;
    }

    private static bool PlainWave(ReadOnlySpan<byte> format)
    {
        if (format.Length < 16) return false;
        var tag = BinaryPrimitives.ReadUInt16LittleEndian(format);
        if (tag == 0xFFFE) { if (format.Length < 26) return false; tag = BinaryPrimitives.ReadUInt16LittleEndian(format[24..]); }
        return tag is 1 or 3;
    }

    private static bool PlainAiff(ReadOnlySpan<byte> format) => format.Length >= 18 && (format.Length < 22
        || System.Text.Encoding.ASCII.GetString(format[18..22]) is "NONE" or "none" or "twos" or "sowt" or "raw " or "in24" or "in32" or "fl32" or "FL32" or "fl64" or "FL64");
}
