using System;
using System.IO;
using GameFrameX.LitJSON.Runtime;
using NUnit.Framework;

namespace GameFrameX.LitJSON.Tests
{
    /// <summary>
    /// <see cref="JsonWriter" /> 的输出格式、转义、数值表示与结构校验边界。
    /// </summary>
    internal class JsonWriterTests
    {
        #region Formatting

        [Test]
        public void Write_Compact_HasNoWhitespace()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteObjectStart();
            writer.WritePropertyName("a");
            writer.Write(1);
            writer.WritePropertyName("b");
            writer.WriteArrayStart();
            writer.Write("x");
            writer.Write(null);
            writer.WriteArrayEnd();
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo("{\"a\":1,\"b\":[\"x\",null]}"));
        }

        [Test]
        public void Write_Pretty_IndentsFourSpacesAndAlignsColons()
        {
            var writer = new JsonWriter();
            writer.WriteObjectStart();
            writer.WritePropertyName("mm");
            writer.Write(1);
            writer.WritePropertyName("n");
            writer.WriteArrayStart();
            writer.Write(2);
            writer.Write(3);
            writer.WriteArrayEnd();
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo("\n{\n    \"mm\" : 1,\n    \"n\"  : [\n        2,\n        3\n    ]\n}"), "美化输出以换行开头；较长的属性名出现后，后续短属性名会补空格对齐冒号");
        }

        [Test]
        public void Write_IndentValue_IsConfigurable()
        {
            var writer = new JsonWriter { IndentValue = 2 };
            writer.WriteObjectStart();
            writer.WritePropertyName("a");
            writer.Write(1);
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo("\n{\n  \"a\" : 1\n}"));
        }

        [Test]
        public void Write_LowerCaseProperties_LowersPropertyNamesOnly()
        {
            var writer = new JsonWriter { PrettyPrint = false, LowerCaseProperties = true };
            writer.WriteObjectStart();
            writer.WritePropertyName("Name");
            writer.Write("KeepCase");
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo("{\"name\":\"KeepCase\"}"));
        }

        [Test]
        public void Write_EmptyContainers_AreCompact()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.WriteObjectStart();
            writer.WriteObjectEnd();
            writer.WriteArrayStart();
            writer.WriteArrayEnd();
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[{},[]]"));
        }

        #endregion

        #region Strings

        [Test]
        public void Write_EscapesControlCharactersQuotesAndBackslashes()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write("a\"b\\c\n\t\r\b\f");
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[\"a\\\"b\\\\c\\n\\t\\r\\b\\f\"]"));
        }

        [Test]
        public void Write_EscapesNonAsciiAsUppercaseUtf16Sequences()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write("é😀\u007f");
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[\"\\u00E9\\uD83D\\uDE00\\u007F\"]"));
        }

        [Test]
        public void Write_NullString_WritesNullLiteral()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write((string)null);
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[null]"));
        }

        [Test]
        public void Write_EmptyString_WritesEmptyString()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write(string.Empty);
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[\"\"]"));
        }

        [Test]
        public void Write_PropertyNameNull_ThrowsArgumentNullException()
        {
            var writer = new JsonWriter();
            writer.WriteObjectStart();

            Assert.Throws<ArgumentNullException>(() => writer.WritePropertyName(null));
        }

        #endregion

        #region Numbers

        [TestCase(1.0, "[1.0]")]
        [TestCase(100.0, "[100.0]")]
        [TestCase(0.1, "[0.1]")]
        [TestCase(-0.0, "[-0.0]")]
        [TestCase(1E-7, "[1E-07]")]
        [TestCase(1e21, "[1E+21]")]
        public void Write_Double_UsesInvariantRoundTripAndKeepsDoubleForm(double number, string expected)
        {
            Assert.That(WriteValue(writer => writer.Write(number)), Is.EqualTo(expected));
        }

        [TestCase(1.5f, "[1.5]")]
        [TestCase(1f, "[1]")]
        public void Write_Float_UsesInvariantRoundTrip(float number, string expected)
        {
            Assert.That(WriteValue(writer => writer.Write(number)), Is.EqualTo(expected));
        }

        [Test]
        public void Write_Decimal_KeepsTrailingZeros()
        {
            Assert.That(WriteValue(writer => writer.Write(1.50m)), Is.EqualTo("[1.50]"));
        }

        [Test]
        public void Write_Integers_KeepFullRange()
        {
            Assert.That(WriteValue(writer => writer.Write(int.MinValue)), Is.EqualTo("[-2147483648]"));
            Assert.That(WriteValue(writer => writer.Write(long.MaxValue)), Is.EqualTo("[9223372036854775807]"));
            Assert.That(WriteValue(writer => writer.Write(long.MinValue)), Is.EqualTo("[-9223372036854775808]"));
            Assert.That(WriteValue(writer => writer.Write(ulong.MaxValue)), Is.EqualTo("[18446744073709551615]"));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void Write_NaNOrInfinity_ThrowsJsonException(double number)
        {
            // JSON 没有这两个值的表示法，写出去了也无法再解析，必须在写入时报错而不是产出坏文本。
            Assert.Throws<JsonException>(() => WriteValue(writer => writer.Write(number)));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Write_FloatNaNOrInfinity_ThrowsJsonException(float number)
        {
            Assert.Throws<JsonException>(() => WriteValue(writer => writer.Write(number)));
        }

        [Test]
        public void Write_Booleans_AreLowercase()
        {
            Assert.That(WriteValue(writer => writer.Write(true)), Is.EqualTo("[true]"));
            Assert.That(WriteValue(writer => writer.Write(false)), Is.EqualTo("[false]"));
        }

        #endregion

        #region Validation

        [Test]
        public void Write_PropertyNameOutsideObject_Throws()
        {
            var writer = new JsonWriter();

            Assert.That(() => writer.WritePropertyName("a"), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a property here"));
        }

        [Test]
        public void Write_CloseWithoutStart_Throws()
        {
            Assert.That(() => new JsonWriter().WriteObjectEnd(), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't close an object here"));
            Assert.That(() => new JsonWriter().WriteArrayEnd(), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't close an array here"));
        }

        [Test]
        public void Write_ValueWithoutPropertyNameInsideObject_Throws()
        {
            var writer = new JsonWriter();
            writer.WriteObjectStart();

            Assert.That(() => writer.Write(1), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
        }

        [Test]
        public void Write_PropertyNameInsideArray_Throws()
        {
            var writer = new JsonWriter();
            writer.WriteArrayStart();

            Assert.That(() => writer.WritePropertyName("a"), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a property here"));
        }

        [Test]
        public void Write_PropertyValueMissingBeforeNextProperty_Throws()
        {
            var writer = new JsonWriter();
            writer.WriteObjectStart();
            writer.WritePropertyName("a");

            Assert.That(() => writer.WritePropertyName("b"), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a property here"));
            Assert.That(() => writer.WriteObjectEnd(), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't close an object here"));
        }

        [Test]
        public void Write_ObjectEndInsideArray_Throws()
        {
            var writer = new JsonWriter();
            writer.WriteArrayStart();

            Assert.That(() => writer.WriteObjectEnd(), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't close an object here"));
        }

        [Test]
        public void Write_SecondRootValue_Throws()
        {
            var writer = new JsonWriter();
            writer.WriteObjectStart();
            writer.WriteObjectEnd();

            Assert.That(() => writer.Write(1), Throws.TypeOf<JsonException>().With.Message.EqualTo("A complete JSON symbol has already been written"));
        }

        [Test]
        public void Write_RootScalar_IsRejected()
        {
            // 与上游一致：根级别只接受对象或数组，标量必须包在容器里。
            Assert.That(() => new JsonWriter().Write(1), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
            Assert.That(() => new JsonWriter().Write("x"), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
        }

        [Test]
        public void Write_ValidateOff_AllowsAnySequence()
        {
            var writer = new JsonWriter { PrettyPrint = false, Validate = false };
            writer.Write(1);
            writer.Write(2);

            Assert.That(writer.ToString(), Is.EqualTo("1,2"));
        }

        #endregion

        #region Lifecycle and sinks

        [Test]
        public void Write_Reset_ClearsContentAndState()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write(1);
            writer.WriteArrayEnd();
            writer.Reset();
            writer.WriteArrayStart();
            writer.Write(2);
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[2]"), "Reset 后可以重新写一份完整文档");
        }

        [Test]
        public void Write_ToTextWriter_ToStringIsEmptyButSinkHasContent()
        {
            var sink = new StringWriter();
            var writer = new JsonWriter(sink) { PrettyPrint = false };
            writer.WriteObjectStart();
            writer.WritePropertyName("a");
            writer.Write(1);
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo(string.Empty), "只有内部 StringBuilder 的写入器才支持 ToString");
            Assert.That(sink.ToString(), Is.EqualTo("{\"a\":1}"));
        }

        [Test]
        public void Write_ToStringBuilder_ExposesContent()
        {
            var builder = new System.Text.StringBuilder();
            var writer = new JsonWriter(builder) { PrettyPrint = false };
            writer.WriteArrayStart();
            writer.Write(1);
            writer.WriteArrayEnd();

            Assert.That(writer.ToString(), Is.EqualTo("[1]"));
            Assert.That(builder.ToString(), Is.EqualTo("[1]"));
        }

        [Test]
        public void Write_ExtensionsWriteTypedProperties()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteObjectStart();
            writer.WriteProperty("l", 1L);
            writer.WriteProperty("s", "x");
            writer.WriteProperty("b", true);
            writer.WriteProperty("d", 1.5);
            writer.WriteObjectEnd();

            Assert.That(writer.ToString(), Is.EqualTo("{\"l\":1,\"s\":\"x\",\"b\":true,\"d\":1.5}"));
        }

        #endregion

        #region Helpers

        private static string WriteValue(Action<JsonWriter> write)
        {
            var writer = new JsonWriter { PrettyPrint = false };
            writer.WriteArrayStart();
            write(writer);
            writer.WriteArrayEnd();
            return writer.ToString();
        }

        #endregion
    }
}
