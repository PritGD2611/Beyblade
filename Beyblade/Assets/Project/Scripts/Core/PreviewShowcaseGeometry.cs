using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat
{
    // Preview-only geometry: never instantiate an authored prefab's cameras, scripts,
    // colliders or audio sources. All shipped equipment and pedestal FBXs are static meshes.
    internal static class PreviewShowcaseGeometry
    {
        public const int ObjectLayer = 31;
        public const uint LightLayer = 2u;

        public static Transform CopyMeshes(GameObject source, Transform parent)
        {
            if (!source) return null;
            return CopyNode(source.transform, parent);
        }

        private static Transform CopyNode(Transform source, Transform parent)
        {
            var node = new GameObject(source.name).transform;
            node.gameObject.layer = ObjectLayer;
            node.SetParent(parent, false);
            node.localPosition = source.localPosition;
            node.localRotation = source.localRotation;
            node.localScale = source.localScale;
            var mesh = source.GetComponent<MeshFilter>();
            var renderer = source.GetComponent<MeshRenderer>();
            if (mesh && mesh.sharedMesh && renderer && renderer.enabled)
            {
                node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var copy = node.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                Configure(copy);
            }
            for (int i = 0; i < source.childCount; i++)
            {
                var child = source.GetChild(i);
                if (child.gameObject.activeSelf) CopyNode(child, node);
            }
            return node;
        }

        public static void Configure(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.renderingLayerMask = LightLayer;
        }

        public static bool TryBounds(Transform reference, Transform model, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var local = filter.sharedMesh.bounds;
                var matrix = reference.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var p = matrix.MultiplyPoint3x4(local.center +
                        Vector3.Scale(local.extents, new Vector3(x, y, z)));
                    if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z)) continue;
                    if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return found;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        // The metadata is a radial envelope about the authored origin, not about
        // the AABB centre. Reject gross unit mismatches, but allow diagonal lobes.
        public static bool ValidAuthoredRadius(float radius, Bounds bounds)
        {
            if (!Finite(radius) || radius < .00001f) return false;
            float axis = Mathf.Max(Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x)),
                Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z)));
            return Finite(axis) && axis > .00001f && radius >= axis * .5f && radius <= axis * 2f;
        }

        // Bounded, original studio environment. Generate once per preview component;
        // broad directional softboxes are deliberately low-frequency so ordinary
        // mip filtering is adequate as an approximate roughness response.
        public static Cubemap StudioEnvironment()
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBA32, true)
            {
                name = "Preview studio environment", filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Vector3 key = new Vector3(-.7f, 1f, -.8f).normalized;
            Vector3 rim = new Vector3(.8f, .65f, .9f).normalized;
            Vector3 fill = new Vector3(.9f, .25f, -.8f).normalized;
            var pixels = new Color[size * size];
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) * 2f / size - 1f;
                    float v = (y + .5f) * 2f / size - 1f;
                    Vector3 d;
                    switch ((CubemapFace)face)
                    {
                        case CubemapFace.PositiveX: d = new Vector3(1, v, -u); break;
                        case CubemapFace.NegativeX: d = new Vector3(-1, v, u); break;
                        case CubemapFace.PositiveY: d = new Vector3(u, 1, -v); break;
                        case CubemapFace.NegativeY: d = new Vector3(u, -1, v); break;
                        case CubemapFace.PositiveZ: d = new Vector3(u, v, 1); break;
                        default: d = new Vector3(-u, v, -1); break;
                    }
                    d.Normalize();
                    float k = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, key)), 12f);
                    float r = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, rim)), 18f);
                    float f = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, fill)), 8f);
                    float ceiling = Mathf.Max(0, d.y) * .12f;
                    Color c = new Color(.055f + ceiling, .075f + ceiling, .12f + ceiling)
                        + new Color(.88f, .93f, 1f) * k
                        + new Color(.18f, .56f, .92f) * r
                        + new Color(.70f, .44f, .24f) * f;
                    pixels[y * size + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1);
                }
                cube.SetPixels(pixels, (CubemapFace)face);
            }
            cube.Apply(true, true);
            return cube;
        }

        // Axis-aligned bound that encloses every yaw, including a model with an off-centre authored pivot.
        public static Bounds SweptBounds(Bounds centered, Vector3 offset, float hover)
        {
            float x = Mathf.Max(Mathf.Abs(centered.min.x), Mathf.Abs(centered.max.x));
            float z = Mathf.Max(Mathf.Abs(centered.min.z), Mathf.Abs(centered.max.z));
            float radius = Mathf.Sqrt(x * x + z * z);
            return new Bounds(centered.center + offset,
                new Vector3(radius * 2, centered.size.y + 2 * hover, radius * 2));
        }

        // Project all eight corners; aspect is the actual render target, not the screen aspect.
        public static float OrthographicSize(Bounds bounds, Quaternion rotation, float aspect, float padding)
        {
            Quaternion inverse = Quaternion.Inverse(rotation);
            float halfWidth = 0, halfHeight = 0;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var p = inverse * Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(p.x));
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(p.y));
            }
            return Mathf.Max(.1f, Mathf.Max(halfHeight, halfWidth / Mathf.Max(.1f, aspect)) * padding);
        }

        // Solid annular segments, with separate surface vertices for clean normals.
        // An inner radius of zero creates a solid disc. No colliders or primitive assets.
        public static Mesh Annulus(float outer, float inner, float height, int segments, float coverage)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int arcSteps = 12;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3);
            }
            Vector3 P(float r, float angle, float y) =>
                new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
            float step = Mathf.PI * 2 / segments;
            for (int s = 0; s < segments; s++)
            {
                float begin = s * step, end = begin + step * coverage;
                for (int i = 0; i < arcSteps; i++)
                {
                    float a = Mathf.Lerp(begin, end, i / (float)arcSteps);
                    float b = Mathf.Lerp(begin, end, (i + 1f) / arcSteps);
                    var oa = P(outer, a, 0); var ob = P(outer, b, 0);
                    var ia = P(inner, a, 0); var ib = P(inner, b, 0);
                    var ta = oa + Vector3.up * height; var tb = ob + Vector3.up * height;
                    var ti = ia + Vector3.up * height; var tj = ib + Vector3.up * height;
                    Quad(ti, tj, tb, ta); // top
                    Quad(oa, ob, ib, ia); // bottom
                    Quad(oa, ta, tb, ob); // outer wall
                    if (inner > 0) Quad(ia, ib, tj, ti);
                }
                if (coverage < .999f)
                {
                    var oa = P(outer, begin, 0); var ia = P(inner, begin, 0);
                    Quad(ia, ia + Vector3.up * height, oa + Vector3.up * height, oa);
                    oa = P(outer, end, 0); ia = P(inner, end, 0);
                    Quad(oa, oa + Vector3.up * height, ia + Vector3.up * height, ia);
                }
            }
            var mesh = new Mesh { name = "Preview annulus" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
