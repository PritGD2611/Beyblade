using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class PreviewStudioAssetTests
    {
        [Test]
        public void StudioShaderAndProfileArePackaged()
        {
            var shader = Resources.Load<Shader>("BCSPreviewStudio");
            Assert.NotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var type = Type.GetType("BeybladeCombat.Vfx.PreviewStudioProfile, Assembly-CSharp", true);
            Assert.NotNull(Resources.Load("Vfx/PreviewStudioProfile", type));
        }

        [TestCase("HexSkirt", 72, 108)]
        [TestCase("HexTrace", 24, 36)]
        public void HexGeometryStaysWithinExistingFramingEnvelope(string method, int vertices, int indices)
        {
            var type = Type.GetType("BeybladeCombat.Vfx.PreviewStudioVfx, Assembly-CSharp", true);
            var mesh = (Mesh)type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
            try
            {
                Assert.That(mesh.vertexCount, Is.EqualTo(vertices));
                Assert.That(mesh.triangles.Length, Is.EqualTo(indices));
                Assert.That(mesh.bounds.min.y, Is.GreaterThanOrEqualTo(0f));
                Assert.That(mesh.bounds.max.y, Is.LessThan(.12f));
                var e = mesh.bounds.extents;
                Assert.That(Mathf.Sqrt(e.x*e.x+e.z*e.z), Is.LessThan(1.707f));
                foreach (int index in mesh.triangles)
                    Assert.That(index, Is.InRange(0, mesh.vertexCount-1));
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
