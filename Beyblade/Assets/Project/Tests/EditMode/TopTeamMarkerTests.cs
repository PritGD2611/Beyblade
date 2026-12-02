using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class TopTeamMarkerTests
    {
        static Type MarkerType => Type.GetType("BeybladeCombat.Vfx.TopTeamMarkers, Assembly-CSharp", true);

        [Test]
        public void ChevronShaderIsIncludedAndImportable()
        {
            var shader = Resources.Load<Shader>("BCSTeamChevron");
            Assert.NotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }

        [Test]
        public void WidthIncreasesWithDistanceButRemainsBoundedByTopRadius()
        {
            var method = MarkerType.GetMethod("ResolveWidth");
            float Width(float height) => (float)method.Invoke(null, new object[] { .4f, height });
            Assert.That(Width(.1f), Is.EqualTo(.232f).Within(.0001f));
            Assert.That(Width(10f), Is.GreaterThan(Width(8f)));
            Assert.That(Width(100f), Is.EqualTo(.512f).Within(.0001f));
        }

        [Test]
        public void RoleMeshUsesOneOrTwoDistinctArrowsWithValidTriangleIndices()
        {
            var method = MarkerType.GetMethod("BuildMesh", BindingFlags.NonPublic | BindingFlags.Static);
            var single = (Mesh)method.Invoke(null, new object[] { false });
            var rival = (Mesh)method.Invoke(null, new object[] { true });
            try
            {
                Assert.AreEqual(single.vertexCount * 2, rival.vertexCount);
                Assert.AreEqual(single.triangles.Length * 2, rival.triangles.Length);
                foreach (var mesh in new[] { single, rival })
                {
                    Assert.AreEqual(mesh.vertexCount, mesh.colors.Length);
                    foreach (int index in mesh.triangles)
                        Assert.That(index, Is.InRange(0, mesh.vertexCount - 1));
                    Assert.That(mesh.bounds.size.x, Is.InRange(1f, 1.3f));
                }
                var points = rival.vertices;
                // Last 12 vertices are the two solid arrow cores. They must
                // remain vertically separated rather than merging at contact.
                float upperMin = float.PositiveInfinity;
                float lowerMax = float.NegativeInfinity;
                for (int i = points.Length - 12; i < points.Length - 6; i++)
                    upperMin = Mathf.Min(upperMin, points[i].y);
                for (int i = points.Length - 6; i < points.Length; i++)
                    lowerMax = Mathf.Max(lowerMax, points[i].y);
                Assert.Greater(upperMin, lowerMax);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(single);
                UnityEngine.Object.DestroyImmediate(rival);
            }
        }

        [Test]
        public void StageOwnsMarkersAndLocalSlotSwapChangesShapeWithoutTopChildren()
        {
            var shader = Resources.Load<Shader>("BCSTeamChevron");
            Assume.That(shader && shader.isSupported, "Graphics device required");
            var stage = new GameObject("Test stage");
            var a = new GameObject("A");
            var b = new GameObject("B");
            var cameraObject = new GameObject("Test camera", typeof(Camera));
            a.transform.SetParent(stage.transform);
            b.transform.SetParent(stage.transform);
            cameraObject.transform.position = new Vector3(0, 2, -6);
            cameraObject.transform.LookAt(Vector3.zero);
            try
            {
                var component = stage.AddComponent(MarkerType);
                void Call(string name, params object[] args) => MarkerType.GetMethod(name).Invoke(component, args);
                Call("Initialize", cameraObject.GetComponent<Camera>(), a.transform, b.transform, .3f, .3f);
                var markerA = stage.transform.Find("Slot A floating chevron");
                var markerB = stage.transform.Find("Slot B floating chevron");
                Assert.NotNull(markerA);
                Assert.NotNull(markerB);
                Assert.AreEqual(0, a.GetComponentsInChildren<Renderer>(true).Length);
                Assert.AreEqual(0, b.GetComponentsInChildren<Renderer>(true).Length);
                var filterA = markerA.GetComponent<MeshFilter>();
                var filterB = markerB.GetComponent<MeshFilter>();
                var originalA = filterA.sharedMesh;
                var originalB = filterB.sharedMesh;
                Call("SetLocalSlot", 1);
                Assert.AreSame(originalB, filterA.sharedMesh);
                Assert.AreSame(originalA, filterB.sharedMesh);
                Call("SetVisibility", true, true);
                Call("Tick", .1f, true);
                Vector3 first = markerB.position;
                Call("Tick", .1f, true);
                Assert.AreEqual(first, markerB.position);
                Assert.That(Vector3.Distance(markerA.position, markerB.position), Is.GreaterThan(.01f));
                Call("SetVisibility", false, true);
                Assert.IsFalse(markerA.GetComponent<Renderer>().enabled);
                Assert.IsTrue(markerB.GetComponent<Renderer>().enabled);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stage);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
