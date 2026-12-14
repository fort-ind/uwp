using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class JsonTextTests
    {
        [TestMethod]
        public void DateStringsStayStrings()
        {
            var obj = JsonText.ParseObject("{\"createdAt\":\"2026-01-02T03:04:05.678Z\"}");

            Assert.AreEqual(JTokenType.String, obj["createdAt"].Type);
            Assert.AreEqual("2026-01-02T03:04:05.678Z", (string)obj["createdAt"]);
        }

        [TestMethod]
        public void WriteKeepsDateStringsVerbatim()
        {
            const string text = "{\"createdAt\":\"2026-01-02T03:04:05.678Z\"}";

            Assert.AreEqual(text, JsonText.Write(JsonText.Parse(text)));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow("{\"a\":")]
        [DataRow("not json")]
        public void TryParseRejectsEmptyAndMalformed(string text)
        {
            JToken token;
            Assert.IsFalse(JsonText.TryParse(text, out token));
            Assert.IsNull(token);
        }

        [TestMethod]
        public void NullLiteralIsASuccessWithANullToken()
        {
            JToken token;
            Assert.IsTrue(JsonText.TryParse("null", out token));
            Assert.IsNotNull(token);
            Assert.AreEqual(JTokenType.Null, token.Type);
        }

        [TestMethod]
        public void TryParseObjectRejectsANonObjectRoot()
        {
            JObject obj;
            Assert.IsFalse(JsonText.TryParseObject("[1,2]", out obj));
            Assert.IsFalse(JsonText.TryParseObject("42", out obj));
            Assert.IsTrue(JsonText.TryParseObject("{}", out obj));
        }

        [TestMethod]
        public void TextAfterTheFirstValueIsIgnored()
        {
            JToken token;
            Assert.IsTrue(JsonText.TryParse("{\"a\":1} trailing", out token));
            Assert.AreEqual(1, (int)token["a"]);
        }

        [TestMethod]
        public void DeepNestingIsRejected()
        {
            var deep = string.Concat(Enumerable.Repeat("[", 100)) + string.Concat(Enumerable.Repeat("]", 100));
            var shallow = string.Concat(Enumerable.Repeat("[", 10)) + string.Concat(Enumerable.Repeat("]", 10));

            JToken token;
            Assert.IsFalse(JsonText.TryParse(deep, out token));
            Assert.IsTrue(JsonText.TryParse(shallow, out token));
        }

        [TestMethod]
        public void IsNumberCoversIntegersAndFloatsOnly()
        {
            Assert.IsTrue(JsonText.IsNumber(new JValue(3)));
            Assert.IsTrue(JsonText.IsNumber(new JValue(1.5)));
            Assert.IsFalse(JsonText.IsNumber(new JValue("3")));
            Assert.IsFalse(JsonText.IsNumber(null));
        }

        [TestMethod]
        public void IntegersAreWrittenWithoutADecimalPoint()
        {
            Assert.AreEqual("300000", JsonText.Write(new JValue(300000)));
            Assert.AreEqual("300000.0", JsonText.Write(new JValue(300000.0)));
        }
    }
}
