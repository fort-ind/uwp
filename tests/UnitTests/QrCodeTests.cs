using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ZXing;
using ZXing.Common;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class QrCodeTests
    {
        private const int PixelsPerModule = 4;

        private static string Decode(QrCode code)
        {
            var width = code.SizeWithQuietZone * PixelsPerModule;
            var reader = new BarcodeReaderGeneric
            {
                Options = new DecodingOptions
                {
                    PossibleFormats = new[] { BarcodeFormat.QR_CODE },
                    PureBarcode = true
                }
            };
            var result = reader.Decode(new RGBLuminanceSource(code.ToPixels(PixelsPerModule), width, width, RGBLuminanceSource.BitmapFormat.BGRA32));
            return result?.Text;
        }

        private static string TextOfLength(int length)
        {
            return string.Concat(Enumerable.Range(0, length).Select(index => (char)('a' + index * 7 % 26)));
        }

        [TestMethod]
        public void EveryVersionCanBeRead()
        {
            var versions = Enumerable.Range(1, 858).GroupBy(length => QrCode.Encode(TextOfLength(length)).Version).ToList();

            Assert.AreEqual(QrCode.MaximumVersion, versions.Count);
            foreach (var version in versions)
            {
                foreach (var length in new[] { version.Min(), version.Max() })
                {
                    var text = TextOfLength(length);
                    Assert.AreEqual(text, Decode(QrCode.Encode(text)), $"version {version.Key}, {length} characters");
                }
            }
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("f")]
        [DataRow("fort.social \u2713 \ud83d\ude00")]
        public void ShortTextCanBeRead(string text)
        {
            var code = QrCode.Encode(text);

            Assert.AreEqual(21 + (code.Version - 1) * 4, code.Size);
            if (text.Length > 0) Assert.AreEqual(text, Decode(code));
        }

        [TestMethod]
        public void PhoneSignInLinkCanBeRead()
        {
            var link = MiAuthLinks.Approve(PhoneSignInCode.ToSession(PhoneSignInCode.Create()), "Fort.ind phone", AppSource.RequestedPermissions()).AbsoluteUri;
            var code = QrCode.Encode(link);

            Assert.AreEqual(link, Decode(code));
            Assert.IsLessThanOrEqualTo(14, code.Version, "The sign-in QR code grew too dense to scan from a phone screen");
        }

        [TestMethod]
        public void TextThatDoesNotFitIsRefused()
        {
            Assert.AreEqual(QrCode.MaximumVersion, QrCode.Encode(TextOfLength(858)).Version);
            Assert.ThrowsExactly<ArgumentException>(() => QrCode.Encode(TextOfLength(859)));
        }

        [TestMethod]
        public void PixelsAreOpaqueWithAWhiteMargin()
        {
            var code = QrCode.Encode("fort");
            var pixels = code.ToPixels(1);
            var width = code.SizeWithQuietZone;

            Assert.HasCount(width * width * 4, pixels);
            Assert.IsTrue(Enumerable.Range(0, width * width).All(index => pixels[index * 4 + 3] == 255));
            Assert.IsTrue(Enumerable.Range(0, width * QrCode.QuietZone).All(index => pixels[index * 4] == 255));
            Assert.AreEqual(0, pixels[(QrCode.QuietZone * width + QrCode.QuietZone) * 4]);
        }
    }
}
