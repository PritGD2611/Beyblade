using System;
using UnityEngine;
using UnityEngine.Rendering;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace BeybladeCombat
{
    /// <summary>Optional runtime overlay. Consumes authoritative snapshots without changing physics.</summary>
    [DisallowMultipleComponent]
    public sealed class SimulationDebugView : MonoBehaviour
    {
        const int RingSegments = 96;
        const int LinesPerTop = 4;
        const int ContactCapacity = 16;
        const int FirstContactLine = 1 + 2 * LinesPerTop;
        const int LineCount = FirstContactLine + ContactCapacity;
        const float ContactLifetime = 1.25f;

        [SerializeField] Material lineMaterial = null;
        readonly LineRenderer[] lines = new LineRenderer[LineCount];
        readonly Vector3[] ringPoints = new Vector3[RingSegments];
        readonly Contact[] contacts = new Contact[ContactCapacity];
        Material ownedMaterial;
        MaterialPropertyBlock tint;
        GameObject root;
        TopSpec specA, specB;
        StadiumSpec stadium;
        BattleSimulation boundSimulation;
        Func<float, float> surfaceHeight;
        float scale = 10f;
        bool configured, visible, ringDirty = true, shaderWarning;
        int nextContact;
        long calls, substeps, callTicks, activeTicks, peakTicks;

        struct Contact
        {
            public Impact Impact;
            public double Expires;
        }

        public bool Visible => visible;
        public long MeasuredCalls => calls;
        public long MeasuredSubsteps => substeps;
        public double MeanCallMilliseconds => calls == 0 ? 0 : callTicks * 1000d / Stopwatch.Frequency / calls;
        public double MeanSubstepMicroseconds => substeps == 0 ? 0 : activeTicks * 1000000d / Stopwatch.Frequency / substeps;
        public double PeakCallMilliseconds => peakTicks * 1000d / Stopwatch.Frequency;
        public string TimingSummary => substeps == 0
            ? "Physics timing: no substeps sampled"
            : $"Match step {MeanCallMilliseconds:F3} ms avg / {PeakCallMilliseconds:F3} ms peak  |  {MeanSubstepMicroseconds:F1} us/substep ({substeps} ticks)";

        /// <summary>Configure the displayed geometry. Height callback receives world radial distance
        /// and returns world height; omit it to approximate the bank as a parabola.</summary>
        public void Configure(TopSpec a, TopSpec b, StadiumSpec stadium, float worldScale = 10f,
            Func<float, float> surfaceHeight = null)
        {
            if (worldScale <= 0f || float.IsNaN(worldScale) || float.IsInfinity(worldScale))
                throw new ArgumentOutOfRangeException(nameof(worldScale));
            specA = a;
            specB = b;
            this.stadium = stadium;
            scale = worldScale;
            this.surfaceHeight = surfaceHeight;
            configured = true;
            ringDirty = true;
            ClearImpacts();
            HideLines();
        }

        /// <summary>Optional event subscription. Call RecordImpact manually instead for network/replay events.
        /// Binding never advances or automatically renders a simulation.</summary>
        public void Bind(BattleSimulation simulation)
        {
            if (boundSimulation == simulation) return;
            if (boundSimulation != null) boundSimulation.Collided -= RecordImpact;
            boundSimulation = simulation;
            if (boundSimulation != null) boundSimulation.Collided += RecordImpact;
            ClearImpacts();
        }

        public void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            if (!value)
            {
                ClearImpacts();
                HideLines();
            }
        }

        public void ClearImpacts()
        {
            Array.Clear(contacts, 0, contacts.Length);
            nextContact = 0;
            for (int i = FirstContactLine; i < lines.Length; i++)
                if (lines[i]) lines[i].enabled = false;
        }

        public void RecordImpact(Impact impact)
        {
            if (!visible || !configured || !isActiveAndEnabled) return;
            contacts[nextContact] = new Contact
            {
                Impact = impact,
                Expires = Time.unscaledTimeAsDouble + ContactLifetime
            };
            nextContact = (nextContact + 1) % ContactCapacity;
        }

        /// <summary>Render current snapshots; safe for offline, network and replay data.</summary>
        public void Render(TopState a, TopState b)
        {
            if (!visible || !configured || !isActiveAndEnabled || !EnsurePool()) return;
            DrawArena();
            DrawTop(1, a, specA, new Color(.15f, .9f, 1f));
            DrawTop(1 + LinesPerTop, b, specB, new Color(1f, .45f, .15f));
            DrawContacts();
        }

        /// <summary>Wrap the caller's normal match.Step(dt) call, exactly once.
        /// Cost includes match bookkeeping and synchronous impact subscribers.</summary>
        public void MeasureStep(BattleMatch match, float dt)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            float before = match.Simulation.Elapsed;
            long start = Stopwatch.GetTimestamp();
            match.Step(dt);
            long duration = Stopwatch.GetTimestamp() - start;
            long advanced = Math.Max(0L, (long)Math.Round(
                (match.Simulation.Elapsed - before) / (double)BattleSimulation.FixedDelta));
            calls++;
            callTicks += duration;
            if (duration > peakTicks) peakTicks = duration;
            if (advanced > 0)
            {
                substeps += advanced;
                activeTicks += duration;
            }
        }

        public void ResetTiming()
        {
            calls = substeps = callTicks = activeTicks = peakTicks = 0;
        }

        bool EnsurePool()
        {
            if (root) return true;
            Material material = lineMaterial;
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader || !shader.isSupported) shader = Shader.Find("Sprites/Default");
                if (!shader || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader || !shader.isSupported)
                {
                    if (!shaderWarning)
                        Debug.LogWarning("Simulation debug overlay: no suitable line shader. Assign a line material.", this);
                    shaderWarning = true;
                    return false;
                }
                ownedMaterial = new Material(shader) { name = "Simulation Debug Lines" };
                material = ownedMaterial;
            }
            tint = new MaterialPropertyBlock();
            root = new GameObject("Simulation Debug Overlay");
            root.layer = gameObject.layer;
            root.transform.SetParent(transform, false);
            for (int i = 0; i < lines.Length; i++)
            {
                var child = new GameObject("Debug Line " + i);
                child.layer = root.layer;
                child.transform.SetParent(root.transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.startColor = line.endColor = Color.white;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.lightProbeUsage = LightProbeUsage.Off;
                line.reflectionProbeUsage = ReflectionProbeUsage.Off;
                line.enabled = false;
                lines[i] = line;
            }
            ringDirty = true;
            return true;
        }

        float Height(float worldRadius)
        {
            if (surfaceHeight != null) return surfaceHeight(worldRadius);
            float radius = stadium.Radius * scale;
            return radius > 0f
                ? worldRadius * worldRadius / (2f * radius) * Mathf.Tan(stadium.Banking * Mathf.Deg2Rad)
                : 0f;
        }

        Vector3 Point(Vector2 p, float lift)
        {
            Vector2 world = p * scale;
            return new Vector3(world.x, Height(world.magnitude) + lift, world.y);
        }

        LineRenderer Style(int index, int count, Color color, float width, bool loop = false)
        {
            var line = lines[index];
            if (line.positionCount != count) line.positionCount = count;
            line.loop = loop;
            line.widthMultiplier = width * scale;
            // Use material tint rather than relying on vertex color support in URP shaders.
            tint.Clear();
            tint.SetColor("_Color", color);
            tint.SetColor("_BaseColor", color);
            line.SetPropertyBlock(tint);
            line.enabled = true;
            return line;
        }

        void DrawArena()
        {
            if (!ringDirty)
            {
                lines[0].enabled = true;
                return;
            }
            float radius = stadium.Radius * scale;
            float height = Height(radius) + Mathf.Max(0f, stadium.WallHeight) * scale + .008f * scale;
            for (int i = 0; i < ringPoints.Length; i++)
            {
                float angle = i * 2f * Mathf.PI / ringPoints.Length;
                ringPoints[i] = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            }
            var line = Style(0, RingSegments, new Color(.25f, .9f, .65f), .003f, true);
            line.SetPositions(ringPoints);
            ringDirty = false;
        }

        void DrawTop(int index, TopState state, TopSpec spec, Color color)
        {
            Vector3 ground = Point(state.Position, (.008f + Mathf.Max(0,state.Height)) * scale);
            // Match the arena's rendered wobble/rotation to indicate the nominal tilted COM.
            Vector3 com = ground + Quaternion.Euler(state.Wobble, state.Rotation, 0f)
                * Vector3.up * (Mathf.Max(0f, spec.CenterOfMass) * scale);
            float mark = .009f * scale;
            var marker = Style(index, 7, color, .0028f);
            marker.SetPosition(0, ground);
            marker.SetPosition(1, com);
            marker.SetPosition(2, com - Vector3.right * mark);
            marker.SetPosition(3, com + Vector3.right * mark);
            marker.SetPosition(4, com);
            marker.SetPosition(5, com - Vector3.forward * mark);
            marker.SetPosition(6, com + Vector3.forward * mark);

            // Velocity arrow uses 0.20 seconds of projected travel, limited to keep the view readable.
            Vector3 velocity = new Vector3(state.Velocity.x, 0f, state.Velocity.y);
            if (velocity.sqrMagnitude > .000001f)
            {
                Vector3 direction = velocity.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, direction);
                float length = Mathf.Min(velocity.magnitude * .20f, stadium.Radius * .65f) * scale;
                Vector3 end = com + direction * length;
                float head = Mathf.Min(.022f * scale, length * .4f);
                var arrow = Style(index + 1, 5, color, .0034f);
                arrow.SetPosition(0, com);
                arrow.SetPosition(1, end);
                arrow.SetPosition(2, end - direction * head + side * head * .55f);
                arrow.SetPosition(3, end);
                arrow.SetPosition(4, end - direction * head - side * head * .55f);
            }
            else lines[index + 1].enabled = false;

            float stability = Mathf.Clamp01(state.Stability);
            float width = Mathf.Max(.04f, spec.Radius * 2f) * scale;
            Vector3 barStart = com + Vector3.up * (.045f * scale) - Vector3.right * (width * .5f);
            var track = Style(index + 2, 2, new Color(.26f, .26f, .30f), .005f);
            track.SetPosition(0, barStart);
            track.SetPosition(1, barStart + Vector3.right * width);
            if (stability > 0f)
            {
                var fill = Style(index + 3, 2, Color.Lerp(Color.red, Color.green, stability), .006f);
                // Tiny vertical offset avoids z-fighting with the background track.
                Vector3 start = barStart + Vector3.up * (.002f * scale);
                fill.SetPosition(0, start);
                fill.SetPosition(1, start + Vector3.right * (width * stability));
            }
            else lines[index + 3].enabled = false;
        }

        void DrawContacts()
        {
            double now = Time.unscaledTimeAsDouble;
            for (int i = 0; i < contacts.Length; i++)
            {
                int index = FirstContactLine + i;
                Contact contact = contacts[i];
                if (contact.Expires <= now)
                {
                    lines[index].enabled = false;
                    continue;
                }
                Impact impact = contact.Impact;
                bool wall = impact.B < 0;
                Vector3 p = Point(impact.Point, .018f * scale);
                if (wall) p += Vector3.up * (Mathf.Max(0f, stadium.WallHeight) * scale);
                float size = Mathf.Clamp(.009f + impact.Impulse * .12f, .009f, .045f) * scale;
                var line = Style(index, 5, wall ? new Color(1f, .3f, .85f) : new Color(1f, .85f, .15f), .003f);
                line.SetPosition(0, p - Vector3.right * size);
                line.SetPosition(1, p + Vector3.right * size);
                line.SetPosition(2, p);
                line.SetPosition(3, p - Vector3.forward * size);
                line.SetPosition(4, p + Vector3.forward * size);
            }
        }

        void HideLines()
        {
            foreach (var line in lines)
                if (line) line.enabled = false;
        }

        void OnDisable()
        {
            ClearImpacts();
            HideLines();
        }

        void OnDestroy()
        {
            Bind(null);
            if (root) Destroy(root);
            if (ownedMaterial) Destroy(ownedMaterial);
        }
    }
}
