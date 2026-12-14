using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class NoteJsonTests
    {
        private const string NoteJson = @"{
  ""id"": ""9xyz"",
  ""createdAt"": ""2026-12-01T10:00:00.000Z"",
  ""userId"": ""u1"",
  ""user"": { ""id"": ""u1"", ""username"": ""alice"", ""host"": null, ""name"": ""Alice :blob:"", ""isBot"": false, ""onlineStatus"": ""online"" },
  ""text"": ""hello @bob"",
  ""cw"": null,
  ""visibility"": ""public"",
  ""renoteCount"": 3,
  ""repliesCount"": 1,
  ""reactions"": { ""❤"": 2, "":blob@.:"": 1 },
  ""reactionEmojis"": {},
  ""myReaction"": ""❤️"",
  ""mentions"": [""u2""],
  ""mentionHandles"": { ""u2"": ""@bob"" },
  ""fileIds"": [],
  ""files"": []
}";

        private static SocialNote Note(string json)
        {
            return SocialNote.FromJson(JsonText.ParseObject(json));
        }

        [TestMethod]
        public void ParsesARealisticNote()
        {
            var note = Note(NoteJson);

            Assert.AreEqual("9xyz", note.Id);
            Assert.AreEqual("hello @bob", note.Text);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), note.CreatedAt);
            Assert.AreEqual("alice", note.User.Username);
            Assert.IsNull(note.User.Host);
            Assert.AreEqual(3, note.RenoteCount);
            Assert.AreEqual(1, note.RepliesCount);
            Assert.AreEqual(2, note.Reactions.Count);
            Assert.AreEqual(3, note.ReactionCount);
            Assert.AreEqual("❤", note.MyReaction);
            Assert.AreEqual("@bob", note.MentionHandles["u2"]);
            Assert.IsNull(note.UpdatedAt);
        }

        [TestMethod]
        public void ANoteWithoutAnIdIsNull()
        {
            Assert.IsNull(Note("{\"text\":\"x\"}"));
            Assert.IsNull(SocialNote.FromJsonValue(new JValue("not an object")));
        }

        [TestMethod]
        public void AUserWithoutAUsernameIsNull()
        {
            Assert.IsNull(Note("{\"id\":\"n\",\"user\":{\"id\":\"u\"}}").User);
        }

        [TestMethod]
        public void AHiddenNoteHasNoReactions()
        {
            var note = Note("{\"id\":\"n\",\"isHidden\":true,\"reactions\":{\"❤\":5}}");

            Assert.IsTrue(note.IsHidden);
            Assert.AreEqual(0, note.Reactions.Count);
        }

        [TestMethod]
        public void RenotesNest()
        {
            var note = Note("{\"id\":\"outer\",\"renoteId\":\"inner\",\"renote\":{\"id\":\"inner\",\"text\":\"original\"}}");

            Assert.AreEqual("inner", note.RenoteId);
            Assert.AreEqual("original", note.Renote.Text);
        }

        [TestMethod]
        public void TheAuthorsMandatoryWarningIsMerged()
        {
            var note = Note("{\"id\":\"n\",\"cw\":\"spoilers\",\"user\":{\"username\":\"a\",\"mandatoryCW\":\"nsfw\"}}");

            Assert.AreEqual("spoilers", note.ContentWarning);
            Assert.AreEqual("spoilers, nsfw", note.DisplayContentWarning);
        }

        [TestMethod]
        [DataRow("spoilers", null, "spoilers")]
        [DataRow(null, "nsfw", "nsfw")]
        [DataRow("", "", "")]
        [DataRow("nsfw stuff", "nsfw", "nsfw stuff")]
        [DataRow("nsfwish", "nsfw", "nsfwish, nsfw")]
        public void MergeContentWarning(string original, string additional, string expected)
        {
            Assert.AreEqual(expected, SocialNote.MergeContentWarning(original, additional));
        }

        [TestMethod]
        public void ReactionNotification()
        {
            var json = "{\"id\":\"n1\",\"type\":\"reaction\",\"createdAt\":\"2026-12-01T10:00:00Z\",\"reaction\":\":blob@.:\"," +
                       "\"user\":{\"id\":\"u2\",\"username\":\"bob\"},\"note\":" + NoteJson + "}";

            var notification = SocialNotification.FromJson(JsonText.ParseObject(json));

            Assert.AreEqual("reaction", notification.Type);
            Assert.AreEqual("bob", notification.User.Username);
            Assert.AreEqual("9xyz", notification.Note.Id);
            Assert.AreEqual(":blob@.:", notification.Reaction);
        }

        [TestMethod]
        public void NotificationListsSkipJunk()
        {
            var array = JArray.Parse("[{\"id\":\"a\",\"type\":\"follow\"}, 5, null, \"x\", {\"id\":\"b\",\"type\":\"mention\"}]");

            Assert.AreEqual(2, SocialNotification.ListFromJson(array).Count);
            Assert.AreEqual(0, SocialNotification.ListFromJson(null).Count);
        }
    }
}
