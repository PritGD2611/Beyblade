using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Bounded, stage-local contact feedback. All inputs are copied visual observations;
    /// no gameplay state, simulation time, colliders or global random state are touched.</summary>
    public sealed class ContactVfxController : MonoBehaviour
    {
        const int Slots = 8;
        const int PairCapacity = Slots * Slots + Slots;
        const int ParticleCapacity = 160;
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int SecondId = Shader.PropertyToID("_Second");
        static readonly int GainId = Shader.PropertyToID("_Gain");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly Quaternion FloorRotation = Quaternion.Euler(90f, 0f, 0f);

        struct Pair
        {
            internal bool Active;
            internal float Age, Fade, Pressure, Credit;
            internal Vector3 Point, Floor, Normal, Relative;
            internal Color A, B;
        }

        sealed class Layer
        {
            internal Transform Node;
            internal MeshRenderer Renderer;
            internal MaterialPropertyBlock Block;
        }

        sealed class Grind
        {
            internal Layer Seam, Scorch;
            internal Light Light;
        }

        sealed class Burst
        {
            internal Layer Core, Ring;
            internal float Age, Life, Radius, Gain;
            internal int StartFrame;
            internal bool Active, Wall, Heavy, Critical;
            internal Vector3 Point, Floor, Normal;
            internal Color A, B;
        }

        readonly Pair[] _pairs = new Pair[PairCapacity];
        readonly int[] _selected = new int[6];
        Grind[] _grind;
        Burst[] _bursts;
        ContactVfxProfile _profile;
        bool _ownsProfile, _initialized, _reducedMotion;
        Material _material, _sparkMaterial;
        Mesh _quad;
        Camera _camera;
        ParticleSystem _sparks;
        ImpactParticles _impactParticles;
        uint _sequence;
        float _clock;
        int _qualityRevision = -1;

        /// <summary>Preallocate all repeatable effects once on the arena stage.</summary>
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _profile = Resources.Load<ContactVfxProfile>("Vfx/ContactVfxProfile");
            _ownsProfile = !_profile;
            if (_ownsProfile) _profile = ScriptableObject.CreateInstance<ContactVfxProfile>();
            _camera = Camera.main;
            _impactParticles = GetComponent<ImpactParticles>();
            var shader = Resources.Load<Shader>("BCSContactClash");
            if (!shader || !shader.isSupported) return;
            _material = new Material(shader) { name = "Contact clash (stage owned)" };
            _quad = new Mesh { name = "Contact clash unit quad" };
            _quad.vertices = new[] { new Vector3(-1,-1,0), new Vector3(1,-1,0),
                new Vector3(1,1,0), new Vector3(-1,1,0) };
            _quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            _quad.triangles = new[] { 0,1,2,0,2,3 };
            _quad.RecalculateBounds();
            _quad.UploadMeshData(true);
            _grind = new Grind[Mathf.Clamp(_profile.GrindCapacity, 1, _selected.Length)];
            for (int i = 0; i < _grind.Length; i++)
            {
                var lamp = new GameObject("Contact pooled light " + i);
                lamp.layer = gameObject.layer;
                lamp.transform.SetParent(transform, false);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = _profile.LightRange;
                light.enabled = false;
                _grind[i] = new Grind { Seam = CreateLayer("Contact seam " + i),
                    Scorch = CreateLayer("Contact scorch " + i), Light = light };
            }
            _bursts = new Burst[Mathf.Clamp(_profile.BurstCapacity, 1, 12)];
            for (int i = 0; i < _bursts.Length; i++)
                _bursts[i] = new Burst { Core = CreateLayer("Contact flash " + i),
                    Ring = CreateLayer("Contact wave " + i) };
            CreateSparks();
        }

        /// <summary>Use the arena camera for billboard orientation.</summary>
        public void SetCamera(Camera camera) => _camera = camera;

        Layer CreateLayer(string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return new Layer { Node = go.transform, Renderer = renderer, Block = new MaterialPropertyBlock() };
        }

        void CreateSparks()
        {
            var shader = Resources.Load<Shader>("BCSTopContactSpark");
            if (!shader || !shader.isSupported) return;
            _sparkMaterial = new Material(shader) { name = "Contact grind heat (stage owned)" };
            _sparkMaterial.SetFloat("_Gain", _profile.SparkGain);
            var go = new GameObject("Contact grind spark pool");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.useAutoRandomSeed = false;
            _sparks.randomSeed = 7919;
            var main = _sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = ParticleCapacity;
            main.startSpeed = 0f;
            main.startLifetime = _profile.SparkLifetime;
            main.startSize = _profile.SparkSize;
            main.gravityModifier = _profile.SparkGravity;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = _sparks.emission;
            emission.enabled = false;
            var shape = _sparks.shape;
            shape.enabled = false;
            var heat = new Gradient();
            heat.SetKeys(new[] { new GradientColorKey(new Color(1f,.99f,.85f),0),
                new GradientColorKey(new Color(1f,.74f,.1f),.26f),
                new GradientColorKey(new Color(1f,.20f,.015f),.75f),
                new GradientColorKey(new Color(.3f,.035f,.008f),1f) },
                new[] { new GradientAlphaKey(1f,0), new GradientAlphaKey(.9f,.4f),
                new GradientAlphaKey(0,1f) });
            var color = _sparks.colorOverLifetime;
            color.enabled = true;
            color.color = heat;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3.2f;
            renderer.velocityScale = .07f;
            renderer.cameraVelocityScale = 0;
            renderer.maxParticleSize = .025f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(true);
            _sparks.Play(false);
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static Vector3 Horizontal(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > .00001f ? v.normalized : Vector3.forward;
        }
        static Color SafeColor(Color c) => Finite(c.r) && Finite(c.g) && Finite(c.b)
            ? new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f) : Color.white;
        static int PairIndex(int a, int b)
        {
            if ((uint)a >= Slots || b < -1 || b >= Slots || a == b) return -1;
            if (b < 0) return Slots * Slots + a;
            return Mathf.Min(a,b) * Slots + Mathf.Max(a,b);
        }

        /// <summary>Refresh a visible pair contact (or wall with b=-1). All vectors are render-world
        /// positions/directions; relative velocity is B minus A, pressure is normalized 0..1.
        /// Repeated observations refresh the pair; only a new contact produces a start burst.</summary>
        public void ObservePair(int a, int b, Vector3 contactPoint, Vector3 floorPoint, Vector3 normal,
            Vector3 relativeVelocity, float pressure, Color teamA, Color teamB)
        {
            int i = PairIndex(a,b);
            if (i < 0 || !_initialized || !isActiveAndEnabled || !Finite(contactPoint) ||
                !Finite(floorPoint) || !Finite(normal) || !Finite(relativeVelocity) || !Finite(pressure)) return;
            if (b >= 0 && a > b)
            {
                normal = -normal; relativeVelocity = -relativeVelocity;
                Color tmp = teamA; teamA = teamB; teamB = tmp;
            }
            ref Pair p = ref _pairs[i];
            bool start = !p.Active;
            p.Active = true;
            p.Age = 0;
            p.Fade = 1f;
            p.Point = contactPoint;
            p.Floor = floorPoint;
            p.Normal = Horizontal(normal);
            p.Relative = relativeVelocity;
            p.Pressure = Mathf.Clamp01(pressure);
            p.A = SafeColor(teamA);
            p.B = b < 0 ? p.A : SafeColor(teamB);
            if (!start) return;
            p.Credit = 0f;
            float intensity = Strength(p);
            float impulse = Mathf.Lerp(_profile.StartImpulse,_profile.StartImpulseMax,intensity);
            // Existing bounded impact particles already implement heat, gravity, radial floor
            // bounce and dust. This start-only call ensures even zero-damage ring touches spark.
            if (!_reducedMotion && _impactParticles)
                _impactParticles.Emit(p.Point,p.Normal,impulse,b < 0,p.Floor.y);
            SpawnBurst(p.Point,p.Floor,p.Normal,p.A,p.B,b < 0,false,false,intensity);
        }

        /// <summary>End a pair explicitly, retaining a short fading seam without new emissions.</summary>
        public void EndPair(int a, int b)
        {
            int i = PairIndex(a,b);
            if (i < 0 || !_profile || !_pairs[i].Active) return;
            _pairs[i].Active = false;
            _pairs[i].Age = Mathf.Max(.02f,_profile.StaleSeconds);
            _pairs[i].Credit = 0f;
        }

        /// <summary>Accent an authoritative heavy/critical hit or wall hit. Normal hit particles,
        /// camera punch and post processing remain owned by the existing impact path.</summary>
        public void TriggerHit(Vector3 contactPoint, Vector3 floorPoint, Vector3 normal, float impulse,
            Color teamA, Color teamB, bool wall, bool critical)
        {
            if (!_initialized || !isActiveAndEnabled || !Finite(contactPoint) || !Finite(floorPoint) ||
                !Finite(normal) || !Finite(impulse) || impulse <= 0f) return;
            bool heavy = critical || impulse >= Mathf.Max(.0001f,_profile.HeavyImpulse);
            if (!wall && !heavy) return;
            SpawnBurst(contactPoint,floorPoint,Horizontal(normal),SafeColor(teamA),
                SafeColor(wall ? teamA : teamB),wall,heavy,critical,
                Mathf.Clamp01(impulse / Mathf.Max(.0001f,_profile.HeavyImpulse)));
        }

        float Strength(Pair p)
        {
            float speed = Mathf.Clamp01(p.Relative.magnitude / Mathf.Max(.01f,_profile.SpeedForFullGrind));
            return Mathf.Clamp01(.35f * speed + .65f * p.Pressure);
        }

        void SpawnBurst(Vector3 point, Vector3 floor, Vector3 normal, Color a, Color b,
            bool wall, bool heavy, bool critical, float strength)
        {
            if (_bursts == null) return;
            int budget = Mathf.Min(_bursts.Length,VfxQualitySettings.Budget(3,5,8,12));
            Burst chosen = null;
            // Coalesce repeated hit callbacks at the same location; never replace a heavy with light.
            for (int i = 0; i < budget; i++)
            {
                Burst x = _bursts[i];
                if (x.Active && x.Heavy == heavy && x.Wall == wall && x.Critical == critical &&
                    x.Age < .045f && (x.Point-point).sqrMagnitude < .012f) return;
                if (!x.Active) { if (chosen == null || chosen.Active) chosen = x; continue; }
                if ((!x.Heavy || heavy) && (chosen == null || (chosen.Active &&
                    ((chosen.Heavy && !x.Heavy) || (chosen.Heavy == x.Heavy && x.Age > chosen.Age))))) chosen = x;
            }
            if (chosen == null) return;
            chosen.Active = true;
            chosen.Age = 0f;
            chosen.StartFrame = Time.frameCount;
            chosen.Heavy = heavy;
            chosen.Critical = critical;
            chosen.Wall = wall;
            chosen.Point = point;
            chosen.Floor = floor;
            chosen.Normal = normal;
            chosen.A = a;
            chosen.B = b;
            chosen.Life = Mathf.Max(.02f,heavy ? _profile.HeavyLifetime : _profile.StartLifetime);
            chosen.Radius = Mathf.Max(.01f,critical ? _profile.CriticalRadius :
                heavy ? _profile.HeavyRadius : _profile.StartRadius * Mathf.Lerp(.68f,1f,strength));
            chosen.Gain = critical ? _profile.CriticalGain : heavy ? _profile.HeavyGain : _profile.StartGain;
            PoseBurst(chosen);
        }

        /// <summary>Advance visuals once per render frame, picking the strongest currently visible
        /// contacts for the bounded grind pool. No catch-up particle bursts after slow frames.</summary>
        public void Tick(float unscaledDt)
        {
            if (_grind == null || !isActiveAndEnabled || !Finite(unscaledDt) || unscaledDt < 0f) return;
            float dt = Mathf.Min(.1f,unscaledDt);
            _clock = Mathf.Repeat(_clock + dt, 30f);
            float stale = Mathf.Max(.02f,_profile.StaleSeconds);
            float fadeTime = Mathf.Max(.02f,_profile.FadeSeconds);
            for (int i = 0; i < _pairs.Length; i++)
            {
                ref Pair p = ref _pairs[i];
                if (p.Fade <= 0f) continue;
                p.Age += dt;
                if (p.Age > stale) p.Active = false;
                if (!p.Active)
                {
                    p.Fade = Mathf.Max(0f,p.Fade - dt / fadeTime);
                    p.Credit = 0;
                }
            }
            int capacity = Mathf.Min(_grind.Length,VfxQualitySettings.Budget(2,4,6,6));
            for (int j = 0; j < _selected.Length; j++) _selected[j] = -1;
            for (int j = 0; j < capacity; j++)
            {
                int best = -1;
                float score = -1;
                for (int i = 0; i < _pairs.Length; i++)
                {
                    ref Pair p = ref _pairs[i];
                    if (p.Fade <= 0f) continue;
                    bool used = false;
                    for (int k = 0; k < j; k++) if (_selected[k] == i) { used = true; break; }
                    if (used) continue;
                    float s = (p.Active ? 2f : 0f) + (Strength(p) + .1f) * p.Fade;
                    if (s > score) { score = s; best = i; }
                }
                _selected[j] = best;
            }
            if (_sparks && _qualityRevision != unchecked((int)VfxQualitySettings.Revision))
            {
                _qualityRevision = unchecked((int)VfxQualitySettings.Revision);
                _sparks.Clear(false);
                var main = _sparks.main;
                main.maxParticles = VfxQualitySettings.Budget(40,80,120,ParticleCapacity);
            }
            for (int j = 0; j < _grind.Length; j++)
            {
                int i = j < capacity ? _selected[j] : -1;
                if (i < 0) { Hide(_grind[j]); continue; }
                PoseGrind(_grind[j],ref _pairs[i],j,dt);
            }
            int burstBudget = Mathf.Min(_bursts.Length,VfxQualitySettings.Budget(3,5,8,12));
            for (int j = 0; j < _bursts.Length; j++)
            {
                Burst b = _bursts[j];
                if (!b.Active) continue;
                if (b.StartFrame != Time.frameCount) b.Age += dt;
                if (j >= burstBudget || b.Age >= b.Life) Reset(b);
                else PoseBurst(b);
            }
        }

        void PoseGrind(Grind g, ref Pair p, int rank, float dt)
        {
            float strength = Strength(p);
            float flicker = _reducedMotion ? 1f : .85f + .15f * Mathf.Sin(_clock * 57f + rank * 2.1f);
            float gain = _profile.SeamGain * (.48f + .52f * strength) * p.Fade * flicker;
            if (_reducedMotion) gain = Mathf.Min(.75f,gain);
            Vector3 tangent = Vector3.Cross(Vector3.up,p.Normal);
            Quaternion ground = Quaternion.LookRotation(Vector3.down,tangent);
            Draw(g.Seam, p.Floor + Vector3.up * .015f, ground,
                new Vector2(_profile.SeamWidth,_profile.SeamLength),p.A,p.B,gain,2f);
            Draw(g.Scorch,p.Floor + Vector3.up * .009f,FloorRotation,
                Vector2.one * _profile.ScorchRadius,p.A,p.B,_profile.ScorchGain * p.Fade,0f);
            bool light = !_reducedMotion && rank < VfxQualitySettings.Budget(0,1,2,2);
            g.Light.enabled = light;
            if (light)
            {
                g.Light.transform.position = p.Floor + Vector3.up * .12f;
                g.Light.color = Color.Lerp(p.A,p.B,.5f);
                g.Light.range = _profile.LightRange;
                g.Light.intensity = _profile.LightIntensity * p.Fade * flicker * (.5f + .5f * strength);
            }
            if (!_reducedMotion && p.Active && _sparks) EmitGrind(ref p,tangent,dt);
        }

        void EmitGrind(ref Pair p, Vector3 tangent, float dt)
        {
            float sliding = Vector3.Dot(p.Relative,tangent);
            float speed = Mathf.Clamp01(Mathf.Abs(sliding) / Mathf.Max(.01f,_profile.SpeedForFullGrind));
            // A nonzero floor supports stationary spinning blades in visible contact.
            float rate = Mathf.Lerp(_profile.MinimumSparkRate,_profile.MaximumSparkRate,speed * p.Pressure)
                * VfxQualitySettings.Scale(.45f,.72f,1f,1.15f);
            p.Credit += Mathf.Max(0f,rate) * dt;
            int requested = Mathf.FloorToInt(p.Credit);
            p.Credit -= requested;
            int limit = VfxQualitySettings.Budget(40,80,120,ParticleCapacity);
            int count = Mathf.Min(Mathf.Min(requested,6),limit - _sparks.particleCount);
            if (count > 0 && !_sparks.isPlaying) _sparks.Play(false);
            for (int i = 0; i < count; i++)
            {
                uint seed = ++_sequence;
                float jitter = (seed * 37u % 101u) / 100f;
                float side = Mathf.Abs(sliding) > .04f ? Mathf.Sign(sliding) : ((seed & 1u) == 0 ? -1f : 1f);
                var emit = new ParticleSystem.EmitParams
                {
                    position = p.Point + Vector3.up * .025f,
                    velocity = tangent * side * _profile.SparkSpeed * Mathf.Lerp(.45f,1f,jitter)
                        + p.Normal * ((jitter - .5f) * .7f) + Vector3.up * Mathf.Lerp(.5f,1.45f,jitter),
                    startLifetime = _profile.SparkLifetime * Mathf.Lerp(.72f,1.12f,jitter),
                    startSize = _profile.SparkSize * Mathf.Lerp(.8f,1.25f,jitter),
                    startColor = Color.white,
                    randomSeed = seed
                };
                _sparks.Emit(emit,1);
            }
        }

        void PoseBurst(Burst b)
        {
            float t = Mathf.Clamp01(b.Age / b.Life);
            float fade = (1f-t)*(1f-t);
            float scale = b.Radius * (_reducedMotion ? .55f : Mathf.Lerp(.42f,1f,1f-fade));
            float gain = _reducedMotion ? Mathf.Min(.7f,b.Gain * fade) : b.Gain * fade;
            Quaternion billboard = _camera ? _camera.transform.rotation : Quaternion.identity;
            if (_reducedMotion) b.Core.Renderer.enabled = false;
            else Draw(b.Core,b.Point,billboard,Vector2.one * scale,b.A,b.B,gain,b.Heavy ? 3f : 0f);
            Vector3 tangent = Vector3.Cross(Vector3.up,b.Normal);
            Quaternion rotation = b.Wall ? Quaternion.LookRotation(Vector3.down,tangent) : FloorRotation;
            Draw(b.Ring,b.Floor + Vector3.up * .016f,rotation,
                b.Wall ? new Vector2(scale * .23f,_profile.WallFlareLength) : Vector2.one * scale,
                b.A,b.B,gain * .6f,b.Wall ? 2f : 1f);
        }

        void Draw(Layer layer,Vector3 point,Quaternion rotation,Vector2 size,Color a,Color b,float gain,float shape)
        {
            layer.Renderer.enabled = true;
            layer.Node.SetPositionAndRotation(point,rotation);
            layer.Node.localScale = new Vector3(size.x,size.y,1f);
            layer.Block.SetColor(TintId,a);
            layer.Block.SetColor(SecondId,b);
            layer.Block.SetFloat(GainId,gain);
            layer.Block.SetFloat(ShapeId,shape);
            layer.Block.SetFloat(PhaseId,_reducedMotion ? 0f : _clock);
            layer.Renderer.SetPropertyBlock(layer.Block);
        }

        static void Hide(Grind g)
        {
            g.Seam.Renderer.enabled = false;
            g.Scorch.Renderer.enabled = false;
            g.Light.enabled = false;
        }
        static void Reset(Burst b)
        {
            b.Active = false;
            b.Core.Renderer.enabled = false;
            b.Ring.Renderer.enabled = false;
        }

        /// <summary>Immediately remove motion and keep subsequent contact cues subdued.</summary>
        public void SetReducedMotion(bool value)
        {
            if (_reducedMotion == value) return;
            _reducedMotion = value;
            Clear();
        }

        /// <summary>Clear pair history at pause, seek, terminal, stage or hidden presentation boundaries.</summary>
        public void Clear()
        {
            System.Array.Clear(_pairs,0,_pairs.Length);
            if (_grind != null) foreach (var g in _grind) Hide(g);
            if (_bursts != null) foreach (var b in _bursts) Reset(b);
            if (_sparks) _sparks.Clear(false);
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            Release(_material); Release(_sparkMaterial); Release(_quad);
            if (_ownsProfile) Release(_profile);
        }
        static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
