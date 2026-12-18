using System;
using System.Text;

namespace Fort.ind_UWP
{
    public sealed class QrCode
    {
        public const int QuietZone = 4;

        public const int MaximumVersion = 20;

        private const int LowCorrectionFormat = 1;

        private const int MaskCount = 8;

        private const int BytesPerPixel = 4;

        private static readonly int[] s_correctionBytesPerBlock =
        {
            0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28
        };

        private static readonly int[] s_blockCounts =
        {
            0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8
        };

        private readonly bool[,] _dark;

        private readonly bool[,] _reserved;

        private QrCode(int version)
        {
            Version = version;
            Size = version * 4 + 17;
            _dark = new bool[Size, Size];
            _reserved = new bool[Size, Size];
        }

        public int Version { get; }

        public int Size { get; }

        public int SizeWithQuietZone
        {
            get { return Size + QuietZone * 2; }
        }

        public bool IsDark(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Size && y < Size && _dark[y, x];
        }

        public static QrCode Encode(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text ?? "");
            var version = SmallestVersionFor(bytes.Length);
            if (version == 0) throw new ArgumentException("The text does not fit in a QR code", nameof(text));

            var code = new QrCode(version);
            code.DrawFixedPatterns();
            code.DrawCodewords(AddCorrection(BuildData(bytes, version), version));
            code.ApplyBestMask();
            return code;
        }

        public byte[] ToPixels(int pixelsPerModule)
        {
            if (pixelsPerModule < 1) throw new ArgumentOutOfRangeException(nameof(pixelsPerModule));

            var width = SizeWithQuietZone * pixelsPerModule;
            var pixels = new byte[width * width * BytesPerPixel];
            for (var y = 0; y < width; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var shade = IsDark(x / pixelsPerModule - QuietZone, y / pixelsPerModule - QuietZone) ? (byte)0 : byte.MaxValue;
                    var offset = (y * width + x) * BytesPerPixel;
                    pixels[offset] = shade;
                    pixels[offset + 1] = shade;
                    pixels[offset + 2] = shade;
                    pixels[offset + 3] = byte.MaxValue;
                }
            }

