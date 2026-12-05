using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Stage-owned, camera-facing team chevrons. Never adds renderers to a top.</summary>
    internal sealed class TopTeamMarkers : MonoBehaviour
    {
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GainId = Shader.PropertyToID("_Gain");
        static readonly Color LocalTint = new Color(.19f, .94f, 1f);
        static readonly Color RivalTint = new Color(1f, .72f, .25f);
        Camera _camera;
        readonly Transform[] _tops = new Transform[2];
        readonly Transform[] _nodes = new Transform[2];
        readonly MeshFilter[] _filters = new MeshFilter[2];
        readonly MeshRenderer[] _renderers = new MeshRenderer[2];
        readonly float[] _radii = new float[2];
        readonly bool[] _visible = new bool[2];
        readonly Vector3[] _anchors = new Vector3[2];
        readonly float[] _widths = new float[2];
        Mesh _single, _double;
        Material _local, _rival;
        float _clock;
        int _localSlot;

        /// <summary>Initialize once per stage. Radii are in render-world units.</summary>
        public void Initialize(Camera camera, Transform topA, Transform topB, float worldRadiusA, float worldRadiusB)
        {
            if (_single) return;
            _camera = camera;
            _tops[0] = topA;
            _tops[1] = topB;
            _radii[0] = Mathf.Max(.08f, worldRadiusA);
            _radii[1] = Mathf.Max(.08f, worldRadiusB);
            var shader = Resources.Load<Shader>("BCSTeamChevron");
            // The original surface rings remain the fallback if the shader is unavailable.
            if (!shader || !shader.isSupported) return;
            _single = BuildMesh(false);
            _double = BuildMesh(true);
            _local = CreateMaterial(shader, LocalTint, "Local cyan chevron");
            _rival = CreateMaterial(shader, RivalTint, "Rival amber double chevron");
            for (int i = 0; i < 2; i++)
            {
                var node = new GameObject(i == 0 ? "Slot A floating chevron" : "Slot B floating chevron",
                    typeof(MeshFilter), typeof(MeshRenderer));
                node.transform.SetParent(transform, false);
                _nodes[i] = node.transform;
                _filters[i] = node.GetComponent<MeshFilter>();
                var renderer = node.GetComponent<MeshRenderer>();
                _renderers[i] = renderer;
                renderer.enabled = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            SetLocalSlot(_localSlot);
        }

        static Material CreateMaterial(Shader shader, Color tint, string label)
        {
            var material = new Material(shader) { name = label };
            material.SetColor(TintId, tint);
            material.SetFloat(GainId, 1.4f);
            return material;
        }

        /// <summary>Remap both color and silhouette when a network guest is slot B.</summary>
        public void SetLocalSlot(int slot)
        {
            _localSlot = slot == 1 ? 1 : 0;
            if (!_single) return;
            for (int i = 0; i < 2; i++)
            {
                bool local = i == _localSlot;
                _filters[i].sharedMesh = local ? _single : _double;
                _renderers[i].sharedMaterial = local ? _local : _rival;
            }
        }

        /// <summary>Mirror the authoritative presentation visibility, independent of the ground rings.</summary>
        public void SetVisibility(bool a, bool b)
        {
            _visible[0] = a;
            _visible[1] = b;
            for (int i = 0; i < 2; i++)
                if (_renderers[i]) _renderers[i].enabled = _visible[i] && _tops[i] && _camera;
        }

        // Size tracks distance gently, with radius-based limits that prevent huge
        // markers in wide shots and preserve the silhouette in close shots.
        public static float ResolveWidth(float radius, float unitsPerViewportHeight)
        {
            radius = Mathf.Max(.08f, radius);
            return Mathf.Clamp(unitsPerViewportHeight * .029f, radius * .58f, radius * 1.28f);
        }

        /// <summary>Call after camera framing. Static mode removes all autonomous animation.</summary>
        public void Tick(float unscaledDeltaTime, bool staticMotion)
        {
            if (!_single || !_camera) return;
            if (!staticMotion)
                _clock = Mathf.Repeat(_clock + Mathf.Clamp(unscaledDeltaTime, 0f, .1f), 4f);
            else
                _clock = 0f;
            float gain = staticMotion ? 1.4f : 1.4f + .10f * Mathf.Sin(_clock * Mathf.PI * .5f);
            _local.SetFloat(GainId, gain);
            _rival.SetFloat(GainId, gain);
            var view = _camera.transform;
            for (int i = 0; i < 2; i++)
            {
                if (!_visible[i] || !_tops[i])
                {
                    _renderers[i].enabled = false;
                    continue;
                }
                var topPosition = _tops[i].position;
                float depth = Vector3.Dot(topPosition - view.position, view.forward);
                bool inFront = depth > _camera.nearClipPlane;
                _renderers[i].enabled = inFront;
                if (!inFront) continue;
                float viewHeight = _camera.orthographic ? _camera.orthographicSize * 2f :
                    2f * depth * Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad);
                float width = ResolveWidth(_radii[i], viewHeight);
                _widths[i] = width;
                // Offset in the image plane, above the entire top and away from its spin.
                _anchors[i] = topPosition + view.up * (_radii[i] * 1.32f + width * .68f);
            }
            if (_visible[0] && _visible[1] && _renderers[0].enabled && _renderers[1].enabled)
            {
                // At contact, separate the upper marker gradually in a stable slot
                // order so both remain readable without moving either top.
                Vector3 delta = _anchors[1] - _anchors[0];
                float width = Mathf.Max(_widths[0], _widths[1]);
                float dx = Mathf.Abs(Vector3.Dot(delta, view.right));
                float dy = Vector3.Dot(delta, view.up);
                float overlap = Mathf.Clamp01(1f - dx / (width * 1.15f));
                if (Mathf.Abs(dy) < width * 1.25f)
                    _anchors[1] += view.up * Mathf.Max(0f, width * 1.25f - dy) * overlap *
                        Mathf.Clamp01(1f - Mathf.Abs(dy) / (width * 1.25f));
            }
            for (int i = 0; i < 2; i++)
            {
                if (!_visible[i] || !_tops[i] || !_renderers[i].enabled) continue;
                _nodes[i].SetPositionAndRotation(_anchors[i], view.rotation);
                _nodes[i].localScale = Vector3.one * _widths[i];
            }
        }

        static Mesh BuildMesh(bool rival)
        {
            var vertices = new List<Vector3>(36);
            var colors = new List<Color>(36);
            var triangles = new List<int>(72);
            // Paint a subdued halo, a dark silhouette, then the emissive core.
            // The local has one arrow; the rival has two compact stacked arrows.
            int count = rival ? 2 : 1;
            for (int layer = 0; layer < 3; layer++)
            {
                float scale = layer == 0 ? 1.24f : layer == 1 ? 1.13f : 1f;
                Color color = layer == 0 ? new Color(.8f, .8f, .8f, .16f) :
                    layer == 1 ? new Color(.018f, .018f, .018f, .96f) : Color.white;
                for (int arrow = 0; arrow < count; arrow++)
                {
                    float offset = rival ? (arrow == 0 ? .23f : -.23f) : 0f;
                    float height = rival ? .58f : 1f;
                    int start = vertices.Count;
                    AddVertex(-.5f, .24f); AddVertex(0f, -.13f); AddVertex(.5f, .24f);
                    AddVertex(.5f, .04f); AddVertex(0f, -.36f); AddVertex(-.5f, .04f);
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 5);
                    triangles.Add(start + 1); triangles.Add(start + 4); triangles.Add(start + 5);
                    triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 4);
                    triangles.Add(start + 2); triangles.Add(start + 3); triangles.Add(start + 4);
                    void AddVertex(float x, float y)
                    {
                        vertices.Add(new Vector3(x * scale, (y * scale) * height + offset, 0f));
                        colors.Add(color);
                    }
                }
            }
            var mesh = new Mesh { name = rival ? "Double team chevron" : "Single team chevron" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            Release(_single);
            Release(_double);
            Release(_local);
            Release(_rival);
        }

        static void Release(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }
    }
}
