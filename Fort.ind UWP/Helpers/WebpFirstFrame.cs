using System;

namespace Fort.ind_UWP
{
    internal static class WebpFirstFrame
    {
        private const int FileHeaderSize = 12;

        private const int ChunkHeaderSize = 8;

        private const int CanvasChunkSize = 10;

        private const int FrameHeaderSize = 16;

        private const int AnimationFlag = 0x02;

        private const byte AlphaFlag = 0x10;

        public static byte[] Extract(byte[] webp)
        {
            if (webp == null || !IsAnimated(webp)) return webp;

            int frameStart;
            int frameLength;
            if (!TryFindChunk(webp, FileHeaderSize, webp.Length, "ANMF", out frameStart, out frameLength) || frameLength < FrameHeaderSize) return webp;

            var frameEnd = frameStart + frameLength;
            var imageStart = frameStart + FrameHeaderSize;

            int start;
            int length;
            if (TryFindChunk(webp, imageStart, frameEnd, "VP8L", out start, out length))
            {
                var lossless = NewFile(PaddedChunkSize(length));
                WriteChunk(lossless, FileHeaderSize, "VP8L", webp, start, length);
                return lossless;
            }

            if (!TryFindChunk(webp, imageStart, frameEnd, "VP8 ", out start, out length)) return webp;

            int alphaStart;
            int alphaLength;
            if (!TryFindChunk(webp, imageStart, frameEnd, "ALPH", out alphaStart, out alphaLength))
            {
                var opaque = NewFile(PaddedChunkSize(length));
                WriteChunk(opaque, FileHeaderSize, "VP8 ", webp, start, length);
                return opaque;
            }

            var canvas = new byte[CanvasChunkSize];
            canvas[0] = AlphaFlag;
            Buffer.BlockCopy(webp, frameStart + 6, canvas, 4, 6);

            var transparent = NewFile(PaddedChunkSize(CanvasChunkSize) + PaddedChunkSize(alphaLength) + PaddedChunkSize(length));
            var position = WriteChunk(transparent, FileHeaderSize, "VP8X", canvas, 0, CanvasChunkSize);
            position = WriteChunk(transparent, position, "ALPH", webp, alphaStart, alphaLength);
            WriteChunk(transparent, position, "VP8 ", webp, start, length);
            return transparent;
        }

        private static bool IsAnimated(byte[] webp)
        {
            return webp.Length >= FileHeaderSize + ChunkHeaderSize + CanvasChunkSize
                   && HasName(webp, 0, "RIFF")
                   && HasName(webp, 8, "WEBP")
                   && HasName(webp, FileHeaderSize, "VP8X")
                   && (webp[FileHeaderSize + ChunkHeaderSize] & AnimationFlag) != 0;
        }

        private static bool TryFindChunk(byte[] source, int position, int end, string name, out int start, out int length)
        {
            while (end - position >= ChunkHeaderSize)
            {
                var size = ReadUInt32(source, position + 4);
                start = position + ChunkHeaderSize;
                if (size > end - start) break;

                length = (int)size;
                if (HasName(source, position, name)) return true;

                var next = (long)start + length + (length & 1);
                if (next > end) break;
                position = (int)next;
            }

            start = 0;
            length = 0;
            return false;
        }

        private static bool HasName(byte[] source, int position, string name)
        {
            for (var i = 0; i < name.Length; i++)
            {
                if (source[position + i] != name[i]) return false;
            }

            return true;
        }

        private static long ReadUInt32(byte[] source, int position)
        {
            return source[position]
                   | ((long)source[position + 1] << 8)
                   | ((long)source[position + 2] << 16)
                   | ((long)source[position + 3] << 24);
        }

        private static int PaddedChunkSize(int length)
        {
            return ChunkHeaderSize + length + (length & 1);
        }

        private static byte[] NewFile(int chunkBytes)
        {
            var file = new byte[FileHeaderSize + chunkBytes];
            WriteName(file, 0, "RIFF");
            WriteUInt32(file, 4, file.Length - ChunkHeaderSize);
            WriteName(file, 8, "WEBP");
            return file;
        }

        private static int WriteChunk(byte[] target, int position, string name, byte[] source, int start, int length)
        {
            WriteName(target, position, name);
            WriteUInt32(target, position + 4, length);
            Buffer.BlockCopy(source, start, target, position + ChunkHeaderSize, length);
            return position + PaddedChunkSize(length);
        }

        private static void WriteName(byte[] target, int position, string name)
        {
            for (var i = 0; i < name.Length; i++)
            {
                target[position + i] = (byte)name[i];
            }
        }

        private static void WriteUInt32(byte[] target, int position, int value)
        {
            target[position] = (byte)value;
            target[position + 1] = (byte)(value >> 8);
            target[position + 2] = (byte)(value >> 16);
            target[position + 3] = (byte)(value >> 24);
        }
    }
}
