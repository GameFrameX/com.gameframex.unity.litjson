using System;
using System.Collections.Generic;
using GameFrameX.LitJSON.Runtime;
using NUnit.Framework;

namespace GameFrameX.LitJSON.Tests
{
    /// <summary>
    /// <see cref="JsonData" /> 的构造、索引、种类判断、显式转换、相等性与序列化边界。
    /// </summary>
    internal class JsonDataTests
    {
        #region Construction

        [Test]
        public void Constructor_Scalars_SetMatchingKind()
        {
            Assert.That(new JsonData(true).GetJsonType(), Is.EqualTo(JsonType.Boolean));
            Assert.That(new JsonData(1).GetJsonType(), Is.EqualTo(JsonType.Int));
            Assert.That(new JsonData(1L).GetJsonType(), Is.EqualTo(JsonType.Long));
            Assert.That(new JsonData(1.5).GetJsonType(), Is.EqualTo(JsonType.Double));
            Assert.That(new JsonData("s").GetJsonType(), Is.EqualTo(JsonType.String));
            Assert.That(new JsonData((object)1L).GetJsonType(), Is.EqualTo(JsonType.Long));
        }

        [Test]
        public void Constructor_Float_BecomesDouble()
        {
            var data = new JsonData(1.5f);

            Assert.That(data.GetJsonType(), Is.EqualTo(JsonType.Double));
            Assert.That((double)data, Is.EqualTo(1.5));
        }

        [Test]
        public void Constructor_Default_IsUninitialized()
        {
            var data = new JsonData();

            Assert.That(data.GetJsonType(), Is.EqualTo(JsonType.None));
            Assert.That(data.ToString(), Is.EqualTo("Uninitialized JsonData"));
        }

