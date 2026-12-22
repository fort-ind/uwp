using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class WebpFirstFrameTests
    {
        private const string TransparentRedThenBlue = "UklGRugAAABXRUJQVlA4WAoAAAASAAAAFwAADwAAQU5JTQYAAAD/////AQBBTk1GZgAAAAAAAAAAABcAAA8AAJABAAJBTFBICgAAAAEH0L+ICERE/wNWUDggPAAAADADAJ0BKhgAEAA+bSyRRaQioZgEAEAGxKALsugH4AAIRQAA/vCwN/+QXLC65Gv/yA/5Af8gP/4+C7MAAEFOTUZOAAAAAAAAAAAAFwAADwAAkAEAAFZQOCA2AAAAdAIAnQEqGAAQAD5tLJFFgwCAAADYlADsAAIGwAD++R3b//5Af/5Af/5Af/yA//4hd7IDAAAA";

        private const string LosslessRedThenBlue = "UklGRoQAAABXRUJQVlA4WAoAAAACAAAAFwAADwAAQU5JTQYAAAD/////AQBBTk1GKAAAAAAAAAAAABcAAA8AAJABAAJWUDhMDwAAAC8XwAMABxD9j/4HIqL/AQBBTk1GKAAAAAAAAAAAABcAAA8AAJABAABWUDhMDwAAAC8XwAMABxDR//4HIqL/AQA=";

        private static Image<Rgba32> Decode(byte[] webp)
        {
            return Image.Load<Rgba32>(Configuration.Default, webp, new WebpDecoder { IgnoreMetadata = true });
        }

        [TestMethod]
        [DataRow(TransparentRedThenBlue)]
        [DataRow(LosslessRedThenBlue)]
        public void TheDecoderStillRefusesAnimatedPictures(string picture)
        {
            Assert.ThrowsExactly<NotSupportedException>(() => Decode(Convert.FromBase64String(picture)));
        }

        [TestMethod]
        [DataRow(TransparentRedThenBlue, 128)]
        [DataRow(LosslessRedThenBlue, 255)]
        public void TheFirstFrameDecodes(string picture, int alpha)
        {
            using var image = Decode(WebpFirstFrame.Extract(Convert.FromBase64String(picture)));

            Assert.AreEqual(24, image.Width);
            Assert.AreEqual(16, image.Height);
            var pixel = image[12, 8];
            Assert.IsGreaterThan(200, (int)pixel.R);
            Assert.IsLessThan(60, (int)pixel.B);
            Assert.AreEqual(alpha, pixel.A, 3);
        }

        [TestMethod]
        [DataRow(TransparentRedThenBlue)]
        [DataRow(LosslessRedThenBlue)]
        public void AStillPictureIsLeftAlone(string picture)
        {
            var still = WebpFirstFrame.Extract(Convert.FromBase64String(picture));

            Assert.AreSame(still, WebpFirstFrame.Extract(still));
        }

        [TestMethod]
        [DataRow(TransparentRedThenBlue)]
        [DataRow(LosslessRedThenBlue)]
        public void ACutOffPictureNeverThrows(string picture)
        {
            var whole = Convert.FromBase64String(picture);
            for (var length = 0; length < whole.Length; length++)
            {
                Assert.IsNotNull(WebpFirstFrame.Extract(whole.AsSpan(0, length).ToArray()));
            }
        }

        [TestMethod]
        public void ADamagedLengthNeverThrows()
        {
            var whole = Convert.FromBase64String(TransparentRedThenBlue);
            for (var i = 12; i < whole.Length; i++)
            {
                var damaged = (byte[])whole.Clone();
                damaged[i] = 0xFF;
                Assert.IsNotNull(WebpFirstFrame.Extract(damaged));
            }
        }
    }
}
