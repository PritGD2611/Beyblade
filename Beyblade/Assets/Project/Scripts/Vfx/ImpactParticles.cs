using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Stage-owned impact particles. A fixed visual pool and two batched meshes; no rigidbodies,
    /// colliders, physics queries, global RNG, or gameplay state writes.</summary>
    internal sealed class ImpactParticles : MonoBehaviour
    {
        internal const int SparkCapacity = 72;
        internal const int DustCapacity = 18;
        const float MinimumImpulse = .003f;
        const float FloorClearance = .025f;
        const float MaxStep = 1f / 120f;

        struct Particle
        {
            internal Vector3 Position, Velocity;
            internal float Age, Life, Width, Floor, Twist;
            internal int Bounces;
        }

        // Fixed arrays and material instances belong to the stage and are reused on every contact.
        sealed class Batch
        {
            internal readonly Particle[] Particles;
            readonly Vector3[] _vertices;
            readonly Vector2[] _uv;
            readonly Color[] _colors;
            readonly int[] _indices;
            readonly Mesh _mesh;
            readonly MeshRenderer _renderer;
            readonly Transform _transform;
            int _next;
            internal Material Material { get; }
            internal int Count { get; private set; }

            internal Batch(Transform parent, string name, int capacity, Shader shader)
            {
                Particles = new Particle[capacity];
                _vertices = new Vector3[capacity * 4];
                _uv = new Vector2[capacity * 4];
                _colors = new Color[capacity * 4];
                _indices = new int[capacity * 6];
                for (int i = 0; i < capacity; i++)
                {
                    int v = i * 4, t = i * 6;
                    _uv[v] = Vector2.zero; _uv[v + 1] = Vector2.right;
                    _uv[v + 2] = Vector2.one; _uv[v + 3] = Vector2.up;
                    _indices[t] = v; _indices[t + 1] = v + 1; _indices[t + 2] = v + 2;
                    _indices[t + 3] = v; _indices[t + 4] = v + 2; _indices[t + 5] = v + 3;
                }
                var node = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                node.layer = parent.gameObject.layer;
                _transform = node.transform;
                _transform.SetParent(parent, false);
                _mesh = new Mesh { name = name + " batch" };
                _mesh.MarkDynamic();
                _mesh.vertices = _vertices;
                _mesh.uv = _uv;
                _mesh.colors = _colors;
                _mesh.SetIndices(_indices, 0, 0, MeshTopology.Triangles, 0, false);
                node.GetComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = node.GetComponent<MeshRenderer>();
                Material = new Material(shader) { name = name + " material" };
                _renderer.sharedMaterial = Material;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.lightProbeUsage = LightProbeUsage.Off;
                _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _renderer.enabled = false;
            }

            internal void Trim(int budget)
            {
                budget=Mathf.Clamp(budget,0,Particles.Length);
                for(int i=0;i<Particles.Length&&Count>budget;i++)
                    Expire((_next+i)%Particles.Length);
            }

            internal void Spawn(Particle p,int budget)
            {
                if(budget<=0)return;
                // Prefer a free slot; a saturated pool replaces the oldest ring slot without expanding.
                int index = _next;
                for (int i = 0; i < Particles.Length; i++)
                {
                    int candidate = (_next + i) % Particles.Length;
                    bool free=Particles[candidate].Life<=0f;
                    if(free==(Count<budget)){index=candidate;break;}
                }
                if (Particles[index].Life <= 0f) Count++;
                Particles[index] = p;
                _next = (index + 1) % Particles.Length;
            }

            internal void Expire(int i)
            {
                if (Particles[i].Life <= 0f) return;
                Particles[i] = default;
                Count--;
            }

            internal void Clear()
            {
                if (Count == 0 && !_renderer.enabled) return;
                Array.Clear(Particles, 0, Particles.Length);
                Count = _next = 0;
                _renderer.enabled = false;
                _mesh.SetIndices(_indices, 0, 0, MeshTopology.Triangles, 0, false);
            }

            internal void Draw(Camera camera, ImpactParticleProfile profile, bool spark)
            {
                if (Count == 0)
                {
                    _renderer.enabled = false;
                    return;
                }
                Vector3 view = camera ? camera.transform.forward : new Vector3(0f, -.7f, .7f).normalized;
                Vector3 right = camera ? camera.transform.right : Vector3.right;
                Vector3 up = camera ? camera.transform.up : Vector3.Cross(view, right).normalized;
                int count = 0;
                Bounds bounds = default;
                Matrix4x4 worldToLocal = _transform.worldToLocalMatrix;
                for (int i = 0; i < Particles.Length; i++)
                {
                    ref Particle p = ref Particles[i];
                    if (p.Life <= 0f) continue;
                    float t = Mathf.Clamp01(p.Age / p.Life);
                    Vector3 across, along;
                    Color color;
                    if (spark)
                    {
                        // Long axis follows projected world velocity; short axis always faces the camera.
                        Vector3 axis = p.Velocity - view * Vector3.Dot(p.Velocity, view);
                        axis = axis.sqrMagnitude > .0001f ? axis.normalized : up;
                        float halfWidth = p.Width * Mathf.Lerp(1f, .36f, t);
                        float halfLength = Mathf.Clamp(.032f + p.Velocity.magnitude * .037f, .055f, .20f)
                            * Mathf.Lerp(1f, .45f, t);
                        along = axis * halfLength;
                        across = Vector3.Cross(view, axis).normalized * halfWidth;
                        color = t < .32f ? Color.Lerp(profile.Hot, profile.Warm, t / .32f)
                            : Color.Lerp(profile.Warm, profile.Cold, (t - .32f) / .68f);
                        color.a = (1f - t) * Mathf.Lerp(1f, .72f, t);
                    }
                    else
                    {
                        float size = p.Width * Mathf.Lerp(.75f, 1.85f, t);
                        float c = Mathf.Cos(p.Twist), s = Mathf.Sin(p.Twist);
                        across = (right * c + up * s) * size;
                        along = (up * c - right * s) * size * .78f;
                        color = profile.Dust;
                        color.a = profile.DustOpacity * Mathf.Min(1f, t * 12f) * (1f - t) * (1f - t);
                    }

                    int v = count * 4;
                    _vertices[v] = worldToLocal.MultiplyPoint3x4(p.Position - across - along);
                    _vertices[v + 1] = worldToLocal.MultiplyPoint3x4(p.Position + across - along);
                    _vertices[v + 2] = worldToLocal.MultiplyPoint3x4(p.Position + across + along);
                    _vertices[v + 3] = worldToLocal.MultiplyPoint3x4(p.Position - across + along);
                    for (int j = 0; j < 4; j++)
                    {
                        _colors[v + j] = color;
                        if (count == 0 && j == 0) bounds = new Bounds(_vertices[v], Vector3.zero);
                        else bounds.Encapsulate(_vertices[v + j]);
                    }
                    count++;
                }
                // Reuse full fixed-size buffers, drawing only packed live quads.
                _mesh.SetVertices(_vertices);
                _mesh.SetColors(_colors);
                _mesh.SetIndices(_indices, 0, count * 6, MeshTopology.Triangles, 0, false);
                bounds.Expand(.02f);
                _mesh.bounds = bounds;
                _renderer.enabled = count > 0;
            }

            internal void Dispose()
            {
                if (_mesh) UnityEngine.Object.Destroy(_mesh);
                if (Material) UnityEngine.Object.Destroy(Material);
            }
        }

        Batch _sparks, _dust;
        ImpactParticleProfile _profile;
        bool _initialized, _ownsProfile, _reducedMotion;
        Func<float, float> _surfaceHeight;
        float _radius;
        Camera _camera;
        uint _sequence;
        internal bool Ready => _sparks != null && _dust != null;
        internal int ActiveSparkCount => _sparks?.Count ?? 0;
        internal int ActiveDustCount => _dust?.Count ?? 0;
        internal int SparkBudget => VfxQualitySettings.Budget(18,36,SparkCapacity,SparkCapacity);
        internal int DustBudget => VfxQualitySettings.Budget(0,8,DustCapacity,DustCapacity);
        internal int BounceCount { get; private set; }

        /// <summary>Allocate the two bounded visual batches once per arena.</summary>
        internal void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _camera = Camera.main;
            _profile = Resources.Load<ImpactParticleProfile>("Vfx/ImpactParticleProfile");
            _ownsProfile = !_profile;
            if (_ownsProfile) _profile = ScriptableObject.CreateInstance<ImpactParticleProfile>();
            var sparkShader = Resources.Load<Shader>("BCSTopContactSpark");
            var dustShader = Resources.Load<Shader>("BCSImpactDust");
            if (sparkShader && sparkShader.isSupported)
            {
                _sparks = new Batch(transform, "Impact heat sparks", SparkCapacity, sparkShader);
                _sparks.Material.SetFloat("_Gain", _profile.Gain);
            }
            if (dustShader && dustShader.isSupported)
                _dust = new Batch(transform, "Impact floor dust", DustCapacity, dustShader);
        }

        /// <summary>Cache the arena's actual radial visual surface function and radius, in world units.
        /// No scene queries; the supplied per-impact floor is the fallback if no sampler exists.</summary>
        internal void SetSurfaceSampler(Func<float, float> surfaceHeight, float radius)
        {
            _surfaceHeight = surfaceHeight;
            _radius = Finite(radius) && radius > .1f ? radius : 0f;
        }

        /// <summary>Use the existing battle camera for billboard orientation.</summary>
        internal void SetCamera(Camera camera) => _camera = camera;

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static float RadialDistance(Vector3 p) => Mathf.Sqrt(p.x * p.x + p.z * p.z);

        float FloorAt(Vector3 p, float fallback)
        {
            if (_surfaceHeight == null) return fallback;
            float radial = RadialDistance(p);
            if (_radius > 0f) radial = Mathf.Min(radial, _radius);
            float height = _surfaceHeight(radial);
            return Finite(height) ? height : fallback;
        }

        Vector3 FloorNormal(Vector3 p)
        {
            if (_surfaceHeight == null) return Vector3.up;
            float r = RadialDistance(p);
            if (r < .001f) return Vector3.up;
            float lo = Mathf.Max(0f, r - .04f);
            float hi = r + .04f;
            if (_radius > 0f) { lo = Mathf.Min(lo, _radius); hi = Mathf.Min(hi, _radius); }
            if (hi - lo < .001f) return Vector3.up;
            float dy = _surfaceHeight(hi) - _surfaceHeight(lo);
            if (!Finite(dy)) return Vector3.up;
            float slope = Mathf.Clamp(dy / (hi - lo), -4f, 4f);
            return new Vector3(-p.x / r * slope, 1f, -p.z / r * slope).normalized;
        }

        // Local deterministic variation, independent of simulation and UnityEngine.Random.
        float Next()
        {
            uint x = ++_sequence;
            unchecked
            {
                x = (x ^ (x >> 16)) * 0x7feb352du;
                x = (x ^ (x >> 15)) * 0x846ca68bu;
                x ^= x >> 16;
            }
            return (x & 0xffffu) / 65535f;
        }

        /// <summary>Emit a small strength-scaled burst at a real contact, with wall scatter biased
        /// along both tangents and inward. The impulse is the authoritative N.s value.</summary>
        internal void Emit(Vector3 position, Vector3 direction, float impulse, bool wall, float floorY)
        {
            if (!_initialized || _reducedMotion || !isActiveAndEnabled || !Finite(position) ||
                !Finite(direction) || !Finite(impulse) || !Finite(floorY) || impulse < MinimumImpulse)
                return;
            float strength = Mathf.Clamp01(impulse / .14f);
            _sparks?.Trim(SparkBudget);_dust?.Trim(DustBudget);
            direction.y = 0f;
            if (wall && RadialDistance(position) > .001f)
                direction = new Vector3(-position.x, 0f, -position.z);
            direction = direction.sqrMagnitude > .00001f ? direction.normalized : Vector3.forward;
            Vector3 tangent = Vector3.Cross(Vector3.up, direction);
            float floor = FloorAt(position, floorY);
            position.y = Mathf.Max(position.y, floor + FloorClearance);
            int count = Mathf.Max(1,Mathf.CeilToInt(_profile.Count(impulse)*VfxQualitySettings.Scale(.33f,.65f,1f,1f)));
            if (_sparks != null)
            {
                for (int i = 0; i < count; i++)
                {
                    float sign = (i & 1) == 0 ? 1f : -1f;
                    float angle = Next();
                    Vector3 horizontal = wall
                        ? (tangent * sign * Mathf.Lerp(.8f, 1.2f, angle) + direction * Mathf.Lerp(.20f, .55f, Next())).normalized
                        : (direction * sign * Mathf.Lerp(.55f, 1.1f, angle) + tangent * (Next() * 2f - 1f) * .85f).normalized;
                    float speed = Mathf.Lerp(1.1f, 3.8f, strength) * Mathf.Lerp(.72f, 1.24f, Next());
                    _sparks.Spawn(new Particle
                    {
                        Position = position + horizontal * .025f,
                        Velocity = horizontal * speed + Vector3.up * Mathf.Lerp(.9f, 2.45f, Next()) * Mathf.Lerp(.75f, 1.15f, strength),
                        Width = Mathf.Lerp(.016f, .034f, strength) * Mathf.Lerp(.8f, 1.2f, Next()),
                        Life = Mathf.Lerp(.30f, .48f, Next()),
                        Floor = floorY
                    },SparkBudget);
                }
            }
            if (_dust == null||DustBudget==0) return;
            int dustCount = Mathf.Min(VfxQualitySettings.Budget(0,2,3,3),impulse < .025f ? 1 : impulse < .075f ? 2 : 3);
            for (int i = 0; i < dustCount; i++)
            {
                float side = Next() * 2f - 1f;
                Vector3 drift = wall ? direction * .38f + tangent * side * .55f :
                    direction * (Next() * 2f - 1f) * .42f + tangent * side * .42f;
                Vector3 origin = new Vector3(position.x, floor + .055f, position.z) + drift * .10f;
                _dust.Spawn(new Particle
                {
                    Position = origin,
                    Velocity = drift * Mathf.Lerp(.65f, 1.35f, strength) + Vector3.up * Mathf.Lerp(.12f, .35f, Next()),
                    Width = Mathf.Lerp(.085f, .18f, strength) * Mathf.Lerp(.8f, 1.15f, Next()),
                    Life = Mathf.Lerp(.24f, .36f, Next()),
                    Floor = floorY,
                    Twist = Next() * Mathf.PI * 2f
                },DustBudget);
            }
        }

        void AdvanceSparks(float dt)
        {
            if (_sparks == null || _sparks.Count == 0) return;
            for (int i = 0; i < _sparks.Particles.Length; i++)
            {
                ref Particle p = ref _sparks.Particles[i];
                if (p.Life <= 0f) continue;
                p.Age += dt;
                if (p.Age >= p.Life) { _sparks.Expire(i); continue; }
                p.Velocity.y -= _profile.Gravity * dt;
                p.Position += p.Velocity * dt;
                if (_radius > 0f)
                {
                    // Prevent a tangential particle crossing the playable rim; this is visual clipping only.
                    float radial = RadialDistance(p.Position);
                    if (radial > _radius && radial > .001f)
                    {
                        Vector3 outward = new Vector3(p.Position.x / radial, 0f, p.Position.z / radial);
                        p.Position.x = outward.x * _radius;
                        p.Position.z = outward.z * _radius;
                        float outwardSpeed = Vector3.Dot(p.Velocity, outward);
                        if (outwardSpeed > 0f) p.Velocity -= outward * outwardSpeed * 1.2f;
                    }
                }
                float floor = FloorAt(p.Position, p.Floor) + FloorClearance;
                if (p.Position.y >= floor) continue;
                p.Position.y = floor;
                Vector3 n = FloorNormal(p.Position);
                float incoming = Vector3.Dot(p.Velocity, n);
                if (incoming >= 0f) continue;
                // Two damped bounces, then extinguish. The surface normal is the analytic radial slope.
                if (p.Bounces >= 2) { _sparks.Expire(i); continue; }
                Vector3 tangential = p.Velocity - n * incoming;
                p.Velocity = tangential * .68f - n * incoming * _profile.Restitution;
                p.Bounces++;
                BounceCount++;
            }
        }

        void AdvanceDust(float dt)
        {
            if (_dust == null || _dust.Count == 0) return;
            for (int i = 0; i < _dust.Particles.Length; i++)
            {
                ref Particle p = ref _dust.Particles[i];
                if (p.Life <= 0f) continue;
                p.Age += dt;
                if (p.Age >= p.Life) { _dust.Expire(i); continue; }
                p.Position += p.Velocity * dt;
                p.Velocity *= Mathf.Exp(-3f * dt);
                p.Position.y = Mathf.Max(p.Position.y, FloorAt(p.Position, p.Floor) + .055f);
            }
        }

        /// <summary>Advance bounded visual-only substeps and refresh both meshes. No simulation clock writes.</summary>
        internal void Advance(float dt)
        {
            if (!_initialized || _reducedMotion || !isActiveAndEnabled || !Finite(dt) || dt < 0f) return;
            _sparks?.Trim(SparkBudget);_dust?.Trim(DustBudget);
            // A long frame expires old effects quickly without an unbounded visual catch-up.
            if (dt >= .5f) { Clear(); return; }
            int steps = Mathf.Min(60, Mathf.CeilToInt(dt / MaxStep));
            if (steps > 0)
            {
                float step = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    AdvanceSparks(step);
                    AdvanceDust(step);
                }
            }
            _sparks?.Draw(_camera, _profile, true);
            _dust?.Draw(_camera, _profile, false);
        }

        void LateUpdate() => Advance(Time.unscaledDeltaTime);

        /// <summary>Immediately remove all transient particles when presentation changes.</summary>
        internal void Clear()
        {
            _sparks?.Clear();
            _dust?.Clear();
            BounceCount = 0;
        }

        /// <summary>Disable all moving contact particles in the reduced-motion presentation.</summary>
        internal void SetReducedMotion(bool enabled)
        {
            if (_reducedMotion == enabled) return;
            _reducedMotion = enabled;
            Clear();
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            _sparks?.Dispose();
            _dust?.Dispose();
            if (_ownsProfile && _profile) Destroy(_profile);
        }
    }
}