            return pixels;
        }

        private static int SmallestVersionFor(int byteCount)
        {
            for (var version = 1; version <= MaximumVersion; version++)
            {
                if (4 + LengthBits(version) + byteCount * 8 <= DataCapacity(version) * 8) return version;
            }

            return 0;
        }

        private static int LengthBits(int version)
        {
            return version < 10 ? 8 : 16;
        }

        private static int DataCapacity(int version)
        {
            return RawModules(version) / 8 - s_correctionBytesPerBlock[version] * s_blockCounts[version];
        }

        private static int RawModules(int version)
        {
            var modules = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                var alignments = version / 7 + 2;
                modules -= (25 * alignments - 10) * alignments - 55;
                if (version >= 7) modules -= 36;
            }

            return modules;
        }

        private static byte[] BuildData(byte[] bytes, int version)
        {
            var data = new byte[DataCapacity(version)];
            var position = 0;

            WriteBits(data, ref position, 4, 4);
            WriteBits(data, ref position, bytes.Length, LengthBits(version));
            foreach (var value in bytes)
            {
                WriteBits(data, ref position, value, 8);
            }

            var used = Math.Min(data.Length * 8, position + 4);
            for (int index = (used + 7) / 8, filler = 0; index < data.Length; index++, filler++)
            {
                data[index] = filler % 2 == 0 ? (byte)0xEC : (byte)0x11;
            }

            return data;
        }

        private static void WriteBits(byte[] data, ref int position, int value, int count)
        {
            for (var bit = count - 1; bit >= 0; bit--, position++)
            {
                if (IsBitSet(value, bit)) data[position / 8] |= (byte)(0x80 >> (position % 8));
            }
        }

        private static byte[] AddCorrection(byte[] data, int version)
        {
            var blockCount = s_blockCounts[version];
            var correctionLength = s_correctionBytesPerBlock[version];
            var total = RawModules(version) / 8;
            var shortBlocks = blockCount - total % blockCount;
            var shortDataLength = total / blockCount - correctionLength;
            var divisor = CorrectionDivisor(correctionLength);

            var result = new byte[total];
            var start = 0;
            for (var block = 0; block < blockCount; block++)
            {
                var length = shortDataLength + (block < shortBlocks ? 0 : 1);
                for (var index = 0; index < length; index++)
                {
                    var target = index < shortDataLength
                                 ? index * blockCount + block
                                 : shortDataLength * blockCount + block - shortBlocks;
                    result[target] = data[start + index];
                }

                var correction = CorrectionFor(data, start, length, divisor);
                for (var index = 0; index < correctionLength; index++)
                {
                    result[data.Length + index * blockCount + block] = correction[index];
                }

                start += length;
            }

            return result;
        }

        private static byte[] CorrectionDivisor(int degree)
        {
            var divisor = new byte[degree];
            divisor[degree - 1] = 1;
            byte root = 1;
            for (var step = 0; step < degree; step++)
            {
                for (var index = 0; index < degree; index++)
                {
                    divisor[index] = Multiply(divisor[index], root);
                    if (index + 1 < degree) divisor[index] ^= divisor[index + 1];
                }

                root = Multiply(root, 2);
            }

            return divisor;
        }

        private static byte[] CorrectionFor(byte[] data, int start, int length, byte[] divisor)
        {
            var remainder = new byte[divisor.Length];
            for (var position = start; position < start + length; position++)
            {
                var factor = (byte)(data[position] ^ remainder[0]);
                Array.Copy(remainder, 1, remainder, 0, remainder.Length - 1);
                remainder[remainder.Length - 1] = 0;
                for (var index = 0; index < remainder.Length; index++)
                {
                    remainder[index] ^= Multiply(divisor[index], factor);
                }
            }

            return remainder;
        }

        private static byte Multiply(byte left, byte right)
        {
            var product = 0;
            for (var bit = 7; bit >= 0; bit--)
            {
                product = (product << 1) ^ ((product >> 7) * 0x11D);
                if (IsBitSet(right, bit)) product ^= left;
            }

            return (byte)product;
        }

        private static bool IsBitSet(int value, int bit)
        {
            return ((value >> bit) & 1) != 0;
        }

        private void DrawFixedPatterns()
        {
            for (var index = 0; index < Size; index++)
            {
                Reserve(6, index, index % 2 == 0);
                Reserve(index, 6, index % 2 == 0);
            }

            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);
            DrawAlignments();
            DrawFormat(0);
            DrawVersion();
        }

        private void DrawFinder(int centerX, int centerY)
        {
            for (var offsetY = -4; offsetY <= 4; offsetY++)
            {
                for (var offsetX = -4; offsetX <= 4; offsetX++)
                {
                    var x = centerX + offsetX;
                    var y = centerY + offsetY;
                    if (x < 0 || y < 0 || x >= Size || y >= Size) continue;

                    var ring = Math.Max(Math.Abs(offsetX), Math.Abs(offsetY));
                    Reserve(x, y, ring != 2 && ring != 4);
                }
            }
        }

        private void DrawAlignments()
        {
            var positions = AlignmentPositions();
            var last = positions.Length - 1;
            for (var row = 0; row <= last; row++)
            {
                for (var column = 0; column <= last; column++)
                {
                    var isFinderCorner = (row == 0 && column == 0) || (row == 0 && column == last) || (row == last && column == 0);
                    if (!isFinderCorner) DrawAlignment(positions[column], positions[row]);
                }
            }
        }

        private void DrawAlignment(int centerX, int centerY)
        {
            for (var offsetY = -2; offsetY <= 2; offsetY++)
            {
                for (var offsetX = -2; offsetX <= 2; offsetX++)
                {
                    Reserve(centerX + offsetX, centerY + offsetY, Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != 1);
                }
            }
        }

        private int[] AlignmentPositions()
        {
            if (Version == 1) return new int[0];

            var count = Version / 7 + 2;
            var step = (Version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
            var positions = new int[count];
            positions[0] = 6;
            for (int index = count - 1, position = Size - 7; index >= 1; index--, position -= step)
            {
                positions[index] = position;
            }

            return positions;
        }

        private void DrawFormat(int mask)
        {
            var data = LowCorrectionFormat << 3 | mask;
            var remainder = data;
            for (var step = 0; step < 10; step++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
            }

            var bits = (data << 10 | remainder) ^ 0x5412;

            for (var bit = 0; bit <= 5; bit++) Reserve(8, bit, IsBitSet(bits, bit));
            Reserve(8, 7, IsBitSet(bits, 6));
            Reserve(8, 8, IsBitSet(bits, 7));
            Reserve(7, 8, IsBitSet(bits, 8));
            for (var bit = 9; bit < 15; bit++) Reserve(14 - bit, 8, IsBitSet(bits, bit));

            for (var bit = 0; bit < 8; bit++) Reserve(Size - 1 - bit, 8, IsBitSet(bits, bit));
            for (var bit = 8; bit < 15; bit++) Reserve(8, Size - 15 + bit, IsBitSet(bits, bit));
            Reserve(8, Size - 8, true);
        }

        private void DrawVersion()
        {
            if (Version < 7) return;

            var remainder = Version;
            for (var step = 0; step < 12; step++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
            }

            var bits = Version << 12 | remainder;
            for (var bit = 0; bit < 18; bit++)
            {
                var far = Size - 11 + bit % 3;
                var near = bit / 3;
                Reserve(far, near, IsBitSet(bits, bit));
                Reserve(near, far, IsBitSet(bits, bit));
            }
        }

        private void Reserve(int x, int y, bool dark)
        {
            _dark[y, x] = dark;
            _reserved[y, x] = true;
        }

        private void DrawCodewords(byte[] codewords)
        {
            var position = 0;
            for (var right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;

                var upward = ((right + 1) & 2) == 0;
                for (var step = 0; step < Size; step++)
                {
                    var y = upward ? Size - 1 - step : step;
                    for (var x = right; x > right - 2; x--)
                    {
                        if (_reserved[y, x] || position >= codewords.Length * 8) continue;

                        _dark[y, x] = IsBitSet(codewords[position / 8], 7 - position % 8);
                        position++;
                    }
                }
            }
        }

        private void ApplyBestMask()
        {
            var best = 0;
            var lowest = int.MaxValue;
            for (var mask = 0; mask < MaskCount; mask++)
            {
                ApplyMask(mask);
                DrawFormat(mask);
                var penalty = Penalty();
                if (penalty < lowest)
                {
                    best = mask;
                    lowest = penalty;
                }

                ApplyMask(mask);
            }

            ApplyMask(best);
            DrawFormat(best);
        }

        private void ApplyMask(int mask)
        {
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    if (!_reserved[y, x] && IsMasked(mask, x, y)) _dark[y, x] = !_dark[y, x];
                }
            }
        }

        private static bool IsMasked(int mask, int x, int y)
        {
            switch (mask)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
        }

        private int Penalty()
        {
            var penalty = 0;
            var dark = 0;
            for (var line = 0; line < Size; line++)
            {
                penalty += LinePenalty(line, false) + LinePenalty(line, true);
                for (var x = 0; x < Size; x++)
                {
                    if (_dark[line, x]) dark++;
                    if (line > 0 && x > 0 && IsSolidSquare(x, line)) penalty += 3;
                }
            }

            var total = Size * Size;
            return penalty + (Math.Abs(dark * 20 - total * 10) + total - 1) / total * 10 - 10;
        }

        private bool IsSolidSquare(int x, int y)
        {
            var dark = _dark[y, x];
            return _dark[y, x - 1] == dark && _dark[y - 1, x] == dark && _dark[y - 1, x - 1] == dark;
        }

        private int LinePenalty(int line, bool vertical)
        {
            var penalty = 0;
            var run = 0;
            var previous = false;
            var window = 0;
            for (var index = 0; index < Size; index++)
            {
                var dark = vertical ? _dark[index, line] : _dark[line, index];
                run = index > 0 && dark == previous ? run + 1 : 1;
                previous = dark;

                if (run == 5) penalty += 3;
                else if (run > 5) penalty++;

                window = (window << 1 | (dark ? 1 : 0)) & 0x7FF;
                if (index >= 10 && (window == 0x5D0 || window == 0x05D)) penalty += 40;
            }

            return penalty;
        }
    }
}
