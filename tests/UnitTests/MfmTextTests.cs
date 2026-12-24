using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class MfmTextTests
    {
        private static IReadOnlyList<MfmSegment> Parse(string text,
                                                     IReadOnlyDictionary<string, string> noteEmojis = null,
                                                     IReadOnlyDictionary<string, string> mentionHandles = null)
        {
            return MfmText.Parse(text, noteEmojis, null, mentionHandles);
        }

        private static List<MfmSegment> All(IReadOnlyList<MfmSegment> segments)
        {
            return MfmText.Descendants(segments).ToList();
        }

        private static MfmSegment Only(IReadOnlyList<MfmSegment> segments, MfmSegmentKind kind)
        {
            var found = All(segments).Where(segment => segment.Kind == kind).ToList();
            Assert.AreEqual(1, found.Count, "expected exactly one " + kind + " segment");
            return found[0];
        }

        private static void None(IReadOnlyList<MfmSegment> segments, MfmSegmentKind kind)
        {
            Assert.IsFalse(All(segments).Any(segment => segment.Kind == kind), "expected no " + kind + " segment");
        }

        private static int Depth(IReadOnlyList<MfmSegment> segments)
        {
            if (segments == null || segments.Count == 0) return 0;
            return 1 + segments.Max(segment => Depth(segment.Children));
        }

        [TestMethod]
        public void EmptyTextHasNoSegments()
        {
            Assert.AreEqual(0, Parse(null).Count);
            Assert.AreEqual(0, Parse("").Count);
        }

        [TestMethod]
        public void PlainTextIsOneTextSegment()
        {
            var segments = Parse("hello world");

            Assert.AreEqual(1, segments.Count);
            Assert.AreEqual(MfmSegmentKind.Text, segments[0].Kind);
            Assert.AreEqual("hello world", MfmText.PlainText(segments));
        }

        [TestMethod]
        public void BoldIsAContainerWhoseTextIsItsChildren()
        {
            var segments = Parse("a **bold** b");

            var bold = Only(segments, MfmSegmentKind.Bold);
            Assert.AreEqual("bold", bold.Text);
            Assert.AreEqual("a bold b", MfmText.PlainText(segments));
        }

        [TestMethod]
        [DataRow("snake_case_name")]
        [DataRow("2*3*4")]
        public void SingleCharacterEmphasisGluedToAWordStaysText(string text)
        {
            var segments = Parse(text);

            None(segments, MfmSegmentKind.Italic);
            Assert.AreEqual(text, MfmText.PlainText(segments));
        }

        [TestMethod]
        public void EmptyBoldStaysLiteral()
        {
            var segments = Parse("<b></b>");

            None(segments, MfmSegmentKind.Bold);
        }

        [TestMethod]
        public void UnmatchedMarkupStaysLiteral()
        {
            Assert.AreEqual("**not closed", MfmText.PlainText(Parse("**not closed")));
            Assert.AreEqual("$[tada no bracket", MfmText.PlainText(Parse("$[tada no bracket")));
        }

        [TestMethod]
        public void BareUrlDropsATrailingFullStop()
        {
            var link = Only(Parse("see https://example.com."), MfmSegmentKind.Link);

            Assert.AreEqual("https://example.com", link.Url);
        }

        [TestMethod]
        public void BareUrlKeepsBalancedParentheses()
        {
            var link = Only(Parse("https://en.wikipedia.org/wiki/Fish_(food) ok"), MfmSegmentKind.Link);

            Assert.AreEqual("https://en.wikipedia.org/wiki/Fish_(food)", link.Url);
        }

        [TestMethod]
        [DataRow("[click](javascript:alert(1))")]
        [DataRow("[click](ms-settings:privacy)")]
        public void LabelledLinksToNonWebSchemesStayText(string text)
        {
            None(Parse(text), MfmSegmentKind.Link);
        }

        [TestMethod]
        public void LabelledLinkKeepsItsLabel()
        {
            var link = Only(Parse("[the site](https://example.com/)"), MfmSegmentKind.Link);

            Assert.AreEqual("https://example.com/", link.Url);
            Assert.AreEqual("the site", link.Text);
        }

        [TestMethod]
        [DataRow("[Foo](https://en.wikipedia.org/wiki/Foo_(bar))", "https://en.wikipedia.org/wiki/Foo_(bar)", "Foo")]
        [DataRow("[Foo](https://example.com/a_(b_(c))) end", "https://example.com/a_(b_(c))", "Foo end")]
        [DataRow("(see [Foo](https://example.com/))", "https://example.com/", "(see Foo)")]
        public void LabelledLinkKeepsBalancedParentheses(string text, string url, string shown)
        {
            var segments = Parse(text);

            Assert.AreEqual(url, Only(segments, MfmSegmentKind.Link).Url);
            Assert.AreEqual(shown, MfmText.PlainText(segments));
        }

        [TestMethod]
        [DataRow("[Foo](https://example.com/a_(b) end")]
        [DataRow("[Foo](https://example.com/a_(b)")]
        public void LabelledLinkThatNeverClosesIsNotLabelled(string text)
        {
            var link = Only(Parse(text), MfmSegmentKind.Link);

            Assert.AreEqual("https://example.com/a_(b)", link.Url);
            Assert.AreEqual(link.Url, link.Text);
        }

        [TestMethod]
        public void MentionResolvesToAUserIdThroughMentionHandles()
        {
            var handles = new Dictionary<string, string> { { "u1", "@alice@example.org" } };

            var mention = Only(Parse("hi @alice@example.org !", mentionHandles: handles), MfmSegmentKind.Mention);

            Assert.AreEqual("alice", mention.Username);
            Assert.AreEqual("example.org", mention.Host);
            Assert.AreEqual("u1", mention.UserId);
        }

        [TestMethod]
        public void MentionLookupIgnoresCase()
        {
            var handles = new Dictionary<string, string> { { "u2", "@Bob" } };

            var mention = Only(Parse("@bob hello", mentionHandles: handles), MfmSegmentKind.Mention);

            Assert.AreEqual("u2", mention.UserId);
        }

        [TestMethod]
        public void AnEmailAddressIsNotAMention()
        {
            None(Parse("write to mail@example.com"), MfmSegmentKind.Mention);
        }

        [TestMethod]
        public void HashtagsButNotCSharp()
        {
            Assert.AreEqual("uwp", Only(Parse("I like #uwp"), MfmSegmentKind.Hashtag).Tag);
            None(Parse("I write C# daily"), MfmSegmentKind.Hashtag);
        }

        [TestMethod]
        [DataRow("#\uFE0F\u20E3")]
        [DataRow("#\u20E3")]
        public void TheKeycapEmojiIsNotAHashtag(string keycap)
        {
            var segments = Parse(keycap + "abc123 #abc");

            Assert.AreEqual("abc", Only(segments, MfmSegmentKind.Hashtag).Tag);
            Assert.AreEqual(keycap + "abc123 #abc", MfmText.PlainText(segments));
        }

        [TestMethod]
        public void CustomEmojiResolvesThroughTheNotesMap()
        {
            var emojis = new Dictionary<string, string> { { "blob", "https://cdn.example/blob.png" } };

            var emoji = Only(Parse("hi :blob:", emojis), MfmSegmentKind.Emoji);

            Assert.AreEqual("blob", emoji.EmojiName);
            Assert.IsNotNull(emoji.EmojiUri);
            Assert.AreEqual("social.fort1nd.com", emoji.EmojiUri.Host);
        }

        [TestMethod]
        public void UnresolvedEmojiAndClockTimesStayText()
        {
            var emojis = new Dictionary<string, string> { { "30", "https://cdn.example/30.png" } };

            None(Parse("it is 12:30:45 now", emojis), MfmSegmentKind.Emoji);
            Assert.AreEqual("a :nobody: b", MfmText.PlainText(Parse("a :nobody: b")));
        }

        [TestMethod]
        public void InlineCodeIsNotParsedInside()
        {
            var code = Only(Parse("run `**x** @alice` now"), MfmSegmentKind.InlineCode);

            Assert.AreEqual("**x** @alice", code.Text);
            None(Parse("run `**x** @alice` now"), MfmSegmentKind.Bold);
            None(Parse("run `**x** @alice` now"), MfmSegmentKind.Mention);
        }

        [TestMethod]
        public void FencedCodeBlock()
        {
            var block = Only(Parse("before\n```cs\nvar a = 1;\n@alice\n```\nafter"), MfmSegmentKind.CodeBlock);

            StringAssert.Contains(block.Text, "var a = 1;");
            Assert.IsTrue(block.IsBlock);
            None(Parse("```\n@alice\n```"), MfmSegmentKind.Mention);
        }

        [TestMethod]
        public void AFirstLineThatIsNotALanguageTagIsKept()
        {
            var block = Only(Parse("```\n<html>\n</html>\n```"), MfmSegmentKind.CodeBlock);

            StringAssert.Contains(block.Text, "<html>");
        }

        [TestMethod]
        public void UnclosedFenceStaysLiteral()
        {
            None(Parse("```\nno end"), MfmSegmentKind.CodeBlock);
        }

        [TestMethod]
        public void QuoteAtLineStart()
        {
            var segments = Parse("> quoted **text**\nafter");

            var quote = Only(segments, MfmSegmentKind.Quote);
            Assert.IsTrue(quote.IsBlock);
            StringAssert.Contains(quote.Text, "quoted text");
            Assert.IsTrue(MfmText.Descendants(quote.Children).Any(segment => segment.Kind == MfmSegmentKind.Bold));
        }

        [TestMethod]
        public void SearchLine()
        {
            var search = Only(Parse("cute cats Search"), MfmSegmentKind.Search);

            Assert.AreEqual("cute cats", search.Query);
        }

        [TestMethod]
        public void FunctionNameArgumentsAndChildren()
        {
            var function = Only(Parse("$[spin.speed=2s,left hello]"), MfmSegmentKind.Function);

            Assert.AreEqual("spin", function.FunctionName);
            Assert.AreEqual("2s", function.Argument("speed"));
            Assert.IsTrue(function.HasArgument("left"));
            Assert.IsNull(function.Argument("left"));
            Assert.AreEqual("hello", function.Text);
        }

        [TestMethod]
        public void TripleAsteriskIsTada()
        {
            var function = Only(Parse("***big***"), MfmSegmentKind.Function);

            Assert.AreEqual("tada", function.FunctionName);
        }

        [TestMethod]
        public void UnixTime()
        {
            var time = Only(Parse("$[unixtime 1700000000]"), MfmSegmentKind.UnixTime);

            Assert.AreEqual(DateTimeOffset.FromUnixTimeSeconds(1700000000), time.Time);
            Assert.AreNotEqual("1700000000", time.Text);
        }

        [TestMethod]
        public void UnixTimeWithABadValueIsAnOrdinaryFunction()
        {
            var segments = Parse("$[unixtime hello]");

            None(segments, MfmSegmentKind.UnixTime);
            Assert.AreEqual("unixtime", Only(segments, MfmSegmentKind.Function).FunctionName);
        }

        [TestMethod]
        public void BlurIsASpoilerAndHidesItsLinkFromThePreviewCard()
        {
            var spoiler = Parse("$[blur secret https://example.com/]");

            Assert.IsTrue(Only(spoiler, MfmSegmentKind.Function).IsSpoiler);
            Assert.IsNull(MfmText.FirstPreviewLink(spoiler));
            Assert.IsNotNull(MfmText.FirstPreviewLink(Parse("open **https://example.com/**")));
        }

        [TestMethod]
        public void VeryLongTextIsOnePlainSegment()
        {
            var text = new string('*', 10001);

            var segments = Parse(text);

            Assert.AreEqual(1, segments.Count);
            Assert.AreEqual(MfmSegmentKind.Text, segments[0].Kind);
        }

        [TestMethod]
        public void NestingIsBounded()
        {
            var text = string.Concat(Enumerable.Repeat("$[x ", 200)) + "core" + string.Concat(Enumerable.Repeat("]", 200));

            var segments = Parse(text);

            Assert.IsTrue(Depth(segments) <= 18, "depth was " + Depth(segments));
            StringAssert.Contains(MfmText.PlainText(segments), "core");
        }

        [TestMethod]
        public void CrLfIsTreatedAsLf()
        {
            Assert.AreEqual(MfmText.PlainText(Parse("a\nb")), MfmText.PlainText(Parse("a\r\nb")));
        }

        [TestMethod]
        public void PreviewShortensBareLinksToTheirHost()
        {
            Assert.AreEqual("look example.com", MfmText.Preview("look https://example.com/a/very/long/path", null));
        }

        [TestMethod]
        public void MaskedHidesEveryVisibleCharacterButKeepsSpaces()
        {
            Assert.AreEqual("\u2588\u2588 \u2588\u2588\u2588", MfmText.Masked("it dog"));
        }

        [TestMethod]
        public void MaskedDrawsOneBlockPerEmojiAndTurnsLineBreaksIntoSpaces()
        {
            Assert.AreEqual("\u2588 \u2588", MfmText.Masked("\U0001F600\na"));
        }

        [TestMethod]
        public void MaskedOfNothingIsEmpty()
        {
            Assert.AreEqual("", MfmText.Masked(null));
        }

        [TestMethod]
        public void PlainNameStripsEmojiCodes()
        {
            Assert.AreEqual("Alice", MfmText.PlainName(":blob: Alice :wave:").Trim());
        }

        [TestMethod]
        [DataRow("\u202E")]
        [DataRow("\u200B\u200D \u2066")]
        [DataRow("\u3164")]
        [DataRow("\u2800\uFE0F")]
        [DataRow("")]
        public void NamesThatDrawNothingAreBlank(string name)
        {
            Assert.IsTrue(MfmText.IsBlankName(name));
            Assert.AreEqual("", MfmText.PlainName(name));
        }

        [TestMethod]
        [DataRow("Alice")]
        [DataRow("\U0001F468\u200D\U0001F469")]
        [DataRow("\u0639\u0644\u06CC\u200C\u0631\u0636\u0627")]
        public void NamesThatDrawSomethingAreKeptWhole(string name)
        {
            Assert.IsFalse(MfmText.IsBlankName(name));
            Assert.AreEqual(name, MfmText.CleanName(name));
            Assert.AreEqual(name, MfmText.PlainName(name));
        }

        [TestMethod]
        [DataRow("Alice", false)]
        [DataRow("", false)]
        [DataRow("Alice \u05D0", true)]
        [DataRow("\u0639\u0644\u06CC", true)]
        public void RightToLeftLettersAreFound(string name, bool expected)
        {
            Assert.AreEqual(expected, MfmText.HasRightToLeft(name));
        }

        [TestMethod]
        public void AMissingNameIsBlank()
        {
            Assert.IsTrue(MfmText.IsBlankName(null));
            Assert.AreEqual("", MfmText.PlainName(null));
        }

        [TestMethod]
        public void NamesLoseTheMarksThatTurnTheTextAroundThem()
        {
            Assert.AreEqual("Alice", MfmText.CleanName("\u202EAli\u200Bce\u2069"));
        }

        [TestMethod]
        public void ParseNameResolvesOnlyEmoji()
        {
            var emojis = new Dictionary<string, string> { { "blob", "https://cdn.example/blob.png" } };

            var segments = MfmText.ParseName("**Alice** :blob: https://example.com", emojis);

            None(segments, MfmSegmentKind.Bold);
            None(segments, MfmSegmentKind.Link);
            Only(segments, MfmSegmentKind.Emoji);
        }
    }
}
