using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class PhoneSignInTests
    {
        private const string Code = "K7QF2MXP9RTD";

        [TestMethod]
        public void CodesAreReadableAndDoNotRepeat()
        {
            var codes = Enumerable.Range(0, 500).Select(_ => PhoneSignInCode.Create()).ToList();

            Assert.AreEqual(codes.Count, codes.Distinct().Count());
            foreach (var code in codes)
            {
                Assert.AreEqual(PhoneSignInCode.Length, code.Length);
                Assert.IsFalse(code.Any("01ILO".Contains), code);
                Assert.IsTrue(PhoneSignInCode.TryParse(PhoneSignInCode.Format(code), out var parsed));
                Assert.AreEqual(code, parsed);
            }

            Assert.HasCount(31, string.Concat(codes).Distinct().ToList());
        }

        [TestMethod]
        [DataRow("K7QF-2MXP-9RTD")]
        [DataRow("k7qf-2mxp-9rtd")]
        [DataRow("k7qf 2mxp 9rtd")]
        [DataRow("  K7QF2MXP9RTD\r\n")]
        [DataRow("K7QF\u20132MXP\u20139RTD")]
        public void TypedCodesAreForgiving(string typed)
        {
            Assert.IsTrue(PhoneSignInCode.TryParse(typed, out var code));
            Assert.AreEqual(Code, code);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow("K7QF-2MXP-9RT")]
        [DataRow("K7QF-2MXP-9RTDD")]
        [DataRow("K7QF-2MXP-9RT0")]
        [DataRow("K7QF-2MXP-9RTO")]
        [DataRow("https://evil.example/")]
        public void AnythingElseIsRefused(string typed)
        {
            Assert.IsFalse(PhoneSignInCode.TryParse(typed, out var code));
            Assert.IsNull(code);
        }

        [TestMethod]
        public void ACodeIsShownInGroupsAndReadOutLetterByLetter()
        {
            Assert.AreEqual("K7QF-2MXP-9RTD", PhoneSignInCode.Format(Code));
            Assert.AreEqual("K 7 Q F 2 M X P 9 R T D", PhoneSignInCode.ToSpeech(Code));
            Assert.AreEqual("", PhoneSignInCode.Format("nope"));
        }

        [TestMethod]
        public void OnlyPhoneSessionsGiveACodeBack()
        {
            Assert.AreEqual(Code, PhoneSignInCode.FromSession(PhoneSignInCode.ToSession(Code)));
            Assert.IsNull(PhoneSignInCode.FromSession(Guid.NewGuid().ToString()));
            Assert.IsNull(PhoneSignInCode.FromSession("phone-"));
            Assert.IsNull(PhoneSignInCode.FromSession(null));
        }

        [TestMethod]
        public void TheApprovalLinkHasNoCallback()
        {
            var link = MiAuthLinks.Approve(PhoneSignInCode.ToSession(Code), "fort.uwp phone", "read:account,write:notes");

            Assert.AreEqual("https://social.fort1nd.com/miauth/phone-K7QF2MXP9RTD?name=fort.uwp%20phone&permission=read:account,write:notes",
                            link.AbsoluteUri);
            Assert.DoesNotContain("callback", link.AbsoluteUri);
        }

        [TestMethod]
        public void TheSessionCannotChangeTheLinksPath()
        {
            Assert.AreEqual("https://social.fort1nd.com/api/miauth/a%2F..%2Fb%3Fc/check", MiAuthLinks.Check("a/../b?c").AbsoluteUri);
        }

        [TestMethod]
        public void TheAppAsksForAPermissionListTheLinkCanCarry()
        {
            var permissions = AppSource.RequestedPermissions().Split(',');

            Assert.IsGreaterThan(15, permissions.Length);
            Assert.IsTrue(permissions.All(permission => permission.StartsWith("read:", StringComparison.Ordinal)
                                                        || permission.StartsWith("write:", StringComparison.Ordinal)));
        }
    }
}
