using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Pure-C# GIF89a animated image encoder with 256-color palette quantization,
/// Netscape 2.0 infinite loop extension, and LZW compression.
/// </summary>
public sealed class AnimatedGifEncoder
{
    private const int PaletteSize = 256;
    private const int ColorCubeLevels = 6;
    private const int ColorCubeCount = ColorCubeLevels * ColorCubeLevels * ColorCubeLevels;
    private const int GrayscaleSlots = 39;
    private const byte TransparentColorIndex = 255;
    private const byte AlphaTransparencyThreshold = 128;
    private const int MinimumLzwCodeSize = 8;
    private const int ClearCode = 256;
    private const int EndOfInformationCode = 257;
    private const int MaxLzwCode = 4095;
    private const int MaxSubBlockBytes = 255;

    private static readonly byte[] Gif89aHeader = { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a' };
    private static readonly byte[] NetscapeExtensionHeader =
    {
        0x21, 0xFF, 0x0B,
        (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E',
        (byte)'2', (byte)'.', (byte)'0',
        0x03, 0x01, 0x00, 0x00, 0x00
    };

    public void EncodeToFile(string outputPath, IReadOnlyList<SKBitmap> frames, int fps, bool loopForever = true)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputPath));
        }

        string? parentDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        using FileStream stream = File.Create(outputPath);
        Encode(stream, frames, fps, loopForever);
    }

    public void Encode(Stream output, IReadOnlyList<SKBitmap> frames, int fps, bool loopForever = true)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(frames);

        if (frames.Count == 0)
        {
            throw new ArgumentException("At least one frame is required to encode an animated GIF.", nameof(frames));
        }

        if (fps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fps), "FPS must be positive.");
        }

        int width = frames[0].Width;
        int height = frames[0].Height;
        if ((width <= 0) || (height <= 0))
        {
            throw new ArgumentException("Frame dimensions must be positive.", nameof(frames));
        }

        ushort delayCentiseconds = (ushort)Math.Clamp((int)Math.Round(100.0 / fps), 2, ushort.MaxValue);
        byte[] globalColorTable = BuildDefaultColorTable();

        output.Write(Gif89aHeader, 0, Gif89aHeader.Length);
        WriteLogicalScreenDescriptor(output, (ushort)width, (ushort)height);
        output.Write(globalColorTable, 0, globalColorTable.Length);

        if (loopForever)
        {
            output.Write(NetscapeExtensionHeader, 0, NetscapeExtensionHeader.Length);
        }

        foreach (SKBitmap frame in frames)
        {
            if ((frame.Width != width) || (frame.Height != height))
            {
                throw new ArgumentException("All GIF frames must share the same dimensions.", nameof(frames));
            }

            byte[] indexedPixels = QuantizeFrame(frame, out bool hasTransparency);
            WriteGraphicControlExtension(output, delayCentiseconds, hasTransparency);
            WriteImageDescriptor(output, (ushort)width, (ushort)height);
            WriteLzwImageData(output, indexedPixels);
        }

        output.WriteByte(0x3B);
        output.Flush();
    }

    private static void WriteLogicalScreenDescriptor(Stream output, ushort width, ushort height)
    {
        WriteUInt16LittleEndian(output, width);
        WriteUInt16LittleEndian(output, height);
        output.WriteByte(0xF7); // Global Color Table flag=1, color res=7 (8-bit), sort=0, size=7 (256 entries).
        output.WriteByte(0x00); // Background color index.
        output.WriteByte(0x00); // Default pixel aspect ratio.
    }

    private static void WriteGraphicControlExtension(Stream output, ushort delayCentiseconds, bool hasTransparency)
    {
        byte packedFields = hasTransparency ? (byte)0x09 : (byte)0x04;
        output.WriteByte(0x21); // Extension introducer.
        output.WriteByte(0xF9); // Graphic control label.
        output.WriteByte(0x04); // Block size.
        output.WriteByte(packedFields);
        WriteUInt16LittleEndian(output, delayCentiseconds);
        output.WriteByte(hasTransparency ? TransparentColorIndex : (byte)0x00);
        output.WriteByte(0x00); // Block terminator.
    }

    private static void WriteImageDescriptor(Stream output, ushort width, ushort height)
    {
        output.WriteByte(0x2C); // Image separator.
        WriteUInt16LittleEndian(output, 0);
        WriteUInt16LittleEndian(output, 0);
        WriteUInt16LittleEndian(output, width);
        WriteUInt16LittleEndian(output, height);
        output.WriteByte(0x00); // No local color table, non-interlaced.
    }

    private static byte[] BuildDefaultColorTable()
    {
        var table = new byte[PaletteSize * 3];
        int index = 0;

        for (int r = 0; r < ColorCubeLevels; r++)
        {
            for (int g = 0; g < ColorCubeLevels; g++)
            {
                for (int b = 0; b < ColorCubeLevels; b++)
                {
                    int offset = index * 3;
                    table[offset] = (byte)(r * 51);
                    table[offset + 1] = (byte)(g * 51);
                    table[offset + 2] = (byte)(b * 51);
                    index++;
                }
            }
        }

        for (int i = 0; i < GrayscaleSlots; i++)
        {
            byte gray = (byte)Math.Round((i + 1) * (255.0 / (GrayscaleSlots + 1)));
            int offset = (ColorCubeCount + i) * 3;
            table[offset] = gray;
            table[offset + 1] = gray;
            table[offset + 2] = gray;
        }

        return table;
    }

    private static byte[] QuantizeFrame(SKBitmap bitmap, out bool hasTransparency)
    {
        SKColor[] pixels = bitmap.Pixels;
        var indices = new byte[pixels.Length];
        hasTransparency = false;

        for (int i = 0; i < pixels.Length; i++)
        {
            SKColor c = pixels[i];
            if (c.Alpha < AlphaTransparencyThreshold)
            {
                indices[i] = TransparentColorIndex;
                hasTransparency = true;
                continue;
            }

            if ((Math.Abs(c.Red - c.Green) <= 6) && (Math.Abs(c.Green - c.Blue) <= 6))
            {
                int lum = (c.Red + c.Green + c.Blue) / 3;
                if ((lum > 6) && (lum < 249))
                {
                    int graySlot = Math.Clamp((int)Math.Round((lum / 255.0) * (GrayscaleSlots + 1)) - 1, 0, GrayscaleSlots - 1);
                    indices[i] = (byte)(ColorCubeCount + graySlot);
                    continue;
                }
            }

            int rBucket = (c.Red * (ColorCubeLevels - 1) + 127) / 255;
            int gBucket = (c.Green * (ColorCubeLevels - 1) + 127) / 255;
            int bBucket = (c.Blue * (ColorCubeLevels - 1) + 127) / 255;
            indices[i] = (byte)((rBucket * ColorCubeLevels * ColorCubeLevels) + (gBucket * ColorCubeLevels) + bBucket);
        }

        return indices;
    }

    private static void WriteLzwImageData(Stream output, byte[] indices)
    {
        output.WriteByte(MinimumLzwCodeSize);

        var encoder = new LzwBitWriter(output);
        var dictionary = new Dictionary<int, int>(4096);
        ResetDictionary(dictionary, out int nextCode, out int codeSize);

        encoder.WriteBits(ClearCode, codeSize);

        if (indices.Length > 0)
        {
            int prefix = indices[0];
            for (int i = 1; i < indices.Length; i++)
            {
                byte suffix = indices[i];
                int key = (prefix << 8) | suffix;
                if (dictionary.TryGetValue(key, out int combinedCode))
                {
                    prefix = combinedCode;
                    continue;
                }

                encoder.WriteBits(prefix, codeSize);

                if (nextCode <= MaxLzwCode)
                {
                    dictionary[key] = nextCode;
                    if ((nextCode == (1 << codeSize)) && (codeSize < 12))
                    {
                        codeSize++;
                    }

                    nextCode++;
                }
                else
                {
                    encoder.WriteBits(ClearCode, codeSize);
                    ResetDictionary(dictionary, out nextCode, out codeSize);
                }

                prefix = suffix;
            }

            encoder.WriteBits(prefix, codeSize);
        }

        encoder.WriteBits(EndOfInformationCode, codeSize);
        encoder.Flush();
        output.WriteByte(0x00); // Block terminator.
    }

    private static void ResetDictionary(Dictionary<int, int> dictionary, out int nextCode, out int codeSize)
    {
        dictionary.Clear();
        nextCode = EndOfInformationCode + 1;
        codeSize = MinimumLzwCodeSize + 1;
    }

    private static void WriteUInt16LittleEndian(Stream output, ushort value)
    {
        output.WriteByte((byte)(value & 0xFF));
        output.WriteByte((byte)((value >> 8) & 0xFF));
    }

    private sealed class LzwBitWriter
    {
        private readonly Stream _output;
        private readonly byte[] _subBlock = new byte[MaxSubBlockBytes];
        private int _subBlockLength;
        private int _bitBuffer;
        private int _bitCount;

        public LzwBitWriter(Stream output)
        {
            _output = output;
        }

        public void WriteBits(int code, int bitLength)
        {
            _bitBuffer |= code << _bitCount;
            _bitCount += bitLength;

            while (_bitCount >= 8)
            {
                AppendByte((byte)(_bitBuffer & 0xFF));
                _bitBuffer >>= 8;
                _bitCount -= 8;
            }
        }

        public void Flush()
        {
            if (_bitCount > 0)
            {
                AppendByte((byte)(_bitBuffer & 0xFF));
                _bitBuffer = 0;
                _bitCount = 0;
            }

            FlushSubBlock();
        }

        private void AppendByte(byte value)
        {
            _subBlock[_subBlockLength++] = value;
            if (_subBlockLength == MaxSubBlockBytes)
            {
                FlushSubBlock();
            }
        }

        private void FlushSubBlock()
        {
            if (_subBlockLength == 0)
            {
                return;
            }

            _output.WriteByte((byte)_subBlockLength);
            _output.Write(_subBlock, 0, _subBlockLength);
            _subBlockLength = 0;
        }
    }
}
