using System;
using System.Collections.Generic;
using System.Reflection;
using GameFrameX.LitJSON.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace GameFrameX.LitJSON.Tests
{
    /// <summary>
    /// <see cref="UnityTypeBindings" /> 注册的 UnityEngine 类型导出器与 <see cref="Type" /> 导入器。
    /// </summary>
    internal class UnityTypeBindingTests
    {
        [SetUp]
        public void SetUp()
        {
            // 导出器表是进程级的，其它测试可能调用过 UnregisterExporters；这里强制重新注册，保证顺序无关。
            typeof(UnityTypeBindings).GetField("_registered", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
            UnityTypeBindings.Register();
        }

        [Test]
        public void Register_IsIdempotent()
        {
            UnityTypeBindings.Register();

            Assert.That(JsonMapper.ToJson(new Vector2(1, 2)), Is.EqualTo("{\"x\":1,\"y\":2}"));
        }

        [Test]
        public void ToJson_Vector2_WritesXY()
        {
            Assert.That(JsonMapper.ToJson(new Vector2(1, 2)), Is.EqualTo("{\"x\":1,\"y\":2}"));
        }

        [Test]
        public void ToJson_Vector3_WritesXYZ()
        {
            Assert.That(JsonMapper.ToJson(new Vector3(1.5f, -2f, 3f)), Is.EqualTo("{\"x\":1.5,\"y\":-2,\"z\":3}"));
        }

        [Test]
        public void ToJson_Vector4_WritesXYZW()
        {
            Assert.That(JsonMapper.ToJson(new Vector4(1, 2, 3, 4)), Is.EqualTo("{\"x\":1,\"y\":2,\"z\":3,\"w\":4}"));
        }

        [Test]
        public void ToJson_Quaternion_WritesXYZW()
        {
            Assert.That(JsonMapper.ToJson(new Quaternion(0, 0, 0, 1)), Is.EqualTo("{\"x\":0,\"y\":0,\"z\":0,\"w\":1}"));
        }

        [Test]
        public void ToJson_Color_WritesRGBA()
        {
            Assert.That(JsonMapper.ToJson(new Color(0.1f, 0.2f, 0.3f, 1f)), Is.EqualTo("{\"r\":0.1,\"g\":0.2,\"b\":0.3,\"a\":1}"));
        }

        [Test]
        public void ToJson_Color32_WritesRGBA()
        {
            Assert.That(JsonMapper.ToJson(new Color32(1, 2, 3, 4)), Is.EqualTo("{\"r\":1,\"g\":2,\"b\":3,\"a\":4}"));
        }

        [Test]
        public void ToJson_Bounds_WritesCenterAndSize()
        {
            var bounds = new Bounds(new Vector3(0, 0, 0), new Vector3(1, 2, 3));

            Assert.That(JsonMapper.ToJson(bounds), Is.EqualTo("{\"center\":{\"x\":0,\"y\":0,\"z\":0},\"size\":{\"x\":1,\"y\":2,\"z\":3}}"));
        }

        [Test]
        public void ToJson_Rect_WritesPositionAndSize()
        {
            Assert.That(JsonMapper.ToJson(new Rect(1, 2, 3, 4)), Is.EqualTo("{\"x\":1,\"y\":2,\"width\":3,\"height\":4}"));
        }

        [Test]
        public void ToJson_UnityTypesInsideDto_AreNested()
        {
            var json = JsonMapper.ToJson(new Dictionary<string, object> { ["position"] = new Vector3(1, 2, 3), ["tint"] = new Color(1, 1, 1, 1) });

            Assert.That(json, Is.EqualTo("{\"position\":{\"x\":1,\"y\":2,\"z\":3},\"tint\":{\"r\":1,\"g\":1,\"b\":1,\"a\":1}}"));
        }

        [Test]
        public void ToJson_Type_WritesFullName()
        {
            Assert.That(JsonMapper.ToJson(new Dictionary<string, object> { ["t"] = typeof(string) }), Is.EqualTo("{\"t\":\"System.String\"}"));
        }

        [Test]
        public void ToObject_Type_ReadsFromFullName()
        {
            var data = JsonMapper.ToObject<Dictionary<string, Type>>("{\"t\":\"System.String\"}");

            Assert.That(data["t"], Is.EqualTo(typeof(string)));
        }

        [Test]
        public void ToObject_Vector_UsesPublicSetters()
        {
            var data = JsonMapper.ToObject<Dictionary<string, Vector2>>("{\"v\":{\"x\":1.0,\"y\":2.0}}");

            Assert.That(data["v"], Is.EqualTo(new Vector2(1f, 2f)));
        }

        [Test]
        public void ToJson_NaNVector_ThrowsInsteadOfEmittingInvalidJson()
        {
            Assert.That(() => JsonMapper.ToJson(new Vector2(float.NaN, 0)), Throws.TypeOf<JsonException>());
        }
    }
}
