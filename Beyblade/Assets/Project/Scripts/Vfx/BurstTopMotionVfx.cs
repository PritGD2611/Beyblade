using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Fixed, stage-owned ribbons for actual observed poses of every competitor.
    /// No colliders, random draws, simulation writes, or per-frame managed arrays.</summary>
    public sealed class BurstTopMotionVfx : MonoBehaviour
    {
        const int MaxSamples = 96;
        const int Trail = 0, Blur = 1, OuterBlur = 2, Aura = 3, Jet = 4,
            JetSide = 5, Scrape = 6, ScrapeSide = 7, Overlap = 8, OverlapSide = 9, Lines = 10;
        sealed class Slot
        {
            public readonly LineRenderer[] Ribbons = new LineRenderer[Lines];
            public readonly Vector3[] Positions = new Vector3[MaxSamples];
            public readonly float[] Times = new float[MaxSamples];
            public readonly Gradient Gradient = new Gradient();
            public readonly GradientColorKey[] Colors = new GradientColorKey[3];
            public readonly GradientAlphaKey[] Alphas = new GradientAlphaKey[3];
            public int Head, Count;
            public bool Live, Grounded;
            public Vector3 Position, Ground, Last;
            public Vector2 Velocity;
            public float Radius, Rotation, Rpm, Stability, Momentum;
            public Color Tint;
            public LineRenderer Marker;
            public int Index(int age) => (Head - age + MaxSamples) % MaxSamples;
        }

        Slot[] _slots;
        Material _material;
        TopMotionVfxProfile _profile;
        bool _ownsProfile;
        float _clock, _life, _sampleInterval;
        int _budget, _steps;
        VfxQualityTier _tier;

        /// <summary>Allocate only at arena construction; capacity is two through eight.</summary>
        public void Initialize(int capacity)
        {
            capacity = Mathf.Clamp(capacity, 2, 8);
            if (_slots != null && _slots.Length == capacity) return;
            ReleaseSlots();
            if (!_material)
            {
                var shader = Resources.Load<Shader>("BCSAdditiveEnergyRibbon");
                if (!shader || !shader.isSupported) return;
                _profile = Resources.Load<TopMotionVfxProfile>("Vfx/TopMotionVfxProfile");
                if (!_profile) { _profile = ScriptableObject.CreateInstance<TopMotionVfxProfile>(); _ownsProfile = true; }
                _material = new Material(shader) { name = "Top motion HDR ribbons" };
                _material.SetFloat("_Gain", Mathf.Clamp(_profile.HdrGain, 1f, 4f));
            }
            _slots = new Slot[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var slot = _slots[i] = new Slot();
                for (int j = 0; j < Lines; j++)
                {
                    var node = new GameObject("Top motion " + i + " ribbon " + j, typeof(LineRenderer));
                    node.transform.SetParent(transform, false);
                    var line = slot.Ribbons[j] = node.GetComponent<LineRenderer>();
                    line.sharedMaterial = _material;
                    line.useWorldSpace = true;
                    line.alignment = LineAlignment.View;
                    line.textureMode = LineTextureMode.Stretch;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    line.lightProbeUsage = LightProbeUsage.Off;
                    line.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    line.numCornerVertices = j == Trail ? 2 : 0;
                    line.widthCurve = j == Trail || j == Jet || j == JetSide || j == Scrape || j == ScrapeSide
                        ? new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.45f, .68f), new Keyframe(1f, .02f))
                        : AnimationCurve.Constant(0f, 1f, 1f);
                    line.enabled = false;
                }
            }
            ReadQuality();
        }

        void ReadQuality()
        {
            _tier = VfxQualitySettings.Tier;
            _life = Mathf.Clamp(_profile.TrailSeconds * VfxQualitySettings.Scale(.75f, .9f, 1f, 1.15f), 1.5f, 3f);
            _budget = VfxQualitySettings.Budget(24, 40, 64, MaxSamples);
            _steps = VfxQualitySettings.Budget(12, 18, 25, 33);
            _sampleInterval = _life / (_budget - 2);
        }

        void RefreshQuality()
        {
            if (_tier == VfxQualitySettings.Tier) return;
            Clear();
            ReadQuality();
        }

        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Valid(Vector3 x) => Finite(x.x) && Finite(x.y) && Finite(x.z);
        static Color SafeTint(Color tint) => Finite(tint.r) && Finite(tint.g) && Finite(tint.b)
            ? new Color(Mathf.Clamp01(tint.r), Mathf.Clamp01(tint.g), Mathf.Clamp01(tint.b), 1f) : Color.cyan;

        /// <summary>Supply world-space presentation coordinates, signed RPM, and authoritative momentum.
        /// Supply the actual ground marker to follow its banked/notched geometry.</summary>
        public void Observe(int slot, Vector3 position, Vector3 groundPosition, float radius, float rotation,
            float signedRpm, float stability, Vector2 velocity, bool grounded, Color tint, bool live,
            float momentum = 0f, LineRenderer marker = null)
        {
            if (_slots == null || slot < 0 || slot >= _slots.Length) return;
            RefreshQuality();
            var s = _slots[slot];
            if (!live || !Valid(position) || !Valid(groundPosition) || !Finite(radius) || !Finite(rotation) ||
                !Finite(signedRpm) || !Finite(stability) || !Finite(velocity.x) || !Finite(velocity.y))
            { Hide(s); return; }
            radius = Mathf.Clamp(radius, .08f, .85f);
            if (s.Live && (position - s.Last).sqrMagnitude > radius * radius * 9f) Hide(s);
            s.Live = true;
            s.Position = s.Last = position;
            s.Ground = groundPosition;
            s.Radius = radius;
            s.Rotation = rotation;
            s.Rpm = signedRpm;
            s.Stability = Mathf.Clamp01(stability);
            s.Momentum = Finite(momentum) ? Mathf.Clamp01(momentum) : 0f;
            s.Velocity = velocity;
            s.Grounded = grounded;
            s.Tint = SafeTint(tint);
            s.Marker = marker;
            Vector3 head = position + Vector3.up * _profile.TrailLift;
            while (s.Count > 0 && _clock - s.Times[s.Index(s.Count - 1)] >= _life) s.Count--;
            if (s.Count == 0 || (_clock - s.Times[s.Head] >= _sampleInterval &&
                (head - s.Positions[s.Head]).sqrMagnitude >= _profile.SampleDistance * _profile.SampleDistance))
            {
                s.Head = (s.Head + 1) % MaxSamples;
                s.Positions[s.Head] = head;
                s.Times[s.Head] = _clock;
                s.Count = Mathf.Min(s.Count + 1, _budget);
            }
        }

        float Power(Slot s) => Mathf.InverseLerp(100f, Mathf.Max(101f, BattleTuning.Current.ReferenceRpm), Mathf.Abs(s.Rpm));
        float Speed(Slot s) => Mathf.Clamp01(s.Velocity.magnitude / Mathf.Max(.1f, _profile.FullSpeed));

        /// <summary>Advance cosmetic aging and evaluate overlap after observations. No physics stepping.</summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (_slots == null) return;
            RefreshQuality();
            if (Finite(unscaledDeltaTime) && unscaledDeltaTime > 0f) _clock += unscaledDeltaTime;
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                if (!s.Live) continue;
                while (s.Count > 0 && _clock - s.Times[s.Index(s.Count - 1)] >= _life) s.Count--;
                DrawTop(s, i);
                DrawOverlap(i);
            }
        }

        void DrawTop(Slot s, int slot)
        {
            float power = Power(s), speed = Speed(s);
            float charge = 1f + s.Momentum * _profile.MomentumGlow;
            Vector3 center = s.Position + Vector3.up * _profile.TrailLift;
            bool spinning = Mathf.Abs(s.Rpm) >= 100f;
            DrawTrail(s, center, power, speed, charge);
            float sign = s.Rpm < 0f ? -1f : 1f;
            // Several partial bright streaks follow the supplied physical rotation; the center remains clear.
            if (spinning)
            {
                Arc(s.Ribbons[Blur], center, s.Radius * 1.13f, -s.Rotation, sign * (95f + 155f * power),
                    _profile.SpinWidth * Mathf.Lerp(.22f, 1f, power), s.Tint, .1f + .7f * power);
                if (_tier >= VfxQualityTier.Medium)
                    Arc(s.Ribbons[OuterBlur], center + Vector3.up * .018f, s.Radius * 1.27f,
                        -s.Rotation + 165f, sign * (70f + 100f * power), _profile.SpinWidth * (.2f + .35f * power),
                        Color.Lerp(s.Tint, Color.white, .32f), .55f * power);
                else s.Ribbons[OuterBlur].enabled = false;
                // Fatigue red-shifts the narrow aura, never the identity ring or trail.
                float fatigue = 1f - Mathf.Clamp01(s.Stability / Mathf.Max(.05f, _profile.FatigueThreshold));
                Color aura = Color.Lerp(s.Tint, new Color(1f, .15f, .08f), fatigue * .8f);
                Arc(s.Ribbons[Aura], center + Vector3.up * .025f, s.Radius * 1.04f, 0f, 360f,
                    _profile.SpinWidth * (.18f + .32f * power), aura, _profile.AuraOpacity * power);
            }
            else { s.Ribbons[Blur].enabled = s.Ribbons[OuterBlur].enabled = s.Ribbons[Aura].enabled = false; }

            float magnitude = s.Velocity.magnitude;
            Vector3 direction = magnitude > .001f ? new Vector3(s.Velocity.x, 0f, s.Velocity.y) / magnitude : Vector3.zero;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            if (spinning && magnitude >= _profile.DashSpeed && _tier >= VfxQualityTier.Medium)
            {
                var blueWhite = new Color(.55f, .93f, 1f);
                Vector3 start = center - direction * s.Radius * .75f;
                float length = s.Radius * _profile.JetLength * Mathf.Lerp(.5f, 1f, speed);
                Streak(s.Ribbons[Jet], start, start - direction * length, _profile.SpinWidth * .75f,
                    blueWhite, Mathf.Clamp01(speed * charge));
                if (_tier >= VfxQualityTier.High)
                    Streak(s.Ribbons[JetSide], start + side * s.Radius * .35f,
                        start + side * s.Radius * .2f - direction * length * .7f,
                        _profile.SpinWidth * .32f, blueWhite, .65f * speed);
                else s.Ribbons[JetSide].enabled = false;
            }
            else s.Ribbons[Jet].enabled = s.Ribbons[JetSide].enabled = false;

            if (spinning && s.Grounded && magnitude >= _profile.ScrapeSpeed && _tier >= VfxQualityTier.Medium)
            {
                Spark(s.Ribbons[Scrape], s, direction, side, slot * .37f, speed);
                if (_tier >= VfxQualityTier.High) Spark(s.Ribbons[ScrapeSide], s, direction, -side, slot * .37f + .5f, speed);
                else s.Ribbons[ScrapeSide].enabled = false;
            }
            else s.Ribbons[Scrape].enabled = s.Ribbons[ScrapeSide].enabled = false;
        }

        void DrawTrail(Slot s, Vector3 head, float power, float speed, float charge)
        {
            var line = s.Ribbons[Trail];
            if (s.Count == 0 || Mathf.Abs(s.Rpm) < 100f) { line.enabled = false; return; }
            // Insert the most recent real pose between fixed-budget history samples.
            bool addHead = (head - s.Positions[s.Head]).sqrMagnitude > .000001f;
            int count = addHead ? 1 : 0;
            int samples = 0;
            float length = 0f, maxLength = s.Radius * _profile.TrailRadiusLimit;
            Vector3 last = head, tail = head;
            for (int i = 0; i < s.Count; i++)
            {
                Vector3 next = s.Positions[s.Index(i)];
                float segment = Vector3.Distance(last, next);
                samples++;
                if (length + segment > maxLength)
                {
                    tail = Vector3.Lerp(last, next, (maxLength - length) / Mathf.Max(.00001f, segment));
                    break;
                }
                length += segment;
                last = tail = next;
            }
            count += samples;
            if (count < 2) { line.enabled = false; return; }
            if (line.positionCount != count) line.positionCount = count;
            int offset = addHead ? 1 : 0;
            if (addHead) line.SetPosition(0, head);
            for (int i = 0; i < samples - 1; i++) line.SetPosition(i + offset, s.Positions[s.Index(i)]);
            line.SetPosition(count - 1, tail);
            float fade = 1f - Mathf.Clamp01((_clock - s.Times[s.Head]) / _life);
            line.widthMultiplier = _profile.TrailWidth * (.22f + .78f * speed) * (.35f + .65f * power)
                * Mathf.Lerp(1f, 1.35f, s.Momentum) * fade;
            float alpha = Mathf.Clamp01((.13f + .5f * speed + .2f * power) * charge) * fade;
            s.Colors[0] = new GradientColorKey(Color.Lerp(s.Tint, Color.white, .28f), 0f);
            s.Colors[1] = new GradientColorKey(s.Tint, .35f);
            s.Colors[2] = new GradientColorKey(s.Tint, 1f);
            s.Alphas[0] = new GradientAlphaKey(alpha, 0f);
            s.Alphas[1] = new GradientAlphaKey(alpha * .48f, .5f);
            s.Alphas[2] = new GradientAlphaKey(0f, 1f);
            s.Gradient.SetKeys(s.Colors, s.Alphas);
            line.colorGradient = s.Gradient;
            line.enabled = true;
        }

        void Arc(LineRenderer line, Vector3 center, float radius, float start, float sweep, float width, Color tint, float alpha)
        {
            if (line.positionCount != _steps) line.positionCount = _steps;
            for (int i = 0; i < _steps; i++)
            {
                float a = (start + sweep * i / (_steps - 1)) * Mathf.Deg2Rad;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            line.widthMultiplier = width;
            SetColors(line, tint, alpha, Mathf.Abs(sweep) >= 359f ? alpha : alpha * .05f);
            line.enabled = alpha > .005f;
        }

        static void SetColors(LineRenderer line, Color tint, float startAlpha, float endAlpha)
        {
            Color start = Color.Lerp(tint, Color.white, .16f);
            start.a = Mathf.Clamp01(startAlpha); tint.a = Mathf.Clamp01(endAlpha);
            line.startColor = start; line.endColor = tint;
        }

        static void Streak(LineRenderer line, Vector3 start, Vector3 end, float width, Color tint, float alpha)
        {
            if (line.positionCount != 2) line.positionCount = 2;
            line.SetPosition(0, start); line.SetPosition(1, end);
            line.widthMultiplier = width;
            SetColors(line, tint, alpha, 0f);
            line.enabled = alpha > .005f;
        }

        void Spark(LineRenderer line, Slot s, Vector3 direction, Vector3 side, float phase, float speed)
        {
            float t = Mathf.Repeat(_clock * _profile.SparkRate + phase, 1f);
            Vector3 end = s.Ground + Vector3.up * (.025f + .09f * t) - direction * (s.Radius * t * .65f)
                + side * (s.Radius * .25f * t);
            Vector3 start = end + direction * _profile.SparkLength * (1f - .6f * t);
            Streak(line, start, end, .02f, Color.Lerp(new Color(1f, .57f, .12f), Color.white, 1f - t), speed * (1f - t));
        }

        float RingRadius(Slot s) => s.Radius * Mathf.Clamp(BattleTuning.Current.ContactVisualRadiusMultiplier, 1f, 1.5f);

        void DrawOverlap(int slot)
        {
            Slot s = _slots[slot];
            var a = s.Ribbons[Overlap]; var b = s.Ribbons[OverlapSide];
            if (!s.Grounded) { a.enabled = b.enabled = false; return; }
            float radius = RingRadius(s), best = float.PositiveInfinity;
            Slot rival = null;
            Vector2 delta = Vector2.zero;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (i == slot || !_slots[i].Live || !_slots[i].Grounded) continue;
                Slot other = _slots[i];
                Vector3 d = other.Ground - s.Ground;
                Vector2 offset = new Vector2(d.x, d.z);
                float distance = offset.magnitude, normalized = distance / Mathf.Max(.001f, radius + RingRadius(other));
                if (normalized <= 1f && normalized < best)
                { best = normalized; rival = other; delta = offset; }
            }
            if (rival == null) { a.enabled = b.enabled = false; return; }
            float distanceToRival = delta.magnitude, otherRadius = RingRadius(rival);
            float direction = distanceToRival > .0001f ? Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg : slot * 45f;
            float cosine = (radius * radius + distanceToRival * distanceToRival - otherRadius * otherRadius)
                / Mathf.Max(.0001f, 2f * radius * distanceToRival);
            float angle = Mathf.Min(85f, Mathf.Acos(Mathf.Clamp(cosine, -1f, 1f)) * Mathf.Rad2Deg);
            float brightness = Mathf.Lerp(.5f, .9f, Mathf.Clamp01((1f - best) * 3f));
            Color tint = Color.Lerp(s.Tint, rival.Tint, .23f);
            if (_tier >= VfxQualityTier.Medium && angle > 14f)
            {
                MarkerArc(a, s, direction - angle, 26f, tint, brightness);
                MarkerArc(b, s, direction + angle, 26f, tint, brightness);
            }
            else
            {
                MarkerArc(a, s, direction, Mathf.Clamp(angle * 2f + 14f, 20f, 70f), tint, brightness);
                b.enabled = false;
            }
        }

        void MarkerArc(LineRenderer line, Slot s, float angle, float span, Color tint, float alpha)
        {
            if (line.positionCount != _steps) line.positionCount = _steps;
            for (int i = 0; i < _steps; i++)
            {
                float degrees = angle - span * .5f + span * i / (_steps - 1);
                Vector3 point;
                if (s.Marker && s.Marker.enabled && s.Marker.positionCount > 2)
                {
                    int count = s.Marker.positionCount;
                    float index = Mathf.Repeat(degrees / 360f, 1f) * count;
                    int p = Mathf.FloorToInt(index) % count;
                    point = Vector3.Lerp(s.Marker.GetPosition(p), s.Marker.GetPosition((p + 1) % count), index - Mathf.Floor(index));
                    if (!s.Marker.useWorldSpace) point = s.Marker.transform.TransformPoint(point);
                    point += Vector3.up * .012f;
                }
                else
                {
                    float radians = degrees * Mathf.Deg2Rad;
                    point = s.Ground + new Vector3(Mathf.Cos(radians) * RingRadius(s), .057f, Mathf.Sin(radians) * RingRadius(s));
                }
                line.SetPosition(i, point);
            }
            line.widthMultiplier = _profile.RingWidth;
            SetColors(line, tint, alpha, alpha * .65f);
            line.enabled = true;
        }

        static void Hide(Slot s)
        {
            s.Live = false; s.Count = 0; s.Marker = null;
            foreach (var line in s.Ribbons) if (line) line.enabled = false;
        }

        /// <summary>Drop all pose history on pause, seek, phase, reduced-motion or stage transitions.</summary>
        public void Clear()
        {
            if (_slots != null) foreach (var s in _slots) Hide(s);
            _clock = 0f;
        }

        void ReleaseSlots()
        {
            if (_slots == null) return;
            Clear();
            foreach (var slot in _slots) foreach (var line in slot.Ribbons) if (line) Release(line.gameObject);
            _slots = null;
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            ReleaseSlots();
            Release(_material);
            if (_ownsProfile) Release(_profile);
        }

        static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
