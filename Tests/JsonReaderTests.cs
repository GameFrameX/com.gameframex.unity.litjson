using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GameFrameX.LitJSON.Runtime;
using NUnit.Framework;

namespace GameFrameX.LitJSON.Tests
{
    /// <summary>
    /// <see cref="JsonReader" /> 的词法与语法边界：BOM、嵌套深度、转义、宽松开关、非法输入与根级别约束。
    /// </summary>
    internal class JsonReaderTests
    {
        private const string Bom = "\uFEFF";

        #region BOM

        [Test]
        public void Read_SkipsLeadingBom_FromString()
        {
            var data = JsonMapper.ToObject(Bom + "{\"name\":\"alpha\"}");

            Assert.That((string)data["name"], Is.EqualTo("alpha"));
        }

        [Test]
        public void Read_SkipsLeadingBom_FromTextReader()
        {
            var data = JsonMapper.ToObject<SampleData>(new StringReader(Bom + "{\"name\":\"beta\"}"));

            Assert.That(data.Name, Is.EqualTo("beta"));
        }

        [Test]
        public void Read_BomInsideText_IsRejected()
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject("{\"name\":" + Bom + "\"alpha\"}"));
        }

        #endregion

        #region Nesting depth

        [Test]
        public void Read_DefaultDepth_AllowsSixteenLevels()
        {
            var arrays = new string('[', JsonReader.DefaultMaxDepth) + new string(']', JsonReader.DefaultMaxDepth);
            var nodes = Repeat("{\"child\":", JsonReader.DefaultMaxDepth) + "null" + new string('}', JsonReader.DefaultMaxDepth);

            Assert.That(() => JsonMapper.ToObject(arrays), Throws.Nothing);
            Assert.That(() => JsonMapper.ToObject<Node>(nodes), Throws.Nothing);
        }

        [Test]
        public void Read_DefaultDepth_RejectsSeventeenLevels()
        {
            var arrays = new string('[', JsonReader.DefaultMaxDepth + 1) + new string(']', JsonReader.DefaultMaxDepth + 1);
            var nodes = Repeat("{\"child\":", JsonReader.DefaultMaxDepth + 1) + "null" + new string('}', JsonReader.DefaultMaxDepth + 1);

            Assert.Throws<JsonException>(() => JsonMapper.ToObject(arrays));
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<Node>(nodes));
        }

        [Test]
        public void Read_MaxDepth_IsConfigurable()
        {
            var text = new string('[', 3) + new string(']', 3);

            var allowed = new JsonReader(text) { MaxDepth = 3 };
            Assert.That(() => JsonMapper.ToObject(allowed), Throws.Nothing);

            var limited = new JsonReader(text) { MaxDepth = 2 };
            Assert.Throws<JsonException>(() => JsonMapper.ToObject(limited));
        }

        [Test]
        public void Read_MaxDepth_BelowOne_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new JsonReader("{}") { MaxDepth = 0 });
        }

        /// <summary>
        /// 同一读取器连续读取两段 JSON 文本时，深度计数必须从新文本重新开始。
        /// </summary>
        [Test]
        public void Read_SecondJsonText_ResetsDepth()
        {
            var reader = new JsonReader("[[[]]] [[[]]]") { MaxDepth = 3 };

            Assert.That(() => JsonMapper.ToObject(reader), Throws.Nothing);
            Assert.That(() => JsonMapper.ToObject(reader), Throws.Nothing);
        }

        /// <summary>
        /// 跳过未知成员时同样受深度上限保护，深层正文不能借 ReadSkip 耗尽调用栈。
        /// </summary>
        [Test]
        public void Read_SkippedMember_RespectsMaxDepth()
        {
            var text = "{\"unknown\":" + Repeat("[", JsonReader.DefaultMaxDepth + 1) + Repeat("]", JsonReader.DefaultMaxDepth + 1) + "}";

            Assert.Throws<JsonException>(() => JsonMapper.ToObject<SampleData>(text));
        }

        #endregion

        #region Token stream

        [Test]
        public void Read_TokenSequence_FollowsDocument()
        {
            var reader = new JsonReader("{\"a\":[1,{\"b\":null}],\"c\":\"x\"}");
            var tokens = new List<string>();
            while (reader.Read())
            {
                var value = reader.Token == JsonToken.PropertyName || reader.Token == JsonToken.String ? "=" + reader.Value : string.Empty;
                tokens.Add(reader.Token + value);
            }

            Assert.That(string.Join(" ", tokens), Is.EqualTo(
                "ObjectStart PropertyName=a ArrayStart Int ObjectStart PropertyName=b Null ObjectEnd ArrayEnd PropertyName=c String=x ObjectEnd"));
            Assert.That(reader.EndOfInput, Is.True);
        }

        [Test]
        public void Read_ScalarValues_CarryTypedTokenValue()
        {
            var reader = new JsonReader("[1,2147483648,1.5,\"s\",true,false,null]");

            Assert.That(Next(reader), Is.EqualTo(JsonToken.ArrayStart));
            Assert.That(reader.Read(), Is.True);
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Int));
            Assert.That(reader.Value, Is.EqualTo(1));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Long));
            Assert.That(reader.Value, Is.EqualTo(2147483648L));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Double));
            Assert.That(reader.Value, Is.EqualTo(1.5));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.String));
            Assert.That(reader.Value, Is.EqualTo("s"));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Boolean));
            Assert.That(reader.Value, Is.EqualTo(true));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Boolean));
            Assert.That(reader.Value, Is.EqualTo(false));
            reader.Read();
            Assert.That(reader.Token, Is.EqualTo(JsonToken.Null));
            Assert.That(reader.Read(), Is.True);
            Assert.That(reader.Token, Is.EqualTo(JsonToken.ArrayEnd));
            Assert.That(reader.Read(), Is.False);
        }

        private static JsonToken Next(JsonReader reader)
        {
            reader.Read();
            return reader.Token;
        }

        [Test]
        public void Read_AfterDocument_ReturnsFalseAndMarksEndOfInput()
        {
            var reader = new JsonReader("{}");

            Assert.That(reader.Read(), Is.True);
            Assert.That(reader.Read(), Is.True);
            Assert.That(reader.Read(), Is.False);
            Assert.That(reader.EndOfInput, Is.True);
            Assert.That(reader.EndOfJson, Is.True);
        }

        [Test]
        public void Read_AfterClose_ReturnsFalse()
        {
            var reader = new JsonReader("{}");
            reader.Close();

            Assert.That(reader.EndOfInput, Is.True);
            Assert.That(reader.Read(), Is.False);
        }

        [Test]
        public void Read_TwoJsonTexts_InOneReader_AreReadSeparately()
        {
            var reader = new JsonReader("{\"a\":1} [2]");

            var first = JsonMapper.ToObject(reader);
            var second = JsonMapper.ToObject(reader);

            Assert.That((int)first["a"], Is.EqualTo(1));
            Assert.That((int)second[0], Is.EqualTo(2));
        }

        [Test]
        public void Read_InitialToken_IsNone()
        {
            Assert.That(new JsonReader("{}").Token, Is.EqualTo(JsonToken.None));
        }

        #endregion

        #region Leniency switches

        [Test]
        public void Read_Defaults_AreLenient()
        {
            var reader = new JsonReader("{}");

            Assert.That(reader.AllowComments, Is.True, "与上游 LitJSON 一致：默认允许注释");
            Assert.That(reader.AllowSingleQuotedStrings, Is.True, "与上游 LitJSON 一致：默认允许单引号字符串");
            Assert.That(reader.SkipNonMembers, Is.True);
        }

        [Test]
        public void Read_AllowComments_Default_AcceptsComments()
        {
            var data = JsonMapper.ToObject("{/* head */\"a\":1 // tail\n}");

            Assert.That((int)data["a"], Is.EqualTo(1));
        }

        [Test]
        public void Read_AllowComments_Disabled_RejectsComments()
        {
            var reader = new JsonReader("{/* head */\"a\":1}") { AllowComments = false };

            Assert.Throws<JsonException>(() => JsonMapper.ToObject(reader));
        }

        [Test]
        public void Read_AllowSingleQuotedStrings_Default_AcceptsSingleQuotes()
        {
            var data = JsonMapper.ToObject("{'a':'x'}");

            Assert.That((string)data["a"], Is.EqualTo("x"));
        }

        [Test]
        public void Read_AllowSingleQuotedStrings_Disabled_RejectsSingleQuotes()
        {
            var reader = new JsonReader("{'a':1}") { AllowSingleQuotedStrings = false };

            Assert.Throws<JsonException>(() => JsonMapper.ToObject(reader));
        }

        /// <summary>
        /// 字符串里未转义的控制字符会被接受（与上游一致，宽松处理）。
        /// </summary>
        [Test]
        public void Read_RawControlCharacterInsideString_IsAccepted()
        {
            var data = JsonMapper.ToObject("{\"a\":\"x\ty\"}");

            Assert.That((string)data["a"], Is.EqualTo("x\ty"));
        }

        #endregion

        #region Malformed input

        [TestCase("[1,]")]
        [TestCase("[1 2]")]
        [TestCase("{\"a\":1,\"b\":}")]
        [TestCase("[1")]
        [TestCase("{\"a\":1")]
        [TestCase("{} x")]
        [TestCase("{\"a\":\"\\x\"}")]
        [TestCase("{\"a\":\"\\u12\"}")]
        [TestCase("{\"a\":01}")]
        [TestCase("{\"a\":+1}")]
        [TestCase("{\"a\":.5}")]
        [TestCase("{\"a\":1.}")]
        [TestCase("{\"a\":1e}")]
        [TestCase("{\"a\":Infinity}")]
        [TestCase("{\"a\":NaN}")]
        [TestCase("{\"a\":0x10}")]
        [TestCase("{\"a\":1,\"b\"}")]
        [TestCase("[1,}")]
        public void Read_MalformedInput_ThrowsJsonException(string json)
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject(json), json);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("5")]
        [TestCase("null")]
        [TestCase("\"x\"")]
        [TestCase("true")]
        public void Read_RootMustBeObjectOrArray_ThrowsJsonException(string json)
        {
            // 与上游一致：顶层只接受对象或数组；空文本与根级别标量不能得到可用结果，统一报 JsonException。
            Assert.Throws<JsonException>(() => JsonMapper.ToObject(json), json);
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<SampleData>(json), json);
        }

        [Test]
        public void Read_TypedValueFromRootNumber_ThrowsJsonExceptionInsteadOfNullReference()
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<int>("5"));
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<int?>("5"));
        }

        [Test]
        public void Read_NullInput_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new JsonReader((string)null));
            Assert.Throws<ArgumentNullException>(() => new JsonReader((TextReader)null));
            Assert.Throws<ArgumentNullException>(() => JsonMapper.ToObject((string)null));
            Assert.Throws<ArgumentNullException>(() => new JsonWriter((TextWriter)null));
        }

        #endregion

        #region Numbers

        [TestCase("1", JsonType.Int)]
        [TestCase("-1", JsonType.Int)]
        [TestCase("2147483647", JsonType.Int)]
        [TestCase("2147483648", JsonType.Long)]
        [TestCase("-2147483649", JsonType.Long)]
        [TestCase("9223372036854775807", JsonType.Long)]
        [TestCase("-9223372036854775808", JsonType.Long)]
        [TestCase("1.0", JsonType.Double)]
        [TestCase("-0.5", JsonType.Double)]
        [TestCase("1e2", JsonType.Double)]
        [TestCase("1E-2", JsonType.Double)]
        [TestCase("0", JsonType.Int)]
        public void Read_Number_KindIsChosenByRangeAndSyntax(string number, JsonType expected)
        {
            var data = JsonMapper.ToObject("{\"n\":" + number + "}");

            Assert.That(data["n"].GetJsonType(), Is.EqualTo(expected), number);
        }

        [Test]
        public void Read_NumberAboveInt64_CannotBeHeldByJsonData()
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject("{\"n\":18446744073709551615}"));
        }

        [Test]
        public void Read_NumberAboveInt64_ReadsIntoUlongTarget()
        {
            var data = JsonMapper.ToObject<Dictionary<string, ulong>>("{\"n\":18446744073709551615}");

            Assert.That(data["n"], Is.EqualTo(ulong.MaxValue));
        }

        [Test]
        public void Read_NumberAboveUInt64_ThrowsJsonException()
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject("{\"n\":99999999999999999999}"));
        }

        /// <summary>
        /// 超出 double 范围的指数形式在 .NET 上会解析成 Infinity、在 Unity 上解析失败；
        /// 库层面统一按无法表示处理，两种运行时都抛 JsonException。
        /// </summary>
        [Test]
        public void Read_NumberBeyondDoubleRange_ThrowsJsonException()
        {
            Assert.Throws<JsonException>(() => JsonMapper.ToObject("{\"n\":1e400}"));
            Assert.Throws<JsonException>(() => JsonMapper.ToObject("{\"n\":-1e400}"));
        }

        [Test]
        public void Read_MaxInt64_DoesNotOverflowIntoUInt64()
        {
            Assert.That((long)JsonMapper.ToObject("{\"n\":9223372036854775807}")["n"], Is.EqualTo(long.MaxValue));
        }

        #endregion

        #region String escapes

        [Test]
        public void Read_StringEscapes_AreDecoded()
        {
            var data = JsonMapper.ToObject("{\"s\":\"a\\\"b\\\\c\\n\\t\\r\\b\\f\\/\\u4e2d\\u6587\"}");

            Assert.That((string)data["s"], Is.EqualTo("a\"b\\c\n\t\r\b\f/中文"));
        }

        [Test]
        public void Read_SurrogatePairEscapes_AreDecoded()
        {
            var data = JsonMapper.ToObject("{\"s\":\"\\ud83d\\ude00\"}");

            Assert.That((string)data["s"], Is.EqualTo("\U0001F600"));
        }

        #endregion

        #region JsonData members on typed targets

        /// <summary>
        /// DTO 中类型为 JsonData 的成员应按树填充，对象和数组不能被当成 DTO 反射后丢弃。
        /// </summary>
        [Test]
        public void ToObject_JsonDataMember_IsReadAsTree()
        {
            var holder = JsonMapper.ToObject<Holder>(
                "{\"object\":{\"name\":\"alpha\",\"items\":[1,2]},\"array\":[{\"id\":7}],\"text\":\"plain\",\"number\":5,\"nothing\":null}");

            Assert.That((string)holder.Object["name"], Is.EqualTo("alpha"));
            Assert.That((int)holder.Object["items"][1], Is.EqualTo(2));
            Assert.That((int)holder.Array[0]["id"], Is.EqualTo(7));
            Assert.That((string)holder.Text, Is.EqualTo("plain"));
            Assert.That((int)holder.Number, Is.EqualTo(5));
            Assert.That(holder.Nothing, Is.Null);
        }

        #endregion

        #region Helpers

        private static string Repeat(string text, int count)
        {
            var builder = new StringBuilder(text.Length * count);
            for (var index = 0; index < count; index++)
            {
                builder.Append(text);
            }

            return builder.ToString();
        }

        private class SampleData
        {
            public string Name { get; set; }
        }

        private class Node
        {
            public Node Child { get; set; }
        }

        private class Holder
        {
            public JsonData Object { get; set; }
            public JsonData Array { get; set; }
            public JsonData Text { get; set; }
            public JsonData Number { get; set; }
            public JsonData Nothing { get; set; }
        }

        #endregion
    }
}
