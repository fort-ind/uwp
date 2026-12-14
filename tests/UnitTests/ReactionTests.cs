using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class ReactionTests
    {
        [TestMethod]
        public void LegacyNamesMapToEmoji()
        {
            Assert.AreEqual("\U0001F44D", SocialReactions.Normalize("like"));
            Assert.AreEqual("❤", SocialReactions.Normalize("love"));
        }

        [TestMethod]
        public void VariationSelectorIsDropped()
        {
            Assert.AreEqual("❤", SocialReactions.Normalize("❤️"));
            Assert.IsTrue(SocialReactions.IsLike("❤️"));
        }

        [TestMethod]
        public void ZwjSequencesAreLeftAlone()
        {
            const string eyeInSpeechBubble = "\U0001F441️‍\U0001F5E8️";

            Assert.AreEqual(eyeInSpeechBubble, SocialReactions.Normalize(eyeInSpeechBubble));
        }

        [TestMethod]
        public void LocalCustomEmojiHasOneCanonicalForm()
        {
            Assert.AreEqual(":blob@.:", SocialReactions.Normalize(":blob:"));
            Assert.IsTrue(SocialReactions.AreSame(":blob:", ":blob@.:"));
            Assert.AreEqual(":blob:", SocialReactions.ToRequestKey(":blob@.:"));
            Assert.IsTrue(SocialReactions.CanReactWith(":blob:"));
        }

        [TestMethod]
        public void RemoteCustomEmojiCannotBeReactedWith()
        {
            Assert.IsTrue(SocialReactions.IsRemoteCustom(":blob@example.org:"));
            Assert.IsFalse(SocialReactions.CanReactWith(":blob@example.org:"));
            Assert.AreEqual(":blob@example.org:", SocialReactions.ToRequestKey(":blob@example.org:"));
            Assert.AreEqual(":blob:", SocialReactions.SpokenName(":blob@example.org:"));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("::")]
        [DataRow(":blob@:")]
        [DataRow("blob")]
        public void NotCustomEmoji(string key)
        {
            Assert.IsFalse(SocialReactions.IsCustom(key));
            Assert.IsNull(SocialReactions.CustomName(key));
        }

        [TestMethod]
        public void ImageUriForRemoteAndLocalEmoji()
        {
            var remote = new Dictionary<string, string> { { "blob@example.org", "https://cdn.example/blob.png" } };
            var local = new Dictionary<string, Uri> { { "wave", new Uri("https://social.fort1nd.com/emoji/wave.png") } };

            var remoteUri = SocialReactions.ImageUri(":blob@example.org:", remote, local);
            Assert.IsNotNull(remoteUri);
            Assert.AreEqual("social.fort1nd.com", remoteUri.Host);

            Assert.AreEqual(local["wave"], SocialReactions.ImageUri(":wave:", remote, local));
            Assert.IsNull(SocialReactions.ImageUri(":missing:", remote, local));
            Assert.IsNull(SocialReactions.ImageUri("❤", remote, local));
        }
    }
}
