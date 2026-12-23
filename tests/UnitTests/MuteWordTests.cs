using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class MuteWordTests
    {
        private static SocialMuteWordSet FromEditor(string text)
        {
            string badLine;
            var set = SocialMuteWordSet.FromEditorText(text, new string[0], out badLine);
            Assert.IsNull(badLine);
            return set;
        }

        [TestMethod]
        public void KeywordsInOneRuleAllHaveToAppear()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[[\"foo\",\"bar\"]]"));

            CollectionAssert.AreEqual(new[] { "foo bar" }, set.Match("bar then foo").ToArray());
            Assert.IsNull(set.Match("only foo"));
        }

        [TestMethod]
        public void KeywordsAreCaseSensitiveSubstrings()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[[\"Spoil\"]]"));

            Assert.IsNotNull(set.Match("Spoilers ahead"));
            Assert.IsNull(set.Match("spoilers ahead"));
        }

        [TestMethod]
        public void RegexRulesUseTheirFlags()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[\"/ba+z/i\"]"));

            CollectionAssert.AreEqual(new[] { "BAAAZ" }, set.Match("say BAAAZ").ToArray());
        }

        [TestMethod]
        public void BareStringsAndEmptyRulesFromTheServerAreDropped()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[\"plain\", [], [\"\"]]"));

            Assert.AreEqual(0, set.Count);
            Assert.AreSame(SocialMuteWordSet.Empty, set);
        }

        [TestMethod]
        public void PatternsOnlyJavaScriptUnderstandsAreKeptButMatchNothing()
        {
            const string json = "[[\"foo\"],\"/[^]x{2,1}(/u\",\"/ba+z/i\"]";
            var set = SocialMuteWordSet.FromJson(JArray.Parse(json));

            CollectionAssert.AreEqual(new[] { "/[^]x{2,1}(/u" }, set.UnsupportedSources.ToArray());
            CollectionAssert.AreEqual(new[] { "foo", "baz" }, set.Match("foo baz").ToArray());
            Assert.AreEqual(json, JsonText.Write(set.ToJson()));
        }

        [TestMethod]
        public void SavingAnotherRuleKeepsThePatternsThatCannotRunHere()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[\"/(/\"]"));

            string badLine;
            var edited = SocialMuteWordSet.FromEditorText(set.ToEditorText() + "\rnew", set.UnsupportedSources, out badLine);

            Assert.IsNull(badLine);
            Assert.AreEqual("[\"/(/\",[\"new\"]]", JsonText.Write(edited.ToJson()));
        }

        [TestMethod]
        public void AtMostFiveMatchesPerRule()
        {
            var set = SocialMuteWordSet.FromJson(JArray.Parse("[\"/a\\\\d/\"]"));

            Assert.AreEqual(5, set.Match("a1 a2 a3 a4 a5 a6 a7").Count);
        }

        [TestMethod]
        public void EditorTextRoundTrips()
        {
            var set = FromEditor("foo   bar\r\r/x+/i\r  ");

            Assert.AreEqual(2, set.Count);
            Assert.AreEqual("foo bar\r/x+/i", set.ToEditorText());
        }

        [TestMethod]
        public void EditorReportsTheBadLine()
        {
            string badLine;
            var set = SocialMuteWordSet.FromEditorText("fine\r/(/", new string[0], out badLine);

            Assert.IsNull(set);
            Assert.AreEqual("/(/", badLine);
        }

        [TestMethod]
        public void JsonRoundTrips()
        {
            var set = FromEditor("foo bar\r/x+/i");

            var again = SocialMuteWordSet.FromJson(set.ToJson());

            Assert.IsTrue(again.SameAs(set));
            Assert.AreEqual("[[\"foo\",\"bar\"],\"/x+/i\"]", JsonText.Write(set.ToJson()));
        }

        [TestMethod]
        public void SameAsIgnoresSpacingAndBlankLines()
        {
            Assert.IsTrue(FromEditor("foo bar\n\nbaz").SameAs(FromEditor("foo    bar\rbaz")));
            Assert.IsFalse(FromEditor("foo bar").SameAs(FromEditor("bar foo")));
        }

        [TestMethod]
        public void EmptyMatchesNothing()
        {
            Assert.IsNull(SocialMuteWordSet.Empty.Match("anything"));
            Assert.IsNull(FromEditor("foo").Match(""));
        }
    }
}
