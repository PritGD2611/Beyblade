using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Owns only the stage's replacement material slots; observes supplied poses.
    /// The original mesh, material assets, preview renderers and gameplay remain untouched.</summary>
    public sealed class TopMaterialVfx : MonoBehaviour
    {
        sealed class Binding
        {
            public Renderer Renderer;
            public Material[] Original;
        }

        sealed class Entry
        {
            public Material Material;
            public int Slot, Part;
        }

        static readonly int TeamId = Shader.PropertyToID("_TeamColor");
        static readonly int ResponseId = Shader.PropertyToID("_SpinResponse");
        readonly List<Binding> _bindings = new();
        readonly List<Entry> _entries = new();
        readonly TopVfxTheme[] _themes = new TopVfxTheme[3];
        readonly bool[] _ownedThemes = new bool[3];
        readonly Vector3[,] _response = new Vector3[8,3];
        readonly TopState[] _indexedStates=new TopState[8];
        int _indexedCount=2;
        TopState _lastA, _lastB;
        int _localSlot;
        bool _static, _initialized;

        /// <summary>Attach to the stage after the two assembled tops have been fitted.</summary>
        public void Initialize(Transform[] partsA, Transform[] partsB)
        {
            if (_initialized) return;
            _initialized = true;
            _lastA.Stability = _lastB.Stability = 1f;
            var shader = Resources.Load<Shader>("BCSTopAlloy");
            if (!shader || !shader.isSupported) return;
            for (int p = 0; p < _themes.Length; p++)
                _themes[p] = TopVfxTheme.Resolve(p, out _ownedThemes[p]);
            Bind(partsA, 0, shader);
            Bind(partsB, 1, shader);
            PushTeams();
            PushResponse();
        }

        /// <summary>Extend the same stage-owned material treatment to every additional competitor.</summary>
        public void AddIndexedSlot(Transform[] parts,int slot)
        {
            if(!_initialized||slot<2||slot>=8||slot!=_indexedCount)return;
            _indexedCount=slot+1;
            _indexedStates[slot].Stability=1f;
            var shader=Resources.Load<Shader>("BCSTopAlloy");
            if(shader&&shader.isSupported&&_themes[0])Bind(parts,slot,shader);
            PushTeams();
        }

        /// <summary>Observe the actual indexed roster with the same per-part response as duels.</summary>
        public void ObserveIndexed(IReadOnlyList<TopState> states,int localSlot,bool staticMotion)
        {
            if(states==null||states.Count!=_indexedCount||_indexedCount<=2)return;
            for(int i=0;i<_indexedCount;i++)_indexedStates[i]=states[i];
            _static=staticMotion;
            SetLocalSlot(localSlot);
            PushResponse();
        }

        void Bind(Transform[] parts, int slot, Shader shader)
        {
            if (parts == null) return;
            for (int p = 0; p < Mathf.Min(parts.Length, _themes.Length); p++)
            {
                Transform part = parts[p];
                if (!part) continue;
                var renderers = part.GetComponentsInChildren<MeshRenderer>(true);
                // Normalize procedural accent geometry over the entire part, including
                // multi-mesh imports with different pivots. Matrices remain valid as the
                // whole part spins or separates on a burst.
                Bounds bounds = default;
                bool hasBounds = false;
                foreach (var renderer in renderers)
                {
                    var b = renderer.localBounds;
                    Matrix4x4 toPart = part.worldToLocalMatrix * renderer.localToWorldMatrix;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 point = b.center + Vector3.Scale(b.extents,
                            new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        point = toPart.MultiplyPoint3x4(point);
                        if (!hasBounds) { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                if (!hasBounds) continue;
                float radius = Mathf.Max(.0001f, Mathf.Max(bounds.extents.x, bounds.extents.z));
                float height = Mathf.Max(.0001f, bounds.size.y);
                foreach (var renderer in renderers)
                {
                    Material[] original = renderer.sharedMaterials;
                    Material[] replacement = null;
                    Matrix4x4 toPart = part.worldToLocalMatrix * renderer.localToWorldMatrix;
                    for (int m = 0; m < original.Length; m++)
                    {
                        var source = original[m];
                        if (!CanReplace(source)) continue;
                        var theme = _themes[p];
                        var material = new Material(shader) { name = source.name + " / Stage Top VFX" };
                        material.SetColor("_BaseColor", source.GetColor("_BaseColor"));
                        material.SetColor("_SourceEmission", source.IsKeywordEnabled("_EMISSION") && source.HasProperty("_EmissionColor")
                            ? source.GetColor("_EmissionColor") : Color.black);
                        if (source.HasProperty("_BaseMap"))
                        {
                            material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                            material.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                            material.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                        }
                        float metallic = source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f;
                        float smoothness = source.HasProperty("_Smoothness") ? source.GetFloat("_Smoothness") : .5f;
                        // Preserve ceramic/paint/metal contrast instead of making every slot chrome.
                        material.SetFloat("_Metallic", Mathf.Clamp01(metallic + metallic * theme.MetallicLift));
                        material.SetFloat("_Smoothness", Mathf.Clamp01(smoothness + theme.SmoothnessLift));
                        material.SetFloat("_AccentGain", theme.AccentGain);
                        material.SetFloat("_RimGain", theme.RimGain);
                        material.SetFloat("_CoreGain", theme.CoreGain);
                        material.SetFloat("_PartKind", p);
                        material.SetMatrix("_MeshToPart", toPart);
                        material.SetVector("_PartBounds", new Vector4(bounds.center.x, bounds.min.y, bounds.center.z, 1f / radius));
                        material.SetFloat("_InvPartHeight", 1f / height);
                        replacement ??= (Material[])original.Clone();
                        replacement[m] = material;
                        _entries.Add(new Entry { Material = material, Slot = slot, Part = p });
                    }
                    if (replacement == null) continue;
                    renderer.sharedMaterials = replacement;
                    _bindings.Add(new Binding { Renderer = renderer, Original = original });
                }
            }
        }

        static bool CanReplace(Material material)
        {
            if (!material || !material.shader || material.shader.name != "Universal Render Pipeline/Lit" ||
                !material.HasProperty("_BaseColor")) return false;
            // Future transparent or mapped-detail assets keep their own full shader contract.
            if (material.GetFloat("_Surface") > .5f || material.GetFloat("_AlphaClip") > .5f ||
                material.GetFloat("_Cull") != 2f || material.GetFloat("_WorkflowMode") < .5f) return false;
            return !material.IsKeywordEnabled("_NORMALMAP") && !material.IsKeywordEnabled("_PARALLAXMAP") &&
                !material.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && !material.IsKeywordEnabled("_OCCLUSIONMAP") &&
                !material.IsKeywordEnabled("_DETAIL_MULX2") && !material.IsKeywordEnabled("_DETAIL_SCALED") &&
                !(material.IsKeywordEnabled("_EMISSION") && material.GetTexture("_EmissionMap"));
        }

        /// <summary>Copy the latest supplied states. No changes to the caller's snapshots.</summary>
        public void Observe(TopState a, TopState b, int localSlot, bool staticMotion)
        {
            _lastA = a; _lastB = b;
            _static = staticMotion;
            SetLocalSlot(localSlot);
            PushResponse();
        }

        /// <summary>Keep the local player cyan and the remote opponent amber.</summary>
        public void SetLocalSlot(int localSlot)
        {
            int next = Mathf.Clamp(localSlot,0,_indexedCount-1);
            if (_localSlot == next) return;
            _localSlot = next;
            PushTeams();
        }

        /// <summary>Suppress pulse on a pause, replay seek, result, or reduced-motion transition.</summary>
        public void SetStatic(bool staticMotion)
        {
            if (_static == staticMotion) return;
            _static = staticMotion;
            PushResponse();
        }

        void PushTeams()
        {
            foreach (var entry in _entries)
                if (entry.Material) entry.Material.SetColor(TeamId,_indexedCount>2?ArenaPresentation.CompetitorTint(entry.Slot,_localSlot):ArenaEffects.SlotTint(entry.Slot == _localSlot ? 0 : 1));
        }

        void PushResponse()
        {
            if (_entries.Count == 0) return;
            for (int slot = 0; slot < _indexedCount; slot++)
            {
                TopState state = _indexedCount>2?_indexedStates[slot]:slot == 0 ? _lastA : _lastB;
                for (int p = 0; p < 3; p++)
                    _response[slot,p] = _themes[p].Evaluate(state.Rpm, state.Stability, state.BurstStress,
                        state.Rotation, state.Burst || state.Out, _static);
            }
            foreach (var entry in _entries)
            {
                if (!entry.Material) continue;
                Vector3 v = _response[entry.Slot,entry.Part];
                entry.Material.SetVector(ResponseId, new Vector4(v.x, v.y, v.z, 0f));
            }
        }

        void OnDestroy()=>ReleaseBindings();

        // Explicit, idempotent cleanup also supports authoring tools that create a
        // temporary controller outside PlayMode, where OnDestroy is not guaranteed.
        internal void ReleaseBindings()
        {
            foreach (var binding in _bindings)
                if (binding.Renderer) binding.Renderer.sharedMaterials = binding.Original;
            foreach (var entry in _entries) Release(entry.Material);
            for (int i = 0; i < _themes.Length; i++)
            {
                if (_ownedThemes[i]) Release(_themes[i]);
                _themes[i]=null;
                _ownedThemes[i]=false;
            }
            _bindings.Clear();
            _entries.Clear();
        }

        static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
