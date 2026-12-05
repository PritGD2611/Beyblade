using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Fixed studio meshes reused across equipment changes; all renderers are private stage siblings.</summary>
    internal sealed class PreviewStudioVfx
    {
        internal const int OrbitCount = 16;
        internal const int BurstCount = 12;
        PreviewStudioProfile.Tuning _tuning;
        readonly Mesh[] _meshes = new Mesh[4];
        // Alternate particle batches are created only once per tier, on demand.
        readonly Mesh[] _orbitVariants = new Mesh[4], _burstVariants = new Mesh[4];
        readonly Material[] _materials = new Material[4];
        readonly MeshRenderer[] _renderers = new MeshRenderer[4];
        readonly MeshFilter[] _filters = new MeshFilter[4];
        Transform _orbit, _burst;
        float _clock, _swap;
        Color _tint;
        bool _contrast;
        bool _swapEnabled;
        public float SwapRemaining => _swap;

        public void Build(Transform stage, Color accent)
        {
            ClearStage();
            _tuning = PreviewStudioProfile.Resolve();
            var shader = Resources.Load<Shader>("BCSPreviewStudio");
            if (!shader || !shader.isSupported) return;
            _tint = ResolveTint(accent);
            // Each mesh remains within the existing pedestal/assembly framing envelope.
            Add(stage, shader, 0, "Studio reflection approximation", MakeDisc);
            Add(stage, shader, 1, "Studio soft light cone", MakeCone);
            _orbit = Add(stage, shader, 2, "Studio orbit motes", () => MakeMotes(OrbitCount, false));
            _burst = Add(stage, shader, 3, "Studio equipment swap burst", () => MakeMotes(BurstCount, true));
            SetContrast(_contrast);
            ApplyQuality();
            Tick(0f, true);
        }

        Transform Add(Transform parent, Shader shader, int index, string name, System.Func<Mesh> factory)
        {
            if (!_meshes[index])
            {
                _meshes[index] = factory();
                _meshes[index].name = name;
                _meshes[index].UploadMeshData(true);
            }
            if (!_materials[index])
            {
                _materials[index] = new Material(shader) { name = name };
                _materials[index].SetFloat("_Mode", index);
            }
            var node = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            node.layer = PreviewShowcaseGeometry.ObjectLayer;
            node.transform.SetParent(parent, false);
            var filter = node.GetComponent<MeshFilter>();
            filter.sharedMesh = _meshes[index];
            _filters[index] = filter;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[index];
            PreviewShowcaseGeometry.Configure(renderer);
            renderer.forceRenderingOff = true;
            _renderers[index] = renderer;
            return node.transform;
        }

        static Color ResolveTint(Color accent)
        {
            if (float.IsNaN(accent.r) || float.IsInfinity(accent.r) ||
                float.IsNaN(accent.g) || float.IsInfinity(accent.g) ||
                float.IsNaN(accent.b) || float.IsInfinity(accent.b))
                return new Color(.20f, .72f, 1f);
            var cyan = new Color(.20f, .72f, 1f);
            return Color.Lerp(cyan, new Color(Mathf.Clamp01(accent.r), Mathf.Clamp01(accent.g),
                Mathf.Clamp01(accent.b)), .72f);
        }

        public void SetContrast(bool value)
        {
            _contrast = value;
            for (int i = 0; i < _materials.Length; i++)
                if (_materials[i])
                    _materials[i].SetColor("_Tint", Color.Lerp(_tint, Color.white, value ? .28f : .08f));
            if (value) ClearSwap();
            ApplyGains();
        }

        public void ApplyQuality()
        {
            if (!_orbit || !_burst) return;
            int tier = (int)VfxQualitySettings.Tier;
            int orbitCount = VfxQualitySettings.Budget(4, 8, OrbitCount, 24);
            int burstCount = VfxQualitySettings.Budget(0, 6, BurstCount, 18);
            _filters[2].sharedMesh = SelectBatch(_orbitVariants, _meshes[2], tier, orbitCount, false);
            if (burstCount > 0)
                _filters[3].sharedMesh = SelectBatch(_burstVariants, _meshes[3], tier, burstCount, true);
            _swapEnabled = burstCount > 0;
            _renderers[1].enabled = tier >= (int)VfxQualityTier.High;
            _renderers[0].enabled = VfxQualitySettings.Tier != VfxQualityTier.Low;
            // Tier changes cancel a running swap so its old budget never leaks
            // into the newly selected presentation.
            ClearSwap();
            ApplyGains();
        }

        static Mesh SelectBatch(Mesh[] variants, Mesh baseline, int tier, int count, bool burst)
        {
            if (tier == (int)VfxQualityTier.High) return baseline;
            if (!variants[tier])
            {
                var mesh = MakeMotes(count, burst);
                mesh.name = burst ? "Studio tier swap batch" : "Studio tier orbit batch";
                mesh.UploadMeshData(true);
                variants[tier] = mesh;
            }
            return variants[tier];
        }

        void ApplyGains()
        {
            if (!_orbit || !_burst) return;
            _materials[0].SetFloat("_Gain", _tuning.Reflection * (_contrast ? .5f : 1f));
            _materials[1].SetFloat("_Gain", _tuning.Cone * (_contrast ? .4f : 1f));
            _materials[2].SetFloat("_Gain", _tuning.Orbit * (_contrast ? .8f : 1f));
        }

        public void TriggerSwap()
        {
            if (!_burst || _contrast || !_swapEnabled) return;
            _swap = _tuning.SwapSeconds;
            Tick(0f, false);
        }

        public void ClearSwap()
        {
            _swap = 0f;
            if (_renderers[3]) _renderers[3].enabled = false;
            if (_materials[0]) _materials[0].SetFloat("_Gain",
                _tuning.Reflection * (_contrast ? .5f : 1f));
        }

        public void Tick(float dt, bool staticMotion)
        {
            if (!_orbit || !_burst) return;
            bool wasSwapping = _swap > 0f;
            if (staticMotion)
            {
                _clock = 0f;
                ClearSwap();
            }
            else
            {
                _clock = Mathf.Repeat(_clock + Mathf.Clamp(dt, 0f, .1f) * _tuning.OrbitSpeed, 360f);
                _swap = Mathf.Max(0f, _swap - Mathf.Max(0f, dt));
            }
            _orbit.localRotation = Quaternion.Euler(0, _clock, 0);
            // Idle frames rotate one transform; no repeated material writes.
            if (!wasSwapping && _swap <= 0f) return;
            float pulse = _swap / _tuning.SwapSeconds;
            pulse *= pulse;
            _materials[0].SetFloat("_Gain", Mathf.Min(.6f,
                _tuning.Reflection * (_contrast ? .5f : 1f) + pulse * .26f));
            _renderers[3].enabled = _swap > 0f;
            float progress = 1f - _swap / _tuning.SwapSeconds;
            _burst.localScale = Vector3.one * Mathf.Lerp(.50f, 1f, progress);
            _materials[3].SetFloat("_Gain", _swap > 0f ? _tuning.Swap * (1f - progress) * (1f - progress) : 0f);
        }

        public void ClearStage()
        {
            ClearSwap();
            _orbit = _burst = null;
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i] = null;
                _filters[i] = null;
            }
        }

        public void Dispose()
        {
            ClearStage();
            foreach (var mesh in _meshes) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in _orbitVariants) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in _burstVariants) if (mesh) Object.Destroy(mesh);
            foreach (var material in _materials) if (material) Object.Destroy(material);
        }

        // Glossy deck highlight: an original, tinted soft reflection approximation,
        // not a second camera, cloned top, or claimed planar mirror.
        static Mesh MakeDisc()
        {
            const float r = .91f, y = .257f;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-r,y,-r), new Vector3(-r,y,r),
                    new Vector3(r,y,r), new Vector3(r,y,-r) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0,1,2,0,2,3 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh MakeCone()
        {
            const int sides = 12;
            var vertices = new Vector3[(sides + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                vertices[i * 2] = direction * .56f + Vector3.up * .27f;
                vertices[i * 2 + 1] = direction * .86f + Vector3.up * .96f;
                uv[i * 2] = new Vector2(i / (float)sides, 0f);
                uv[i * 2 + 1] = new Vector2(i / (float)sides, 1f);
                if (i == sides) continue;
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                triangles[t+3] = v+2; triangles[t+4] = v+1; triangles[t+5] = v+3;
            }
            var mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        // Fixed-budget batched quads; no per-particle objects or per-frame mesh uploads.
        static Mesh MakeMotes(int count, bool burst)
        {
            var vertices = new List<Vector3>(count * 4);
            var uv = new List<Vector2>(count * 4);
            var triangles = new List<int>(count * 6);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + .35f) * Mathf.PI * 2f / count;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var tangent = new Vector3(-radial.z, 0f, radial.x);
                float radius = burst ? 1.01f : .92f + (i % 3) * .065f;
                var center = radial * radius + Vector3.up * (burst ? .49f + i % 3 * .11f : .39f + i % 5 * .13f);
                float size = burst ? .045f : .018f + i % 3 * .009f;
                Vector3 horizontal = tangent * size, vertical = Vector3.up * size * (burst ? 2.2f : 1.5f);
                int n = vertices.Count;
                vertices.Add(center-horizontal-vertical); vertices.Add(center-horizontal+vertical);
                vertices.Add(center+horizontal+vertical); vertices.Add(center+horizontal-vertical);
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Beveled six-sided foundation surrounding the existing imported pedestal.</summary>
        internal static Mesh HexSkirt()
        {
            var vertices = new List<Vector3>(6 * 12);
            var triangles = new List<int>(6 * 18);
            Vector3 P(int i, float radius, float y)
            {
                float angle = i * Mathf.PI / 3f;
                return new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
            }
            for(int i=0;i<6;i++)
            {
                int j=i+1;
                Quad(P(i,1.12f,0),P(i,1.26f,.025f),P(j,1.26f,.025f),P(j,1.12f,0));
                Quad(P(i,1.26f,.025f),P(i,1.22f,.105f),P(j,1.22f,.105f),P(j,1.26f,.025f));
                Quad(P(i,1.22f,.105f),P(i,1.04f,.105f),P(j,1.04f,.105f),P(j,1.22f,.105f));
            }
            var mesh=new Mesh { name="Beveled hex foundation" };
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh HexTrace()
        {
            var vertices = new List<Vector3>(24);
            var triangles = new List<int>(36);
            Vector3 P(float index, float radius) =>
                new Vector3(Mathf.Cos(index * Mathf.PI / 3f)*radius,.108f,
                    Mathf.Sin(index * Mathf.PI / 3f)*radius);
            for (int i = 0; i < 6; i++)
            {
                int n = vertices.Count;
                vertices.Add(P(i+.045f,1.21f)); vertices.Add(P(i+.045f,1.175f));
                vertices.Add(P(i+.955f,1.175f)); vertices.Add(P(i+.955f,1.21f));
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
            }
            var mesh = new Mesh { name = "Hex perimeter luminous segments" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
