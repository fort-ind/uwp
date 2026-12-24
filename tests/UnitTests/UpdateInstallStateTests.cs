using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class UpdateInstallStateTests
    {
        private static readonly Version s_version = new Version(4, 2, 0, 0);

        [TestMethod]
        [DataRow(0UL, 0UL, 0L, 0)]
        [DataRow(50UL, 200UL, 0L, 25)]
        [DataRow(50UL, 0UL, 100L, 50)]
        [DataRow(300UL, 200UL, 0L, 100)]
        [DataRow(19859917UL, 19859917UL, 19859917L, 100)]
        public void Percent(ulong received, ulong total, long expected, int percent)
        {
            Assert.AreEqual(percent, UpdateInstallState.PercentOf(received, total, expected));
        }

        [TestMethod]
        [DataRow(0x80073CF0U, "error 0x800B0109: The root certificate of the signature in the app package or bundle must be trusted.", UpdateInstallFailure.Certificate)]
        [DataRow(0x80073CF0U, "error 0x800B0100: The app package must be digitally signed for signature validation.", UpdateInstallFailure.Certificate)]
        [DataRow(0x800B0109U, "", UpdateInstallFailure.Certificate)]
        [DataRow(0x80073D02U, "error 0x80073D02: Unable to install because the following apps need to be closed", UpdateInstallFailure.Install)]
        [DataRow(0x80073CF0U, null, UpdateInstallFailure.Install)]
        public void DeploymentErrorsMapToAReason(uint result, string details, UpdateInstallFailure expected)
        {
            Assert.AreEqual(expected, UpdateInstallState.FailureFromDeployment(unchecked((int)result), details));
        }

        [TestMethod]
        public void AnInstallIsGivenTimeBeforeItCountsAsFailed()
        {
            var now = new DateTimeOffset(2026, 12, 24, 17, 43, 30, TimeSpan.Zero);

            Assert.AreEqual(UpdateInstallState.LongestInstall, UpdateInstallState.InstallTimeLeft(now, now));
            Assert.AreEqual(UpdateInstallState.LongestInstall - TimeSpan.FromMinutes(1), UpdateInstallState.InstallTimeLeft(now.AddMinutes(-1), now));
            Assert.AreEqual(TimeSpan.Zero, UpdateInstallState.InstallTimeLeft(now - UpdateInstallState.LongestInstall, now));
            Assert.AreEqual(TimeSpan.Zero, UpdateInstallState.InstallTimeLeft(now.AddDays(-1), now));
            Assert.AreEqual(TimeSpan.Zero, UpdateInstallState.InstallTimeLeft(now.AddMinutes(1), now));
            Assert.AreEqual(TimeSpan.Zero, UpdateInstallState.InstallTimeLeft(null, now));
        }

        [TestMethod]
        public void ManualUpdatesPointAtTheReleasePage()
        {
            Assert.AreEqual(UpdateInstallPhase.Idle, UpdateInstallState.Manual.Phase);
            Assert.IsTrue(UpdateInstallState.Manual.NeedsReleasePage);
            Assert.IsFalse(UpdateInstallState.Idle.NeedsReleasePage);
            Assert.IsFalse(UpdateInstallState.Manual.IsSameAs(UpdateInstallState.Idle));
        }

        [TestMethod]
        public void OnlyIdleAndFailedCanStartADownload()
        {
            Assert.IsTrue(UpdateInstallState.Idle.CanStartDownload);
            Assert.IsTrue(UpdateInstallState.Failed(s_version, UpdateInstallFailure.Download).CanStartDownload);

            Assert.IsFalse(UpdateInstallState.Downloading(s_version, 10, false).CanStartDownload);
            Assert.IsFalse(UpdateInstallState.Preparing(s_version).CanStartDownload);
            Assert.IsFalse(UpdateInstallState.Ready(s_version).CanStartDownload);
            Assert.IsFalse(UpdateInstallState.Installing(s_version).CanStartDownload);
        }

        [TestMethod]
        public void ProgressIsUnknownUntilBytesCanArrive()
        {
            Assert.IsFalse(UpdateInstallState.Downloading(null, 0, false).HasKnownProgress);
            Assert.IsFalse(UpdateInstallState.Downloading(s_version, 40, true).HasKnownProgress);
            Assert.IsTrue(UpdateInstallState.Downloading(s_version, 40, false).HasKnownProgress);
            Assert.IsFalse(UpdateInstallState.Preparing(s_version).HasKnownProgress);
        }

        [TestMethod]
        public void SameStateIsNotAChange()
        {
            Assert.IsTrue(UpdateInstallState.Downloading(s_version, 40, false).IsSameAs(UpdateInstallState.Downloading(new Version(4, 2, 0, 0), 40, false)));
            Assert.IsFalse(UpdateInstallState.Downloading(s_version, 40, false).IsSameAs(UpdateInstallState.Downloading(s_version, 41, false)));
            Assert.IsFalse(UpdateInstallState.Idle.IsSameAs(null));
        }

        [TestMethod]
        public void EveryFailureSaysWhyAndOffersAWayOut()
        {
            foreach (var failure in Enum.GetValues<UpdateInstallFailure>().Where(value => value != UpdateInstallFailure.None))
            {
                var state = UpdateInstallState.Failed(s_version, failure);
                var retries = failure == UpdateInstallFailure.Download || failure == UpdateInstallFailure.Damaged;

                Assert.IsFalse(string.IsNullOrEmpty(UpdateText.Status(state)), failure.ToString());
                Assert.AreEqual(retries ? "try again" : "get it from github", UpdateText.Action(state), failure.ToString());
            }
        }

        [TestMethod]
        public void TextFollowsThePhase()
        {
            Assert.AreEqual("get it now", UpdateText.Action(UpdateInstallState.Idle));
            Assert.AreEqual("cancel", UpdateText.Action(UpdateInstallState.Downloading(s_version, 40, false)));
            Assert.AreEqual("cancel", UpdateText.Action(UpdateInstallState.Preparing(s_version)));
            Assert.AreEqual("restart to update", UpdateText.Action(UpdateInstallState.Ready(s_version)));

            Assert.AreEqual("version 4.2.0 · 40%", UpdateText.Status(UpdateInstallState.Downloading(s_version, 40, false)));
            Assert.Contains("4.2.0", UpdateText.Status(UpdateInstallState.Ready(s_version)));
        }
    }
}
