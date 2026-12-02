using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Small stage-owned rear lighting haze and bounded drifting motes. No gameplay objects.</summary>
    internal sealed class ArenaAtmosphere : MonoBehaviour
    {
        internal const int MaxMotes = 24;
        ParticleSystem _motes;
        Mesh _shafts;
        Material _material;
        MeshRenderer _shaftRenderer;
        bool _static;
        VfxQualityTier _appliedTier;
        bool _qualityApplied;

        internal void Initialize(float radius, bool reducedMotion)
        {
            var shader = Resources.Load<Shader>("BCSAtmosphere");
            if (!shader || !shader.isSupported) return;
            _material = new Material(shader) { name = "Arena soft atmosphere" };
            radius = Mathf.Max(.5f, radius);
            CreateShafts(radius);
            var node = new GameObject("Venue drifting motes");
            node.transform.SetParent(transform, false);
            node.transform.localPosition = new Vector3(0, 1.5f, radius + 3f);
            node.SetActive(false);
            _motes = node.AddComponent<ParticleSystem>();
            _motes.useAutoRandomSeed = false;
            _motes.randomSeed = 52731u;
            var main = _motes.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.maxParticles = Mathf.Max(1,VfxQualitySettings.Budget(0,12,MaxMotes,36));
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.04f, .14f);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .085f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.25f,.65f,1f,.38f),new Color(1f,.63f,.25f,.30f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = _motes.emission;
            emission.rateOverTime = VfxQualitySettings.Scale(0f,2f,4f,6f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 2.4f, 3.4f, 1.4f);
            var lifetime = _motes.colorOverLifetime;
            lifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(1,.22f), new GradientAlphaKey(1,.75f), new GradientAlphaKey(0,1) });
            lifetime.color = fade;
            var renderer = node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            node.SetActive(true);
            SetStatic(reducedMotion);
        }

        void CreateShafts(float radius)
        {
            // Three rear-only tapered light panels, all beyond the playable bowl.
            var vertices = new Vector3[12];
            var uv = new Vector2[12];
            var colors = new Color[12];
            var indices = new int[18];
            for (int i=0;i<3;i++)
            {
                int v=i*4, t=i*6;
                float x=(i-1)*radius*.92f, z=radius+3.8f;
                float lean=(1-i)*.8f;
                vertices[v]=new Vector3(x-1.6f,-.9f,z);
                vertices[v+1]=new Vector3(x+1.6f,-.9f,z);
                vertices[v+2]=new Vector3(x+lean+.23f,5.8f,z);
                vertices[v+3]=new Vector3(x+lean-.23f,5.8f,z);
                uv[v]=Vector2.zero; uv[v+1]=Vector2.right; uv[v+2]=Vector2.one; uv[v+3]=Vector2.up;
                Color c=i==2?new Color(1f,.48f,.12f,.065f):new Color(.14f,.52f,1f,.075f);
                for(int j=0;j<4;j++) colors[v+j]=c;
                indices[t]=v; indices[t+1]=v+1; indices[t+2]=v+2;
                indices[t+3]=v; indices[t+4]=v+2; indices[t+5]=v+3;
            }
            _shafts = new Mesh { name = "Batched rear atmosphere shafts", vertices = vertices, uv = uv, colors = colors, triangles = indices };
            _shafts.RecalculateBounds();
            var node = new GameObject("Venue rear atmosphere shafts",typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(transform,false);
            node.GetComponent<MeshFilter>().sharedMesh = _shafts;
            var renderer = node.GetComponent<MeshRenderer>();
            _shaftRenderer = renderer;
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void SetStatic(bool value)
        {
            _static = value;
            if (!_motes) return;
            ApplyQuality();
            if (_static || !isActiveAndEnabled || VfxQualitySettings.Tier==VfxQualityTier.Low)
            {
                if (_motes.isPlaying || _motes.particleCount>0)
                    _motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else if (!_motes.isPlaying) _motes.Play();
        }
        void ApplyQuality()
        {
            if (!_motes || (_qualityApplied && _appliedTier==VfxQualitySettings.Tier)) return;
            _qualityApplied=true;
            _appliedTier=VfxQualitySettings.Tier;
            if (_motes.particleCount>0) _motes.Clear(false);
            var main=_motes.main;
            // Unity requires a positive native capacity, even when emission is disabled.
            main.maxParticles=Mathf.Max(1,VfxQualitySettings.Budget(0,12,MaxMotes,36));
            var emission=_motes.emission;
            emission.rateOverTime=VfxQualitySettings.Scale(0f,2f,4f,6f);
            emission.enabled=_appliedTier!=VfxQualityTier.Low;
            if(_shaftRenderer)_shaftRenderer.enabled=_appliedTier!=VfxQualityTier.Low;
        }
        void Update()
        {
            if(!_qualityApplied||_appliedTier!=VfxQualitySettings.Tier)SetStatic(_static);
        }
        void OnEnable() => SetStatic(_static);
        void OnDisable() { if (_motes) _motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); }
        void OnDestroy()
        {
            if (_shafts) Destroy(_shafts);
            if (_material) Destroy(_material);
        }
    }
}
