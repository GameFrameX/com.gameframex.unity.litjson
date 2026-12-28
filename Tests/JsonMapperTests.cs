using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GameFrameX.LitJSON.Runtime;
using NUnit.Framework;

namespace GameFrameX.LitJSON.Tests
{
    /// <summary>
    /// <see cref="JsonMapper" /> 的类型化反序列化、序列化与导入导出扩展边界。
    /// </summary>
    internal class JsonMapperTests
    {
        private enum Level
        {
            None = 0,
            Low = 1,
        }

        private class Sample
        {
            public string Name;
            public double Double;
            public long Long;
            public byte Byte;
            public sbyte SByte;
            public uint UInt;
            public ulong ULong;
            public float Float;
            public decimal Decimal;
            public bool Flag;
            public char Char;
            public DateTime Time;
            public DateTimeOffset TimeOffset;

            [JsonProperty("ren")]
            public int Renamed { get; set; }

            [JsonIgnore]
            public int Ignored { get; set; }

            public int PrivateSetter { get; private set; }

            public int? Nullable { get; set; }

            public Level Level { get; set; }

            public int[] Array { get; set; }

            public int[][] Jagged { get; set; }

            public List<int?> List { get; set; }

            public List<Sample> Children { get; set; }

            public Dictionary<string, Sample> Map { get; set; }

            public JsonData Raw { get; set; }
        }

        private class RawHolder
        {
            public string Name { get; set; }

            public JsonData Raw { get; set; }

            public int After { get; set; }
        }

        private class NoDefaultConstructor
        {
            private NoDefaultConstructor()
            {
            }
        }

        #region ToObject → JsonData

        [Test]
        public void ToObject_JsonData_BuildsNestedTree()
        {
            var data = JsonMapper.ToObject("{\"a\":[1,{\"b\":null}],\"c\":\"x\",\"d\":{}}");

            Assert.That(data.IsObject, Is.True);
            Assert.That(data["a"].IsArray, Is.True);
            Assert.That(data["a"][1]["b"], Is.Null);
            Assert.That((string)data["c"], Is.EqualTo("x"));
            Assert.That(data["d"].Count, Is.EqualTo(0));
        }

        [Test]
        public void ToObject_JsonData_ArrayRoot()
        {
            var data = JsonMapper.ToObject("[[],{},null]");

            Assert.That(data.IsArray, Is.True);
            Assert.That(data.Count, Is.EqualTo(3));
            Assert.That(data[2], Is.Null);
        }

        [Test]
        public void ToObject_DuplicateKey_LastValueWins()
        {
            Assert.That((int)JsonMapper.ToObject("{\"a\":1,\"a\":2}")["a"], Is.EqualTo(2));
        }

        #endregion

        #region ToObject → typed

