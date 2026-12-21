using System.Buffers.Binary;
using static Reader.Packages.ReadpackArchive;

namespace Reader.Packages;

internal static class PcmWave
{
    internal static long DurationMilliseconds(ReadOnlySpan<byte> riff)
    {
        Require(riff.Length >= 12 && riff[..4].SequenceEqual("RIFF"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(riff[4..]) == riff.Length - 8 &&
            riff[8..12].SequenceEqual("WAVE"u8), "Invalid WAV header.");
        var bytesPerSecond = 0;
        var frameSize = 0;
        var dataSize = 0;
        var offset = 12;
        while (offset < riff.Length)
        {
            Require(riff.Length - offset >= 8, "Truncated WAV chunk.");
            var id = riff.Slice(offset, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(riff[(offset + 4)..]);
            offset += 8;
            var paddedSize = size + (long)(size % 2);
            Require(paddedSize <= riff.Length - offset, "WAV chunk exceeds file length.");
            var chunk = riff.Slice(offset, (int)size);
            if (id.SequenceEqual("fmt "u8))
            {
                Require(bytesPerSecond == 0 && chunk.Length >= 16 &&
                    BinaryPrimitives.ReadUInt16LittleEndian(chunk) == 1, "Expected one PCM WAV format chunk.");
                var channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
                var byteRate = BinaryPrimitives.ReadUInt32LittleEndian(chunk[8..]);
                frameSize = BinaryPrimitives.ReadUInt16LittleEndian(chunk[12..]);
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
                Require(channels is 1 or 2 && sampleRate is >= 8000 and <= 192000 &&
                    bits is 8 or 16 or 24 or 32 && frameSize == channels * (bits / 8) &&
                    byteRate == (long)sampleRate * frameSize, "Invalid PCM WAV sample format.");
                bytesPerSecond = (int)byteRate;
            }
            else if (id.SequenceEqual("data"u8))
            {
                Require(frameSize > 0 && dataSize == 0 && size > 0 && size % frameSize == 0,
                    "Invalid PCM WAV data chunk.");
                dataSize = (int)size;
            }
            offset += (int)paddedSize;
        }
        Require(dataSize > 0, "WAV has no PCM samples.");
        return (long)dataSize * 1000 / bytesPerSecond;
    }
}
