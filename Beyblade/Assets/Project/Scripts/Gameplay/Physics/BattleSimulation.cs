using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Authoritative fixed-step planar contact solver with surface-relative vertical motion.</summary>
    public sealed class BattleSimulation
    {
        public const float FixedDelta = 1f / 240f;
        private const float RpmToRad = Mathf.PI / 30f;
        private const float Gravity = 9.81f;
        private const float StopRpm = 35f;
        private readonly TopSpec specA, specB;
        private readonly StadiumSpec arena;
        private TopState a, b;
        private Vector2 controlA, controlB;
        private double accumulated;
        private long ticks;
        private bool stepping;

        public TopState A => a;
        public TopState B => b;
        public TopSpec SpecA => specA;
        public TopSpec SpecB => specB;
        public StadiumSpec Arena => arena;
        public Vector2 ControlA => controlA;
        public Vector2 ControlB => controlB;
        public float Elapsed => (float)(ticks * (double)FixedDelta);
        public event Action<Impact> Collided;

        public BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium,
            LaunchSignature launchA, LaunchSignature launchB)
            : this(a, b, stadium, launchA, launchB, null, null) { }

        public BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium,
            LaunchSignature launchA, LaunchSignature launchB, Vector2 spawnA, Vector2 spawnB)
            : this(a, b, stadium, launchA, launchB, (Vector2?)spawnA, spawnB) { }

        private BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium,
            LaunchSignature launchA, LaunchSignature launchB, Vector2? spawnA, Vector2? spawnB)
        {
            specA = Sanitize(a);
            specB = Sanitize(b);
            arena = Sanitize(stadium);
            float separation = Mathf.Min(arena.Radius * 0.63f,
                arena.Radius - Mathf.Max(specA.Radius, specB.Radius) - 0.005f);
            Vector2 pA = spawnA ?? new Vector2(-separation, 0f);
            Vector2 pB = spawnB ?? new Vector2(separation, 0f);
            if (!ValidSpawn(pA, specA) || !ValidSpawn(pB, specB) ||
                (pB - pA).sqrMagnitude < (specA.Radius + specB.Radius) * (specA.Radius + specB.Radius))
                throw new ArgumentException("Spawn positions must be finite, inside the stadium and nonoverlapping.");
            this.a = Launch(specA, launchA, pA, Inward(pA, pB));
            this.b = Launch(specB, launchB, pB, Inward(pB, pA));
        }

        private bool ValidSpawn(Vector2 p, TopSpec spec)
            => IsFinite(p.x) && IsFinite(p.y) && p.sqrMagnitude <=
                (arena.Radius - spec.Radius) * (arena.Radius - spec.Radius);
        private static Vector2 Inward(Vector2 p, Vector2 other)
            => p.sqrMagnitude > 1e-10f ? -p.normalized : (other - p).normalized;

        /// <summary>Persistent world-space input; magnitude is clamped to one, zero is neutral.
        /// Control affects only grounded spinning tops and consumes rotational energy.</summary>
        public void SetControl(int slot, Vector2 direction)
        {
            if (slot != 0 && slot != 1) throw new ArgumentOutOfRangeException(nameof(slot));
            if (!IsFinite(direction.x) || !IsFinite(direction.y)) direction = Vector2.zero;
            // Rescale first to avoid overflow for extremely large finite inputs.
            float largest = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            if (largest > 1f) direction /= largest;
            if (largest > 1f || direction.sqrMagnitude > 1f) direction.Normalize();
            if (slot == 0) controlA = direction;
            else controlB = direction;
        }

        /// <summary>Advance by elapsed seconds. Fractional ticks carry over; never drop simulation time.</summary>
        public void Step(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (stepping)
                throw new InvalidOperationException("Cannot step recursively from an impact handler.");
            accumulated += dt;
            stepping = true;
            try
            {
                while (accumulated + 1e-10 >= FixedDelta)
                {
                    accumulated = Math.Max(0d, accumulated - FixedDelta);
                    ++ticks;
                    Advance(ref a, specA, controlA);
                    Advance(ref b, specB, controlB);
                    ResolveContact();
                    ResolveWall(ref a, specA, 0);
                    ResolveWall(ref b, specB, 1);
                    FinalizeState(ref a, specA);
                    FinalizeState(ref b, specB);
                }
            }
            finally { stepping = false; }
        }

        private static TopState Launch(TopSpec spec, LaunchSignature launch, Vector2 position, Vector2 inward)
        {
            float quality = Mathf.Clamp01(Finite(launch.Quality, 0.5f));
            float tilt = Mathf.Clamp(Mathf.Abs(Finite(launch.Angle, 0f)), 0f, 65f);
            float rpm = Mathf.Clamp(Finite(launch.Rpm, 0f), 0f, 16000f);
            float aim = Mathf.Repeat(Finite(launch.Aim, 0f), 360f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(inward.x * Mathf.Cos(aim) - inward.y * Mathf.Sin(aim),
                inward.x * Mathf.Sin(aim) + inward.y * Mathf.Cos(aim));
            float travel = (0.55f + tilt * 0.047f) * Mathf.Sqrt(spec.Attack * spec.Grip)
                * Mathf.Lerp(0.65f, 1.2f, quality) * Mathf.Sqrt(rpm / 1000f);
            var state = new TopState
            {
                Position = position,
                Velocity = direction * Mathf.Min(travel, 4f),
                Rpm = rpm,
                Stability = Mathf.Clamp01(0.76f + quality * 0.24f - tilt * 0.008f),
                Wobble = tilt * 0.42f,
                // Launcher release drops the tip only a few millimetres. This is
                // initial launch energy, not a recurring force or a player jump.
                Height = 0.003f + 0.006f * tilt / 65f + 0.003f * (1f - quality)
            };
            FinalizeState(ref state, spec);
            return state;
        }

        private void Advance(ref TopState s, TopSpec spec, Vector2 control)
        {
            if (Inactive(s)) return;
            float dt = FixedDelta;
            float radius = s.Position.magnitude;
            // A bowl provides a gradual inward restoring acceleration, with more banking near its edge.
            AdvanceVertical(ref s, spec, dt);
            float bank = Mathf.Sin(arena.Banking * Mathf.Deg2Rad);
            Vector2 inward = -s.Position / Mathf.Max(arena.Radius, radius);
            Vector2 acceleration = s.Grounded ? inward * (Gravity * bank) : Vector2.zero;
            // A tilted spinning tip drifts perpendicular to its radial heading. The spin direction reverses that drift.
            float spinSupport = Mathf.Clamp01(s.Rpm / 700f);
            float orbit = Mathf.Clamp01(s.Wobble / 25f) * spinSupport * spec.Attack * 1.1f;
            if (s.Grounded) acceleration += Perp(inward) * (Sign(spec) * orbit);
            s.Velocity += acceleration * dt;
            float drag = (0.22f + arena.Friction * 0.44f) / Mathf.Sqrt(spec.Grip)
                + (1f - s.Stability) * 0.8f;
            s.Velocity *= Mathf.Exp(-(s.Grounded ? drag : .04f) * dt);
            if (s.Grounded && control.sqrMagnitude > 1e-8f)
                ApplyControl(ref s, spec, control, dt);
            s.Position += s.Velocity * dt;

            // Rolling-tip and bearing loss act as a small opposing torque. Air drag grows with omega squared.
            float omega = s.Rpm * RpmToRad;
            float inertia = Inertia(spec);
            float surfaceTorque = s.Grounded ? spec.Mass * Gravity * 0.000055f *
                (0.45f + arena.Friction) * Mathf.Sqrt(spec.Grip) / spec.Stamina
                : 0f;
            float airTorque = 1.8e-10f * omega * omega * Mathf.Pow(spec.Radius / 0.035f, 3f) / spec.Stamina;
            float support = GyroSupport(spec, omega);
            float recovery = (0.12f + 0.16f * spec.Balance) * support;
            float instability = (1f - support) * 0.45f / spec.Balance;
            s.Stability = Mathf.Clamp01(s.Stability + (recovery * (1f - s.Stability) - instability) * dt);
            float desiredWobble = (1f - s.Stability) * 42f + (1f - support) * 24f;
            s.Wobble = Mathf.Lerp(s.Wobble, desiredWobble, 1f - Mathf.Exp(-2.1f * dt));
            float scrapeAngle = Mathf.Atan2(spec.CenterOfMass * 0.85f, spec.Radius) * Mathf.Rad2Deg;
            float scrape = Mathf.Clamp01((s.Wobble - scrapeAngle) / 22f);
            if (scrape > 0f && s.Grounded)
            {
                s.ScrapingTime += dt;
                s.Velocity *= Mathf.Exp(-2.5f * scrape * dt);
                surfaceTorque += spec.Mass * Gravity * spec.Radius * 0.032f * scrape * (0.5f + arena.Friction);
            }
            float newOmega = Mathf.Max(0f, omega - (surfaceTorque + airTorque) / inertia * dt);
            s.Rotation = Mathf.Repeat(s.Rotation + Sign(spec) * (omega + newOmega) * 0.5f * Mathf.Rad2Deg * dt, 360f);
            s.Rpm = newOmega / RpmToRad;
            s.BurstStress = Mathf.Max(0f, s.BurstStress - 0.16f * dt);
        }

        // L/(mgh) is the inverse gravity-driven precession rate in seconds.
        // Reference bands are calibrated to the previous 35mm top's RPM curve.
        private static float GyroSupport(TopSpec spec, float omega)
        {
            float inversePrecession = Inertia(spec) * Mathf.Abs(omega) /
                (spec.Mass * Gravity * spec.CenterOfMass);
            return Mathf.Clamp01((inversePrecession - .028f) / .152f);
        }

        private static void AdvanceVertical(ref TopState s, TopSpec spec, float dt)
        {
            if (s.Grounded) return;
            s.Height += s.VerticalVelocity * dt - .5f * Gravity * dt * dt;
            s.VerticalVelocity -= Gravity * dt;
            if (s.Height > 0f) return;
            float speed = Mathf.Max(0f, -s.VerticalVelocity);
            s.Height = s.VerticalVelocity = 0f;
            s.Grounded = true;
            s.LandingImpulse = spec.Mass * speed;
            s.LandingCount++;
            s.Stability = Mathf.Clamp01(s.Stability - speed * .025f / spec.Balance);
            s.Wobble = Mathf.Min(85f, s.Wobble + speed * 1.2f / spec.Balance);
            s.Velocity *= Mathf.Clamp01(1f - speed * .025f * spec.Grip);
        }

        private static void ApplyControl(ref TopState s, TopSpec spec, Vector2 direction, float dt)
        {
            float omega = s.Rpm * RpmToRad;
            float inertia = Inertia(spec);
            float spinEnergy = .5f * inertia * omega * omega;
            // No free thrust: steering transfers positive linear work from spin,
            // with a continuous tip-slip loss even when steering against velocity.
            float support = GyroSupport(spec, omega);
            Vector2 dv = direction * (1.15f * Mathf.Sqrt(spec.Grip) *
                Mathf.Lerp(.25f, 1f, support) * Mathf.Lerp(.35f, 1f, s.Stability) * dt);
            float slip = spec.Mass * .12f * direction.magnitude * dt;
            float upperCost = spec.Mass * (s.Velocity.magnitude * dv.magnitude + .5f * dv.sqrMagnitude) + slip;
            float fraction = upperCost > 0f ? Mathf.Clamp01(spinEnergy / upperCost) : 0f;
            dv *= fraction;
            Vector2 velocity = s.Velocity + dv;
            float work = .5f * spec.Mass * (velocity.sqrMagnitude - s.Velocity.sqrMagnitude);
            float cost = Mathf.Min(spinEnergy, Mathf.Max(0f, work) + slip * fraction);
            s.Velocity = velocity;
            s.Rpm = Mathf.Sqrt(Mathf.Max(0f, 2f * (spinEnergy - cost) / inertia)) / RpmToRad;
            s.ControlEnergySpent += cost;
            s.Stability = Mathf.Clamp01(s.Stability - .045f * direction.magnitude * fraction * dt / spec.Balance);
        }

        private void ResolveContact()
        {
            if (Inactive(a) || Inactive(b)) return;
            // Blades must be near the same elevation to exchange horizontal
            // impulses; a small launch/impact hop can clear a lower blade.
            if (Mathf.Abs(a.Height - b.Height) > .012f) return;
            Vector2 delta = b.Position - a.Position;
            float dist = delta.magnitude;
            float combinedRadius = specA.Radius + specB.Radius;
            if (dist >= combinedRadius) return;
            Vector2 n = dist > 1e-6f ? delta / dist : Vector2.right;
            Vector2 t = Perp(n);
            float invA = 1f / specA.Mass;
            float invB = 1f / specB.Mass;
            float invSum = invA + invB;
            // Correct overlap even when separating; collision impulses only occur while approaching.
            Vector2 correction = n * ((combinedRadius - dist + 0.00002f) / invSum);
            a.Position -= correction * invA;
            b.Position += correction * invB;
            Vector2 relative = b.Velocity - a.Velocity;
            float approaching = Vector2.Dot(relative, n);
            if (approaching >= 0f) return;

            float aggression = Mathf.Sqrt(specA.Attack * specB.Attack);
            float restitution = Mathf.Clamp(0.38f + 0.14f * aggression, 0.25f, 0.78f);
            float normalImpulse = -(1f + restitution) * approaching / invSum;
            float inertiaA = Inertia(specA), inertiaB = Inertia(specB);
            float wa = Sign(specA) * a.Rpm * RpmToRad;
            float wb = Sign(specB) * b.Rpm * RpmToRad;
            // Surface velocity at the contact point includes each rim's signed rotation.
            float tangentSpeed = Vector2.Dot(relative, t) - wb * specB.Radius - wa * specA.Radius;
            float tangentMass = invSum + specA.Radius * specA.Radius / inertiaA
                + specB.Radius * specB.Radius / inertiaB;
            float friction = Mathf.Clamp(0.11f + 0.06f * aggression, 0.09f, 0.32f);
            float tangentImpulse = Mathf.Clamp(-tangentSpeed / tangentMass,
                -friction * normalImpulse, friction * normalImpulse);
            Vector2 impulse = n * normalImpulse + t * tangentImpulse;
            a.Velocity -= impulse * invA;
            b.Velocity += impulse * invB;
            wa -= specA.Radius * tangentImpulse / inertiaA;
            wb -= specB.Radius * tangentImpulse / inertiaB;
            // A top cannot reverse its configured spin; an opposing impulse may stop it.
            a.Rpm = Mathf.Max(0f, Sign(specA) * wa / RpmToRad);
            b.Rpm = Mathf.Max(0f, Sign(specB) * wb / RpmToRad);
            float magnitude = impulse.magnitude;
            Damage(ref a, specA, magnitude, specB.Attack);
            Damage(ref b, specB, magnitude, specA.Attack);
            // A small fraction of the normal collision's dissipated energy can
            // lift the tops over their tips. Never add energy to a collision.
            float lost = .5f / invSum * approaching * approaching * (1f - restitution * restitution);
            TryHop(ref a, specA, normalImpulse, lost * .04f);
            TryHop(ref b, specB, normalImpulse, lost * .04f);
            FinalizeState(ref a, specA);
            FinalizeState(ref b, specB);
            if (magnitude >= 0.0005f)
                Collided?.Invoke(new Impact { A = 0, B = 1, Point = a.Position + n * specA.Radius, Impulse = magnitude });
        }

        private void ResolveWall(ref TopState s, TopSpec spec, int index)
        {
            if (Inactive(s)) return;
            float r = s.Position.magnitude;
            float limit = arena.Radius - spec.Radius;
            if (r <= limit) return;
            Vector2 n = s.Position / Mathf.Max(r, 0.00001f);
            float outward = Vector2.Dot(s.Velocity, n);
            // Short walls can be climbed by a fast, outward-moving top; taller walls demand more energy.
            float effectiveWall = Mathf.Max(0f, arena.WallHeight - spec.CenterOfMass * 0.35f - s.Height);
            float escape = Mathf.Sqrt(arena.EscapeSpeed * arena.EscapeSpeed + 2f * Gravity * effectiveWall);
            escape *= Mathf.Lerp(0.72f, 1.13f, s.Stability);
            if (outward >= escape)
            {
                s.Position = n * (arena.Radius + spec.Radius);
                s.Out = true;
                FinalizeState(ref s, spec);
                Collided?.Invoke(new Impact { A = index, B = -1, Point = n * arena.Radius, Impulse = spec.Mass * outward });
                return;
            }
            s.Position = n * (limit - 0.00002f);
            if (outward <= 0f) return;
            float jn = spec.Mass * outward * (1f + arena.Restitution);
            Vector2 t = Perp(n);
            float omega = Sign(spec) * s.Rpm * RpmToRad;
            float slip = Vector2.Dot(s.Velocity, t) + omega * spec.Radius;
            float effectiveMass = 1f / spec.Mass + spec.Radius * spec.Radius / Inertia(spec);
            float jt = Mathf.Clamp(-slip / effectiveMass, -jn * 0.27f, jn * 0.27f);
            s.Velocity += (-n * jn + t * jt) / spec.Mass;
            omega += jt * spec.Radius / Inertia(spec);
            s.Rpm = Mathf.Max(0f, Sign(spec) * omega / RpmToRad);
            float magnitude = Mathf.Sqrt(jn * jn + jt * jt);
            Damage(ref s, spec, magnitude, 0.55f);
            TryHop(ref s, spec, jn, .04f * .5f * spec.Mass * outward * outward *
                (1f - arena.Restitution * arena.Restitution));
            FinalizeState(ref s, spec);
            Collided?.Invoke(new Impact { A = index, B = -1, Point = n * arena.Radius, Impulse = magnitude });
        }

        private static void TryHop(ref TopState s, TopSpec spec, float impulse, float energy)
        {
            if (!s.Grounded || Inactive(s) || impulse / spec.Mass < 1.25f || energy <= 0f) return;
            // Bound the hop velocity so blade-height clearance remains small.
            float velocity = Mathf.Min(.6f, Mathf.Sqrt(2f * energy / spec.Mass));
            if (velocity < .12f) return;
            s.VerticalVelocity = velocity;
            s.Height = 0f;
            s.Grounded = false;
        }

        private static void Damage(ref TopState s, TopSpec spec, float impulse, float attacker)
        {
            // Specific impulse (m/s) scales the response across different top masses.
            float shock = impulse / spec.Mass * Mathf.Sqrt(attacker) / spec.Defense;
            float spinProtection = Mathf.Lerp(1.35f, 0.65f, Mathf.Clamp01(s.Rpm / 1000f));
            float destabilization = shock * 0.075f * spinProtection / spec.Balance;
            s.Stability = Mathf.Clamp01(s.Stability - destabilization);
            s.Wobble = Mathf.Min(85f, s.Wobble + destabilization * 45f);
            s.BurstStress = Mathf.Clamp01(s.BurstStress + shock * shock * 0.036f *
                Mathf.Lerp(1.45f, 0.8f, s.Stability) / spec.BurstResistance);
            if (s.BurstStress >= 1f) s.Burst = true;
        }

        private static void FinalizeState(ref TopState s, TopSpec spec)
        {
            if (s.Burst || s.Out || s.Rpm <= StopRpm)
            {
                s.Rpm = 0f;
                s.Velocity = Vector2.zero;
                s.Stability = 0f;
                s.Height = s.VerticalVelocity = 0f;
                s.Grounded = true;
            }
            float omega = s.Rpm * RpmToRad;
            s.AngularMomentum = Sign(spec) * Inertia(spec) * omega;
            s.GyroSupport = GyroSupport(spec, omega);
            s.Energy = 0.5f * Inertia(spec) * omega * omega +
                0.5f * spec.Mass * (s.Velocity.sqrMagnitude + s.VerticalVelocity * s.VerticalVelocity) +
                spec.Mass * Gravity * s.Height;
        }

        private static bool Inactive(TopState s) => s.Out || s.Burst || s.Rpm <= StopRpm;
        private static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
        private static float Sign(TopSpec s) => s.Direction == SpinDirection.Left ? -1f : 1f;
        private static float Inertia(TopSpec s) => 0.55f * s.Mass * s.Radius * s.Radius;
        private static float Finite(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float Bound(float value, float fallback, float min, float max)
            => Mathf.Clamp(Finite(value > 0f ? value : fallback, fallback), min, max);

        private static TopSpec Sanitize(TopSpec s)
        {
            s.Mass = Bound(s.Mass, 0.06f, 0.015f, 0.2f);
            s.Radius = Bound(s.Radius, 0.035f, 0.015f, 0.075f);
            s.CenterOfMass = Bound(s.CenterOfMass, 0.025f, 0.008f, 0.065f);
            s.Grip = Bound(s.Grip, 1f, 0.2f, 3f);
            s.Attack = Bound(s.Attack, 1f, 0.2f, 3f);
            s.Defense = Bound(s.Defense, 1f, 0.2f, 3f);
            s.Stamina = Bound(s.Stamina, 1f, 0.2f, 3f);
            s.Balance = Bound(s.Balance, 1f, 0.2f, 3f);
            s.BurstResistance = Bound(s.BurstResistance, 1f, 0.2f, 3f);
            s.Direction = s.Direction == SpinDirection.Left ? SpinDirection.Left : SpinDirection.Right;
            return s;
        }

        private static StadiumSpec Sanitize(StadiumSpec s)
        {
            s.Radius = Bound(s.Radius, 0.5f, 0.18f, 2f);
            s.WallHeight = Mathf.Clamp(Finite(s.WallHeight, 0.045f), 0f, 0.3f);
            s.Friction = Mathf.Clamp(Finite(s.Friction, 0.3f), 0f, 2f);
            s.Banking = Mathf.Clamp(Finite(s.Banking, 12f), 0f, 50f);
            s.Restitution = Mathf.Clamp01(Finite(s.Restitution, 0.5f));
            s.EscapeSpeed = Mathf.Clamp(Finite(s.EscapeSpeed, 2f), 0f, 8f);
            return s;
        }
    }
}