        [Test]
        public void ToObject_Typed_AllScalarMembers()
        {
            var sample = JsonMapper.ToObject<Sample>(
                "{\"Name\":\"n\",\"Double\":1.5,\"Long\":9223372036854775807,\"Byte\":255,\"SByte\":-128,\"UInt\":4294967295,\"ULong\":18446744073709551615,"
                + "\"Float\":1.5,\"Decimal\":1.25,\"Flag\":true,\"Char\":\"c\",\"Time\":\"2024-01-02T03:04:05Z\",\"TimeOffset\":\"2024-01-02T03:04:05+08:00\"}");

            Assert.That(sample.Name, Is.EqualTo("n"));
            Assert.That(sample.Double, Is.EqualTo(1.5));
            Assert.That(sample.Long, Is.EqualTo(long.MaxValue));
            Assert.That(sample.Byte, Is.EqualTo(byte.MaxValue));
            Assert.That(sample.SByte, Is.EqualTo(sbyte.MinValue));
            Assert.That(sample.UInt, Is.EqualTo(uint.MaxValue));
            Assert.That(sample.ULong, Is.EqualTo(ulong.MaxValue));
            Assert.That(sample.Float, Is.EqualTo(1.5f));
            Assert.That(sample.Decimal, Is.EqualTo(1.25m));
            Assert.That(sample.Flag, Is.True);
            Assert.That(sample.Char, Is.EqualTo('c'));
            Assert.That(sample.Time, Is.EqualTo(new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
            Assert.That(sample.TimeOffset.Offset, Is.EqualTo(TimeSpan.FromHours(8)));
        }

        [Test]
        public void ToObject_Typed_Collections()
        {
            var sample = JsonMapper.ToObject<Sample>(
                "{\"Array\":[1,2],\"Jagged\":[[1],[2,3]],\"List\":[1,null,3],\"Children\":[{\"Name\":\"c\"}],\"Map\":{\"k\":{\"Name\":\"v\"}}}");

            Assert.That(sample.Array, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(sample.Jagged[1], Is.EqualTo(new[] { 2, 3 }));
            Assert.That(sample.List.Count, Is.EqualTo(3));
            Assert.That(sample.List[1], Is.Null);
            Assert.That(sample.Children[0].Name, Is.EqualTo("c"));
            Assert.That(sample.Map["k"].Name, Is.EqualTo("v"));
        }

        [Test]
        public void ToObject_Typed_NestedGenericCollections()
        {
            var data = JsonMapper.ToObject<Dictionary<string, List<int[]>>>("{\"a\":[[1,2],[3]],\"b\":[]}");

            Assert.That(data["a"][0], Is.EqualTo(new[] { 1, 2 }));
            Assert.That(data["a"][1][0], Is.EqualTo(3));
            Assert.That(data["b"].Count, Is.EqualTo(0));
        }

        [Test]
        public void ToObject_Typed_JsonDataMember_KeepsRawTree()
        {
            var sample = JsonMapper.ToObject<Sample>("{\"Raw\":{\"items\":[1,{\"id\":2}],\"flag\":true}}");

            Assert.That((int)sample.Raw["items"][1]["id"], Is.EqualTo(2));
            Assert.That((bool)sample.Raw["flag"], Is.True);
        }

        [Test]
        public void ToObject_Attributes_RenameIgnoreAndAccessibility()
        {
            var sample = JsonMapper.ToObject<Sample>("{\"Name\":\"n\",\"ren\":7,\"Ignored\":9,\"PrivateSetter\":5}");

            Assert.That(sample.Name, Is.EqualTo("n"), "公共字段应被读取");
            Assert.That(sample.Renamed, Is.EqualTo(7), "[JsonProperty] 指定的名字才是线缆名字");
            Assert.That(sample.Ignored, Is.EqualTo(0), "[JsonIgnore] 成员不读取");
            Assert.That(sample.PrivateSetter, Is.EqualTo(0), "非公开 setter 不读取");
        }

        [Test]
        public void ToObject_AttributeName_IsTheOnlyAcceptedName()
        {
            Assert.That(JsonMapper.ToObject<Sample>("{\"Renamed\":7}").Renamed, Is.EqualTo(0), "CLR 名字没有登记，按未知成员跳过");
        }

        [Test]
        public void ToObject_PropertyName_CaseInsensitiveFallback()
        {
            // 精确匹配失败时按 OrdinalIgnoreCase 回退，兼容 PascalCase JSON 对应 camelCase 成员。
            Assert.That(JsonMapper.ToObject<Sample>("{\"NAME\":\"n\"}").Name, Is.EqualTo("n"));
            Assert.That(JsonMapper.ToObject<Sample>("{\"flag\":true}").Flag, Is.True);
        }

        [Test]
        public void ToObject_UnknownMembers_AreSkippedIncludingNestedStructures()
        {
            var sample = JsonMapper.ToObject<Sample>("{\"unknown\":{\"x\":[1,{\"y\":[2,3]}]},\"Name\":\"n\"}");

            Assert.That(sample.Name, Is.EqualTo("n"));
        }

        [Test]
        public void ToObject_SkipNonMembersDisabled_ThrowsOnUnknownMember()
        {
            var reader = new JsonReader("{\"unknown\":1,\"Name\":\"n\"}") { SkipNonMembers = false };

            Assert.That(() => JsonMapper.ToObject<Sample>(reader), Throws.TypeOf<JsonException>().With.Message.Contains("unknown"));
        }

        [Test]
        public void ToObject_Enum_FromNumber()
        {
            Assert.That(JsonMapper.ToObject<Sample>("{\"Level\":1}").Level, Is.EqualTo(Level.Low));
        }

        [Test]
        public void ToObject_Enum_FromNameOrDouble_ThrowsJsonException()
        {
            // 只有整数能映射到枚举成员；字符串与浮点都必须是 JSON 异常，不能泄漏 ArgumentException。
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<Sample>("{\"Level\":\"Low\"}"));
            Assert.Throws<JsonException>(() => JsonMapper.ToObject<Sample>("{\"Level\":1.0}"));
        }

        [Test]
        public void ToObject_NumberConversions_FollowBaseImporters()
        {
            Assert.That(JsonMapper.ToObject<Dictionary<string, float>>("{\"v\":1}")["v"], Is.EqualTo(1f));
            Assert.That(JsonMapper.ToObject<Dictionary<string, double>>("{\"v\":1}")["v"], Is.EqualTo(1.0));
            Assert.That(JsonMapper.ToObject<Dictionary<string, long>>("{\"v\":1}")["v"], Is.EqualTo(1L));
            Assert.That(JsonMapper.ToObject<Dictionary<string, decimal>>("{\"v\":1.5}")["v"], Is.EqualTo(1.5m));
            Assert.That(JsonMapper.ToObject<Dictionary<string, sbyte>>("{\"v\":127}")["v"], Is.EqualTo(sbyte.MaxValue));
            Assert.That(JsonMapper.ToObject<Dictionary<string, ushort>>("{\"v\":65535}")["v"], Is.EqualTo(ushort.MaxValue));
            Assert.That(JsonMapper.ToObject<Dictionary<string, char>>("{\"v\":\"c\"}")["v"], Is.EqualTo('c'));
            Assert.That(JsonMapper.ToObject<Dictionary<string, string>>("{\"v\":\"c\"}")["v"], Is.EqualTo("c"));
        }

        [Test]
        public void ToObject_NumberOutOfRange_ThrowsOverflow()
        {
            Assert.Throws<OverflowException>(() => JsonMapper.ToObject<Dictionary<string, byte>>("{\"v\":300}"));
            Assert.Throws<OverflowException>(() => JsonMapper.ToObject<Dictionary<string, byte>>("{\"v\":-1}"));
        }

        [Test]
        public void ToObject_DoubleIntoInteger_ThrowsJsonException()
        {
            Assert.That(() => JsonMapper.ToObject<Dictionary<string, int>>("{\"v\":1.0}"), Throws.TypeOf<JsonException>());
            Assert.That(() => JsonMapper.ToObject<Dictionary<string, int[]>>("{\"v\":[1.0]}"), Throws.TypeOf<JsonException>());
        }

        [Test]
        public void ToObject_StringIntoNumber_ThrowsJsonException()
        {
            Assert.That(() => JsonMapper.ToObject<Dictionary<string, int>>("{\"v\":\"1\"}"), Throws.TypeOf<JsonException>());
        }

        [Test]
        public void ToObject_NullIntoValueType_ThrowsJsonException()
        {
            Assert.That(() => JsonMapper.ToObject<Dictionary<string, int>>("{\"v\":null}"), Throws.TypeOf<JsonException>());
        }

        [Test]
        public void ToObject_NullIntoNullableAndReference_BecomesNull()
        {
            var sample = JsonMapper.ToObject<Sample>("{\"Nullable\":null,\"Name\":null,\"Array\":null}");

            Assert.That(sample.Nullable, Is.Null);
            Assert.That(sample.Name, Is.Null);
            Assert.That(sample.Array, Is.Null);
        }

        [Test]
        public void ToObject_EmptyObject_LeavesDefaults()
        {
            var sample = JsonMapper.ToObject<Sample>("{}");

            Assert.That(sample.Name, Is.Null);
            Assert.That(sample.Array, Is.Null);
            Assert.That(sample.List, Is.Null);
            Assert.That(sample.Level, Is.EqualTo(Level.None));
        }

        [Test]
        public void ToObject_NoDefaultConstructor_ThrowsMissingMethod()
        {
            // 编程错误（DTO 没有无参构造）不伪装成 JSON 异常。
            Assert.Throws<MissingMethodException>(() => JsonMapper.ToObject<NoDefaultConstructor>("{}"));
        }

        [Test]
        public void ToObject_ArrayIntoClass_ThrowsJsonException()
        {
            Assert.That(() => JsonMapper.ToObject<Sample>("[]"), Throws.TypeOf<JsonException>());
        }

        [Test]
        public void ToObject_InterfaceTarget_CannotBeInstantiated()
        {
            Assert.That(() => JsonMapper.ToObject<IList<int>>("[1]"), Throws.TypeOf<JsonException>());
        }

        [Test]
        public void ToObject_Overloads_Agree()
        {
            const string json = "{\"a\":1,\"b\":2}";

            Assert.That(JsonMapper.ToObject<Dictionary<string, int>>(new StringReader(json))["b"], Is.EqualTo(2));
            Assert.That(JsonMapper.ToObject<Dictionary<string, int>>(new JsonReader(json))["a"], Is.EqualTo(1));
            Assert.That(((Dictionary<string, int>)JsonMapper.ToObject(json, typeof(Dictionary<string, int>)))["a"], Is.EqualTo(1));
            Assert.That((int)JsonMapper.ToObject(new StringReader(json))["a"], Is.EqualTo(1));
            Assert.That((int)JsonMapper.ToObject(new JsonReader(json))["a"], Is.EqualTo(1));
        }

        #endregion

        #region ToJson

        [Test]
        public void ToJson_DictionariesListsArraysAndAnonymousTypes()
        {
            Assert.That(JsonMapper.ToJson(new Dictionary<string, object> { ["a"] = 1, ["b"] = new[] { "x", "y" }, ["c"] = new Dictionary<string, object> { ["d"] = true } }),
                Is.EqualTo("{\"a\":1,\"b\":[\"x\",\"y\"],\"c\":{\"d\":true}}"));
            Assert.That(JsonMapper.ToJson(new List<int> { 1, 2 }), Is.EqualTo("[1,2]"));
            Assert.That(JsonMapper.ToJson(new[] { 1.5, 2.5 }), Is.EqualTo("[1.5,2.5]"));
            Assert.That(JsonMapper.ToJson(new { a = 1, b = "x" }), Is.EqualTo("{\"a\":1,\"b\":\"x\"}"));
        }

        [Test]
        public void ToJson_Dictionary_PreservesEnumerationOrder()
        {
            var dictionary = new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 };

            Assert.That(JsonMapper.ToJson(dictionary), Is.EqualTo("{\"b\":2,\"a\":1}"));
        }

        [Test]
        public void ToJson_Hashtable_KeysAreConvertedToStrings()
        {
            Assert.That(JsonMapper.ToJson(new Hashtable { { 1, "a" } }), Is.EqualTo("{\"1\":\"a\"}"));
        }

        [Test]
        public void ToJson_NullValues_AreWrittenAsNull()
        {
            Assert.That(JsonMapper.ToJson(new Dictionary<string, object> { ["a"] = null }), Is.EqualTo("{\"a\":null}"));
            Assert.That(JsonMapper.ToJson(new Dictionary<string, object> { ["a"] = new object[] { null, 1 } }), Is.EqualTo("{\"a\":[null,1]}"));
        }

        [Test]
        public void ToJson_Dto_RespectsAttributes()
        {
            var sample = new Sample { Name = "n", Renamed = 7, Ignored = 9 };

            var json = JsonMapper.ToJson(sample);

            Assert.That(json, Does.Contain("\"Name\":\"n\""), "公共字段写出");
            Assert.That(json, Does.Contain("\"ren\":7"), "[JsonProperty] 指定线缆名字");
            Assert.That(json, Does.Not.Contain("Ignored"), "[JsonIgnore] 成员不写出");
            Assert.That(json, Does.Contain("\"PrivateSetter\":0"), "有公开 getter 就写出，setter 可见性只影响读取");
        }

        [Test]
        public void ToJson_JsonDataMember_IsWrittenAsNestedValue()
        {
            // 曾因把 JsonData 缓存文本直接写进输出而破坏写入器状态，导致 "Can't close an object here"。
            var holder = new RawHolder { Name = "n", Raw = JsonMapper.ToObject("{\"b\":[1]}"), After = 3 };

            Assert.That(JsonMapper.ToJson(holder), Is.EqualTo("{\"Name\":\"n\",\"Raw\":{\"b\":[1]},\"After\":3}"));
        }

        [Test]
        public void ToJson_JsonDataRoot_IsCompactByDefault()
        {
            Assert.That(JsonMapper.ToJson(JsonMapper.ToObject("{\"a\":[1]}")), Is.EqualTo("{\"a\":[1]}"));
        }

        [Test]
        public void ToJson_JsonDataRoot_PrettyPrintFollowsOuterFormatting()
        {
            Assert.That(JsonMapper.ToJson(JsonMapper.ToObject("{\"a\":[1]}"), true), Is.EqualTo("\n{\n    \"a\" : [\n        1\n    ]\n}"), "美化输出以换行开头，与上游一致");
        }

        [Test]
        public void ToJson_ThenToObject_RoundTripsDto()
        {
            var original = new Sample
            {
                Name = "n",
                Renamed = 7,
                Nullable = 4,
                Level = Level.Low,
                Array = new[] { 1, 2 },
                Children = new List<Sample> { new Sample { Name = "c" } },
                Map = new Dictionary<string, Sample> { ["k"] = new Sample { Renamed = 1 } },
            };

            var roundTripped = JsonMapper.ToObject<Sample>(JsonMapper.ToJson(original));

            Assert.That(roundTripped.Name, Is.EqualTo("n"));
            Assert.That(roundTripped.Renamed, Is.EqualTo(7));
            Assert.That(roundTripped.Nullable, Is.EqualTo(4));
            Assert.That(roundTripped.Level, Is.EqualTo(Level.Low));
            Assert.That(roundTripped.Array, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(roundTripped.Children[0].Name, Is.EqualTo("c"));
            Assert.That(roundTripped.Map["k"].Renamed, Is.EqualTo(1));
        }

        [Test]
        public void ToJson_CyclicGraph_ThrowsJsonException()
        {
            var root = new Dictionary<string, object>();
            root["self"] = root;

            Assert.That(() => JsonMapper.ToJson(root), Throws.TypeOf<JsonException>().With.Message.Contains("Max allowed object depth"));
        }

        [Test]
        public void ToJson_DateTime_UsesIsoUtcFormat()
        {
            var json = JsonMapper.ToJson(new Dictionary<string, object> { ["t"] = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc) });

            Assert.That(json, Is.EqualTo("{\"t\":\"2024-01-02T03:04:05Z\"}"));
        }

        [Test]
        public void ToJson_RootScalar_IsRejected()
        {
            // 与上游一致：根级别只接受对象或数组，标量必须包在容器里。
            Assert.That(() => JsonMapper.ToJson(5), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
            Assert.That(() => JsonMapper.ToJson("x"), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
            Assert.That(() => JsonMapper.ToJson(null), Throws.TypeOf<JsonException>().With.Message.EqualTo("Can't add a value here"));
        }

        [Test]
        public void ToJson_IntoWriter_FollowsWriterSettings()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            JsonMapper.ToJson(new Dictionary<string, int> { ["a"] = 1 }, writer);

            Assert.That(writer.ToString(), Is.EqualTo("{\"a\":1}"));
        }

        #endregion

        #region Custom importers / exporters

        [Test]
        public void RegisterExporterAndImporter_CustomRoundTrip_AndUnregisterRemovesThem()
        {
            var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
            JsonMapper.RegisterExporter<Guid>((guid, writer) => writer.Write(guid.ToString("N")));
            JsonMapper.RegisterImporter<string, Guid>(text => Guid.ParseExact(text, "N"));
            try
            {
                var json = JsonMapper.ToJson(new Dictionary<string, Guid> { ["g"] = id });

                Assert.That(json, Is.EqualTo("{\"g\":\"11111111111111111111111111111111\"}"));
                Assert.That(JsonMapper.ToObject<Dictionary<string, Guid>>(json)["g"], Is.EqualTo(id));

                JsonMapper.UnregisterExporters();
                JsonMapper.UnregisterImporters();

                // 注注销后 Guid 没有默认导出器，退回反射导出会触发深度保护；无论如何都不再是自定义格式。
                Assert.That(() => JsonMapper.ToJson(new Dictionary<string, Guid> { ["g"] = id }), Throws.TypeOf<JsonException>());
                Assert.That(() => JsonMapper.ToObject<Dictionary<string, Guid>>("{\"g\":\"11111111111111111111111111111111\"}"), Throws.TypeOf<JsonException>());
            }
            finally
            {
                JsonMapper.UnregisterExporters();
                JsonMapper.UnregisterImporters();
            }
        }

        [Test]
        public void RegisterExporter_ForBaseType_AppliesToDerivedTypes()
        {
            // 导出器按运行时类型精确匹配不到时沿基类链向上查找，为 Type 注册的导出器才能命中运行时类型 RuntimeType。
            JsonMapper.RegisterExporter<Exception>((exception, writer) => writer.Write(exception.Message));
            try
            {
                var json = JsonMapper.ToJson(new Dictionary<string, object> { ["e"] = new InvalidOperationException("boom") });

                Assert.That(json, Is.EqualTo("{\"e\":\"boom\"}"));
            }
            finally
            {
                JsonMapper.UnregisterExporters();
            }
        }

        #endregion
    }
}