        [Test]
        public void Constructor_UnsupportedObject_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new JsonData(new object()));
        }

        [Test]
        public void Constructor_KeyValuePairSyntax_BuildsObjectAndArray()
        {
            var data = new JsonData
            {
                ["name"] = "alpha",
                ["items"] = new JsonData { 1, 2 },
                ["nested"] = new JsonData { ["flag"] = true },
            };

            Assert.That((string)data["name"], Is.EqualTo("alpha"));
            Assert.That((int)data["items"][1], Is.EqualTo(2));
            Assert.That((bool)data["nested"]["flag"], Is.True);
        }

        #endregion

        #region Kind checks

        [Test]
        public void KindChecks_ReflectHeldValue()
        {
            var parsed = JsonMapper.ToObject("{\"i\":1,\"l\":9223372036854775807,\"d\":1.5,\"s\":\"x\",\"b\":true,\"o\":{},\"a\":[]}");

            Assert.That(parsed["i"].IsInt, Is.True);
            Assert.That(parsed["i"].IsLong, Is.False);
            Assert.That(parsed["l"].IsLong, Is.True);
            Assert.That(parsed["d"].IsDouble, Is.True);
            Assert.That(parsed["s"].IsString, Is.True);
            Assert.That(parsed["b"].IsBoolean, Is.True);
            Assert.That(parsed["o"].IsObject, Is.True);
            Assert.That(parsed["a"].IsArray, Is.True);
            Assert.That(parsed.IsObject, Is.True);
        }

        [Test]
        public void KindChecks_OperationsOnWrongKind_ThrowInvalidOperationException()
        {
            var scalar = new JsonData(1);
            var array = new JsonData { 1 };
            var obj = JsonMapper.ToObject("{\"a\":1}");

            Assert.Throws<InvalidOperationException>(() => _ = scalar.Count);
            Assert.Throws<InvalidOperationException>(() => _ = array.Keys);
            Assert.Throws<InvalidOperationException>(() => obj.Add(2));
            Assert.Throws<InvalidOperationException>(() => _ = array["a"]);
        }

        [Test]
        public void Count_ReflectsContainerSize()
        {
            Assert.That(JsonMapper.ToObject("{\"a\":1,\"b\":2}").Count, Is.EqualTo(2));
            Assert.That(JsonMapper.ToObject("[1,2,3]").Count, Is.EqualTo(3));
            Assert.That(JsonMapper.ToObject("{}").Count, Is.EqualTo(0));
        }

        [Test]
        public void Keys_PreserveInsertionOrder()
        {
            var data = JsonMapper.ToObject("{\"z\":1,\"a\":2,\"m\":3}");

            Assert.That(new List<string>(data.Keys), Is.EqualTo(new[] { "z", "a", "m" }));
        }

        [Test]
        public void ContainsKey_TrueForNullMemberAndFalseForMissing()
        {
            var data = JsonMapper.ToObject("{\"a\":null}");

            Assert.That(data.ContainsKey("a"), Is.True);
            Assert.That(data.ContainsKey("b"), Is.False);
        }

        #endregion

        #region Indexers

        [Test]
        public void Indexer_String_OnFreshInstance_BecomesObject()
        {
            var data = new JsonData { ["a"] = 1 };

            Assert.That(data.IsObject, Is.True);
            Assert.That((int)data["a"], Is.EqualTo(1));
        }

        [Test]
        public void Indexer_Int_OnFreshInstance_BecomesArray()
        {
            var data = new JsonData { 1, 2 };

            Assert.That(data.IsArray, Is.True);
            Assert.That((int)data[1], Is.EqualTo(2));
        }

        [Test]
        public void Indexer_Int_OnObject_AccessesMembersByPosition()
        {
            // 与上游一致：对象上的整数索引按插入顺序访问成员值，设置时保留键只替换值。
            var data = JsonMapper.ToObject("{\"a\":1,\"b\":2}");

            Assert.That((int)data[0], Is.EqualTo(1));
            data[1] = 9;
            Assert.That((int)data["b"], Is.EqualTo(9));
        }

        [Test]
        public void Indexer_String_OverwritesExistingMember()
        {
            var data = new JsonData { ["a"] = 1 };
            data["a"] = 2;

            Assert.That(data.Count, Is.EqualTo(1));
            Assert.That((int)data["a"], Is.EqualTo(2));
        }

        [Test]
        public void Indexer_Int_Set_ReplacesArrayElement()
        {
            var data = new JsonData { 1, 2 };
            data[1] = 9;

            Assert.That((int)data[1], Is.EqualTo(9));
        }

        [Test]
        public void Indexer_Nested_CreatesIntermediateObjects()
        {
            var data = new JsonData();
            data["a"] = new JsonData();
            data["a"]["b"] = 1;

            Assert.That((int)data["a"]["b"], Is.EqualTo(1));
        }

        [Test]
        public void Indexer_OutOfRange_Throws()
        {
            var data = new JsonData { 1 };

            Assert.Throws<ArgumentOutOfRangeException>(() => _ = data[5]);
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = data[-1]);
        }

        [Test]
        public void Indexer_MissingKey_ThrowsKeyNotFoundException()
        {
            var data = JsonMapper.ToObject("{\"a\":1}");

            Assert.Throws<KeyNotFoundException>(() => _ = data["missing"]);
        }

        [Test]
        public void Indexer_NullMember_ReadsAsNull()
        {
            var data = JsonMapper.ToObject("{\"a\":null}");

            Assert.That(data["a"], Is.Null);
        }

        #endregion

        #region Add / Remove / Clear / SetJsonType

        [Test]
        public void Add_ReturnsInsertionIndex()
        {
            var data = new JsonData();

            Assert.That(data.Add(1), Is.EqualTo(0));
            Assert.That(data.Add("x"), Is.EqualTo(1));
            Assert.That(data.Count, Is.EqualTo(2));
        }

        [Test]
        public void Remove_ByKey_RemovesMember()
        {
            var data = JsonMapper.ToObject("{\"a\":1,\"b\":2}");

            Assert.That(data.Remove("a"), Is.True);
            Assert.That(data.Count, Is.EqualTo(1));
            Assert.That(data.ContainsKey("a"), Is.False);
        }

        [Test]
        public void Remove_MissingKey_ThrowsKeyNotFoundException()
        {
            // 文档约定：对象模式下键不存在时抛出，而不是返回 false。
            var data = JsonMapper.ToObject("{\"a\":1}");

            Assert.Throws<KeyNotFoundException>(() => data.Remove("zz"));
        }

        [Test]
        public void Remove_NonStringKeyOnObject_ReturnsFalse()
        {
            var data = JsonMapper.ToObject("{\"a\":1}");

            Assert.That(data.Remove(5), Is.False, "对象上的非字符串键不是成员");
        }

        [Test]
        public void Remove_ByValue_RemovesMatchingArrayElement()
        {
            // 文档约定：数组模式下参数是要移除的元素值，不是下标。
            var data = new JsonData { 1, 2, 3 };

            Assert.That(data.Remove(2), Is.True);
            Assert.That(data.Count, Is.EqualTo(2));
            Assert.That((int)data[0], Is.EqualTo(1));
            Assert.That((int)data[1], Is.EqualTo(3));
            Assert.That(data.Remove(9), Is.False);
        }

        [Test]
        public void Clear_EmptiesContainerButKeepsKind()
        {
            var data = JsonMapper.ToObject("{\"a\":1}");
            data.Clear();

            Assert.That(data.Count, Is.EqualTo(0));
            Assert.That(data.GetJsonType(), Is.EqualTo(JsonType.Object));
        }

        [Test]
        public void SetJsonType_ReinitializesValue()
        {
            var data = new JsonData(5);
            data.SetJsonType(JsonType.Object);

            Assert.That(data.GetJsonType(), Is.EqualTo(JsonType.Object));
            Assert.That(data.Count, Is.EqualTo(0));
        }

        [Test]
        public void SetJsonType_SameKind_IsNoOp()
        {
            var data = new JsonData { ["a"] = 1 };
            data.SetJsonType(JsonType.Object);

            Assert.That(data.Count, Is.EqualTo(1));
        }

        #endregion

        #region Conversions

        [Test]
        public void Implicit_FromPrimitives_CreatesMatchingKinds()
        {
            JsonData boolean = true;
            JsonData intValue = 1;
            JsonData longValue = 1L;
            JsonData doubleValue = 1.5;
            JsonData stringValue = "s";

            Assert.That(boolean.IsBoolean, Is.True);
            Assert.That(intValue.IsInt, Is.True);
            Assert.That(longValue.IsLong, Is.True);
            Assert.That(doubleValue.IsDouble, Is.True);
            Assert.That(stringValue.IsString, Is.True);
        }

        [Test]
        public void Explicit_ToPrimitives_ReturnsHeldValue()
        {
            Assert.That((bool)new JsonData(true), Is.True);
            Assert.That((int)new JsonData(1), Is.EqualTo(1));
            Assert.That((long)new JsonData(1L), Is.EqualTo(1L));
            Assert.That((double)new JsonData(1.5), Is.EqualTo(1.5));
            Assert.That((string)new JsonData("s"), Is.EqualTo("s"));
        }

        [Test]
        public void Explicit_IntFromLongInRange_Succeeds()
        {
            Assert.That((int)new JsonData(int.MaxValue), Is.EqualTo(int.MaxValue));
            Assert.That((int)JsonMapper.ToObject("{\"n\":2147483647}")["n"], Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void Explicit_IntFromLongOutOfRange_ThrowsOverflow()
        {
            // 1.2.6 起 Int64 → Int32 改为 checked，不能像上游那样静默回绕。
            Assert.Throws<OverflowException>(() => _ = (int)new JsonData(long.MaxValue));
        }

        [Test]
        public void Explicit_LongFromInt_Succeeds()
        {
            Assert.That((long)new JsonData(1), Is.EqualTo(1L));
        }

        [Test]
        public void Explicit_KindMismatch_ThrowsInvalidCast()
        {
            Assert.Throws<InvalidCastException>(() => _ = (int)JsonMapper.ToObject("{\"n\":1.0}")["n"]);
            Assert.Throws<InvalidCastException>(() => _ = (double)new JsonData(1));
            Assert.Throws<InvalidCastException>(() => _ = (string)new JsonData(1));
            Assert.Throws<InvalidCastException>(() => _ = (bool)new JsonData(1));
            Assert.Throws<InvalidCastException>(() => _ = (int)new JsonData("1"));
        }

        #endregion

        #region Equality

        [Test]
        public void Equals_Scalars_ComparesValueAndKind()
        {
            Assert.That(new JsonData(1).Equals(new JsonData(1)), Is.True);
            Assert.That(new JsonData(1).Equals(new JsonData(2)), Is.False);
            Assert.That(new JsonData("a").Equals(new JsonData("a")), Is.True);
            Assert.That(new JsonData(1).Equals(new JsonData(1.0)), Is.False, "整数与浮点是不同种类");
            Assert.That(new JsonData(1).Equals(null), Is.False);
            Assert.That(new JsonData().Equals(new JsonData()), Is.True);
        }

        [Test]
        public void Equals_IntAndLong_WithinIntRange_AreEqual()
        {
            Assert.That(new JsonData(1).Equals(new JsonData(1L)), Is.True);
            Assert.That(new JsonData(1L).Equals(new JsonData(1)), Is.True);
        }

        [Test]
        public void Equals_IntAndLong_OutsideIntRange_AreNotEqual()
        {
            Assert.That(new JsonData(1).Equals(new JsonData(long.MaxValue)), Is.False);
            Assert.That(new JsonData(long.MaxValue).Equals(new JsonData(1)), Is.False);
        }

        [Test]
        public void Equals_Objects_IgnoresMemberOrder()
        {
            var left = JsonMapper.ToObject("{\"a\":1,\"b\":[1,{\"c\":null}]}");
            var right = JsonMapper.ToObject("{\"b\":[1,{\"c\":null}],\"a\":1}");

            Assert.That(left.Equals(right), Is.True);
            Assert.That(JsonMapper.ToObject("{\"a\":1}").Equals(JsonMapper.ToObject("{\"a\":2}")), Is.False);
            Assert.That(JsonMapper.ToObject("{\"a\":1}").Equals(JsonMapper.ToObject("{\"a\":1,\"b\":2}")), Is.False);
            Assert.That(JsonMapper.ToObject("{\"a\":1}").Equals(JsonMapper.ToObject("{\"b\":1}")), Is.False);
        }

        [Test]
        public void Equals_Arrays_ComparesElementsByOrder()
        {
            Assert.That(JsonMapper.ToObject("[1,[2,3]]").Equals(JsonMapper.ToObject("[1,[2,3]]")), Is.True);
            Assert.That(JsonMapper.ToObject("[1,2]").Equals(JsonMapper.ToObject("[2,1]")), Is.False);
            Assert.That(JsonMapper.ToObject("[1]").Equals(JsonMapper.ToObject("[1,2]")), Is.False);
        }

        [Test]
        public void Equals_NullMembers_AreComparedWithoutThrowing()
        {
            // JSON null 在容器里以 null 引用表示，比较时不能对它调用 Equals。
            var left = JsonMapper.ToObject("{\"a\":[1,{\"b\":null}],\"c\":null}");
            var right = JsonMapper.ToObject("{\"c\":null,\"a\":[1,{\"b\":null}]}");

            Assert.That(left.Equals(right), Is.True);
            Assert.That(JsonMapper.ToObject("{\"a\":null}").Equals(JsonMapper.ToObject("{\"a\":1}")), Is.False);
            Assert.That(JsonMapper.ToObject("[null]").Equals(JsonMapper.ToObject("[1]")), Is.False);
        }

        #endregion

        #region Serialization

        [Test]
        public void ToJson_ProducesIndentedMultilineText()
        {
            var text = JsonMapper.ToObject("{\"a\":[1,2]}").ToJson();

            Assert.That(text, Does.Contain("\n"));
            Assert.That(text, Does.Contain("    \"a\" : ["));
            Assert.That(text, Does.Contain("        1"));
        }

        [Test]
        public void ToJson_RoundTripsThroughParser()
        {
            var original = JsonMapper.ToObject("{\"a\":[1,{\"b\":\"x\"}],\"c\":null}");

            Assert.That(JsonMapper.ToObject(original.ToJson()).Equals(original), Is.True);
        }

        [Test]
        public void ToJson_UninitializedInstance_IsEmpty()
        {
            Assert.That(new JsonData().ToJson(), Is.EqualTo(string.Empty));
        }

        [Test]
        public void ToJson_Writer_FollowsWriterFormatting()
        {
            var writer = new JsonWriter { PrettyPrint = false };
            JsonMapper.ToObject("{\"a\":[1,2]}").ToJson(writer);

            Assert.That(writer.ToString(), Is.EqualTo("{\"a\":[1,2]}"));
        }

        [Test]
        public void ToJson_AfterMutation_ReflectsChange()
        {
            var data = new JsonData { ["a"] = 1 };
            var before = data.ToJson();
            data["a"] = 2;

            Assert.That(data.ToJson(), Is.Not.EqualTo(before));
            Assert.That(data.ToJson(), Does.Contain("2"));
        }

        [Test]
        public void ToString_DescribesContainerKinds()
        {
            Assert.That(JsonMapper.ToObject("[1]").ToString(), Is.EqualTo("JsonData array"));
            Assert.That(JsonMapper.ToObject("{}").ToString(), Is.EqualTo("JsonData object"));
            Assert.That(new JsonData(1).ToString(), Is.EqualTo("1"));
            Assert.That(new JsonData(true).ToString(), Is.EqualTo("True"));
            Assert.That(new JsonData("x").ToString(), Is.EqualTo("x"));
        }

        #endregion
    }
}
