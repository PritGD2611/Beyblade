using UnityEngine;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    public enum ArenaCameraPhase { Intro, Launch, Battle, Results, Replay }

    /// <summary>Presentation projection math; the actual camera viewport is never stretched.</summary>
    public static class ArenaAspect
    {
        public const float Reference = 16f / 9f;
        public static float VerticalFov(float baseline, float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0) aspect = Reference;
            if (float.IsNaN(baseline) || float.IsInfinity(baseline)) baseline = 43f;
            baseline = Mathf.Clamp(baseline, 1f, 80f);
            float tangent = Mathf.Tan(baseline * .5f * Mathf.Deg2Rad);
            // Hor+: retain vertical framing on wider screens and horizontal framing
            // on narrower screens. Cap both angles; the existing fit solver handles
            // geometry that still exceeds the frustum.
            float desired = tangent * Mathf.Max(1f, Reference / aspect);
            float cap = Mathf.Min(Mathf.Tan(80f * .5f * Mathf.Deg2Rad),
                Mathf.Tan(105f * .5f * Mathf.Deg2Rad) / aspect);
            if (aspect >= Reference && tangent <= cap) return baseline;
            return 2f * Mathf.Atan(Mathf.Min(desired, cap)) * Mathf.Rad2Deg;
        }

        /// <summary>Largest centered 16:9 viewport inside the supplied normalized rect.</summary>
        public static Rect LockedViewport(Rect rect, float screenAspect)
        {
            if (screenAspect <= 0 || float.IsNaN(screenAspect) || float.IsInfinity(screenAspect) ||
                rect.width <= 0 || rect.height <= 0) return rect;
            float aspect = screenAspect * rect.width / rect.height;
            if (Mathf.Abs(aspect - Reference) < .0001f) return rect;
            if (aspect > Reference)
            {
                float width = rect.width * Reference / aspect;
                return new Rect(rect.center.x - width * .5f, rect.y, width, rect.height);
            }
            float height = rect.height * aspect / Reference;
            return new Rect(rect.x, rect.center.y - height * .5f, rect.width, height);
        }

        /// <summary>Shared testbed geometry: camera in normalized screen space,
        /// controls in anchors relative to the same central safe-area rectangle.
        /// Keep the original side split when wide enough; stack on narrow screens.</summary>
        public static void TestbedLayout(Rect safePixels, int screenWidth, int screenHeight,
            out Rect cameraViewport, out Rect panelAnchors)
        {
            screenWidth = Mathf.Max(1, screenWidth);
            screenHeight = Mathf.Max(1, screenHeight);
            Rect safe = DisplayOptions.SafeAreaAnchors(safePixels, screenWidth, screenHeight);
            float safeAspect = safe.width * screenWidth / (safe.height * screenHeight);
            bool compact = safeAspect < 1.25f;
            Rect camera = compact ? new Rect(0, .54f, 1, .46f) : new Rect(0, 0, .62f, 1);
            panelAnchors = compact ? Rect.MinMaxRect(.025f, .025f, .975f, .515f) :
                Rect.MinMaxRect(.625f, .025f, .995f, .975f);
            cameraViewport = new Rect(safe.x + camera.x * safe.width,
                safe.y + camera.y * safe.height, camera.width * safe.width, camera.height * safe.height);
        }
    }

    // Camera poses use world units; all distances scale with the existing stadium radius.
    internal sealed class ArenaCinematics
    {
        ArenaCameraPhase phase;
        int winner = -1;
        const float PunchDuration = .18f;
        const float MaxPositionPunch = .16f;
        const float MaxFovPunch = 1.2f;
        float age, radius = 4.8f, shake, punchRemaining;
        Vector3 position, target;
        float fov;
        float lastAspect;
        bool initialized;
        Camera punchedCamera;
        bool dynamicMode = true;
        bool followLocal;
        bool resultShowcase;
        float observedSpeed, topRadiusA = .35f, topRadiusB = .35f;
        ArenaCameraProfile.Tuning tuning;

        public ArenaCameraPhase Phase => phase;

        /// <summary>Use a close terminal composition only while the HUD exposes the result viewport.</summary>
        public void SetResultShowcase(bool enabled)
        {
            if(resultShowcase==enabled)return;
            resultShowcase=enabled;initialized=false;ClearShake();
        }

        /// <summary>Choose the original wide camera or the closer live composition.</summary>
        public void SetMode(bool dynamic)
        {
            if (dynamicMode == dynamic) return;
            dynamicMode = dynamic;
            ClearShake();
            if (phase == ArenaCameraPhase.Battle) initialized = false;
        }
        public void SetFollowLocal(bool enabled)
        {
            if(followLocal==enabled)return;
            followLocal=enabled;
            if(phase==ArenaCameraPhase.Battle)initialized=false;
        }

        /// <summary>Observe actual translational speeds (world units/s) and radii (world units).</summary>
        public void ObserveMotion(float speedA, float speedB, float radiusA, float radiusB)
        {
            observedSpeed = Mathf.Max(FiniteNonnegative(speedA), FiniteNonnegative(speedB));
            topRadiusA = ResolveTopRadius(radiusA);
            topRadiusB = ResolveTopRadius(radiusB);
        }

        float ResolveTopRadius(float value) =>
            Mathf.Clamp(FiniteNonnegative(value) > 0f ? value : .35f, .08f, radius);

        static float FiniteNonnegative(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Max(0f, value);

        public void Reset(float worldRadius)
        {
            ClearShake();
            radius = Mathf.Max(.5f, worldRadius);
            tuning = ArenaCameraProfile.Resolve();
            observedSpeed = 0f;
            topRadiusA = topRadiusB = .35f;
            phase = ArenaCameraPhase.Intro;
            resultShowcase = false;
            winner = -1;
            age = 0;
            initialized = false;
        }

        public void SetPhase(ArenaCameraPhase next, int winningSlot)
        {
            winningSlot = winningSlot == 0 || winningSlot == 1 ? winningSlot : -1;
            if (phase == next && winner == winningSlot) return;
            ClearShake();
            phase = next;
            if(next!=ArenaCameraPhase.Results)resultShowcase=false;
            winner = winningSlot;
            age = 0;
        }

        public void Impact(float impulse)
        {
            if (phase != ArenaCameraPhase.Battle || float.IsNaN(impulse) ||
                float.IsInfinity(impulse) || impulse <= .012f) return;
            float strength = Mathf.InverseLerp(.012f, .14f, impulse);
            // Contacts arriving in the same burst can strengthen the punch,
            // but cannot stack its amplitude or continually extend its life.
            if (punchRemaining <= 0f) punchRemaining = PunchDuration;
            shake = Mathf.Max(shake, strength);
        }

        public void ClearShake()
        {
            shake = punchRemaining = 0f;
            // Paused or hidden presentation may skip its next Tick entirely.
            // Restore the last unpunched visual pose immediately in that case.
            if (punchedCamera)
            {
                punchedCamera.transform.position = position;
                punchedCamera.fieldOfView = fov;
            }
            punchedCamera = null;
        }

        // Static, explicit inspection camera, fitted to the actual rendered geometry.
        // Fit the AABB corners in perspective, not just the centers of the tops.
        // A high elevation gives context on the bowl and reduces rim occlusion.
        public void Inspect(Camera camera,Bounds bounds,bool both,float rimHeight=0)
        {
            ClearShake();
            // Fit the two top assemblies within a central safe region, and the
            // circular playable arena within a wider region. Close final poses
            // must not turn the arena inspection into a contextless macro shot.
            Bounds context=bounds;
            if(both)context.Encapsulate(new Bounds(Vector3.up*(rimHeight*.5f),new Vector3(radius*2,rimHeight,radius*2)));
            Vector3 focus=context.center;
            Vector3 backward=new Vector3(0,.91f,-.415f).normalized;
            Quaternion rotation=Quaternion.LookRotation(-backward,Vector3.up);
            Vector3 right=rotation*Vector3.right,up=rotation*Vector3.up;
            float aspect=Mathf.Max(.1f,camera.aspect);
            float inspectionFov=ArenaAspect.VerticalFov(40f,aspect);
            float tan=Mathf.Tan(inspectionFov*.5f*Mathf.Deg2Rad);
            float distance=both?Mathf.Max(3.6f,radius*.90f):2.8f;
            void Fit(Vector3 point,float usable)
            {
                Vector3 offset=point-focus;
                float depth=Vector3.Dot(backward,offset);
                float fit=Mathf.Max(Mathf.Abs(Vector3.Dot(right,offset))/(tan*usable*aspect),
                    Mathf.Abs(Vector3.Dot(up,offset))/(tan*usable));
                distance=Mathf.Max(distance,depth+fit+.12f,depth+camera.nearClipPlane+.12f);
            }
            for(int x=-1;x<=1;x+=2)
                for(int y=-1;y<=1;y+=2)
                    for(int z=-1;z<=1;z+=2)
                    {
                        Fit(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z)),.60f);
                    }
            if(both)
                for(int i=0;i<48;i++)
                {
                    float angle=i*2*Mathf.PI/48;
                    var edge=new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                    Fit(edge,.82f);Fit(edge+Vector3.up*rimHeight,.82f);
                }
            position=focus+backward*distance;target=focus;fov=inspectionFov;
            initialized=true;
            camera.transform.SetPositionAndRotation(position,rotation);
            camera.fieldOfView=fov;
        }

        public void Tick(Camera camera, Vector3 a, Vector3 b, int localSlot,
            bool reduced, bool cameraShake, float dt)
        {
            if (reduced || !cameraShake || phase != ArenaCameraPhase.Battle)
                ClearShake();
            // Remove the previous visual-only offset before calculating the
            // next base pose; smoothing always follows the unpunched framing.
            if (punchedCamera && punchedCamera != camera) ClearShake();
            if (tuning.FullBreathSpeed <= 0f) tuning = ArenaCameraProfile.Resolve();
            float impactDt = float.IsNaN(dt) || float.IsInfinity(dt) ? 0f : Mathf.Max(0f, dt);
            dt = Mathf.Min(impactDt, .1f);
            age += dt;
            Vector3 desiredTarget = Vector3.zero;
            Vector3 offset = new Vector3(0, 2.05f, -1.6f);
            float desiredFov = 43;
            bool dynamicBattle = dynamicMode && !reduced && phase == ArenaCameraPhase.Battle;
            Vector3 midpoint = (a + b) * .5f;
            midpoint.y = 0;
            // Keep the bowl and the two tops inside the frame during live play.
            if (!reduced)
            {
                switch (phase)
                {
                    case ArenaCameraPhase.Intro:
                        float angle = Mathf.Lerp(-24f, -8f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 2.5f)));
                        // A slightly wider establishing shot shows the rear
                        // venue and layered stage. Live and inspection framing
                        // remain unchanged to prioritize the actual tops.
                        offset = Quaternion.Euler(0, angle, 0) * new Vector3(0, 1.34f, -2.18f);
                        desiredFov = 48;
                        break;
                    case ArenaCameraPhase.Launch:
                        desiredTarget = Vector3.ClampMagnitude((localSlot == 1 ? b : a) * .28f, radius * .2f);
                        desiredTarget.y = .12f;
                        offset = new Vector3(localSlot == 1 ? .24f : -.24f, 1.65f, -1.72f);
                        desiredFov = 45;
                        break;
                    case ArenaCameraPhase.Battle:
                        desiredTarget = Vector3.ClampMagnitude(midpoint * .22f, radius * .14f);
                        if (dynamicBattle)
                        {
                            Vector3 followPoint=followLocal?(localSlot==1?b:a):midpoint;
                            desiredTarget = Vector3.ClampMagnitude(followPoint * tuning.MidpointFollow,
                                radius * tuning.MaxFollow);
                            desiredTarget.y = .08f * radius;
                            offset = new Vector3(0f, tuning.Height, -tuning.Back);
                            desiredFov = tuning.Fov + tuning.SpeedFov *
                                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(observedSpeed / tuning.FullBreathSpeed));
                        }
                        break;
                    case ArenaCameraPhase.Results:
                        if (winner >= 0)
                        {
                            Vector3 focus = winner == 0 ? a : b;
                            desiredTarget = Vector3.ClampMagnitude(focus * .62f, radius * .62f);
                            offset = new Vector3(winner == 0 ? -.32f : .32f, 1.15f, -1.55f);
                            desiredFov = 42;
                        }
                        break;
                    case ArenaCameraPhase.Replay:
                        desiredTarget = Vector3.ClampMagnitude(midpoint * .16f, radius * .1f);
                        offset = new Vector3(.88f, 2.08f, -1.65f);
                        desiredFov = 43;
                        break;
                }
            }

            // The split result pane is a dedicated winner portrait, not live
            // battle framing. Focus the actual terminal pose without moving it.
            bool winnerPortrait=resultShowcase&&phase==ArenaCameraPhase.Results&&winner>=0;
            if(winnerPortrait)
            {
                float topRadius=winner==0?topRadiusA:topRadiusB;
                desiredTarget=(winner==0?a:b)+Vector3.up*(topRadius*.45f);
                float distance=Mathf.Max(radius*.72f,topRadius*6f)/radius;
                float angle=reduced?0:Mathf.Sin(Mathf.Min(age,2f)*.9f)*.12f;
                offset=new Vector3((winner==0?-.26f:.26f)+angle,.72f,-1.12f)*distance;
                desiredFov=42f;
            }
            // Fit narrow windows without cropping the arena. Vertical framing remains unchanged.
            float aspect = Mathf.Max(.1f, camera.aspect);
            float originalTangent = Mathf.Tan(desiredFov * .5f * Mathf.Deg2Rad);
            desiredFov = ArenaAspect.VerticalFov(desiredFov, aspect);
            float adjustedTangent = Mathf.Tan(desiredFov * .5f * Mathf.Deg2Rad);
            float fit = dynamicBattle ? 1f : Mathf.Max(1f, (winnerPortrait?.90f:1.45f) / aspect *
                originalTangent / adjustedTangent);
            fit = Mathf.Max(fit, originalTangent / adjustedTangent);
            bool aspectChanged = Mathf.Abs(lastAspect - aspect) > .0001f;
            lastAspect = aspect;
            Vector3 desiredPosition = desiredTarget + offset * (radius * fit);
            // Replay is a function of its current sampled pose, not wall-clock
            // smoothing or prior seek direction. Pausing cannot drift the camera.
            if (!initialized || reduced || phase==ArenaCameraPhase.Replay || aspectChanged)
            {
                position = desiredPosition;
                target = desiredTarget;
                fov = desiredFov;
                initialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-dt * (dynamicBattle ? tuning.FollowRate :
                    phase == ArenaCameraPhase.Battle ? 5f : 3.5f));
                position = Vector3.Lerp(position, desiredPosition, blend);
                target = Vector3.Lerp(target, desiredTarget, blend);
                fov = Mathf.Lerp(fov, desiredFov, blend);
            }
            if (dynamicBattle)
                FitLiveComposition(camera, a, b, aspect);
            punchRemaining = Mathf.Max(0f, punchRemaining - impactDt);
            float envelope = punchRemaining / PunchDuration;
            float punch = shake * envelope * envelope;
            if (punchRemaining <= 0f) shake = 0f;
            Quaternion rotation = Quaternion.LookRotation(target - position, Vector3.up);
            // Small pullback and widening preserve arena coverage; no jitter,
            // roll, or changes to control mapping or simulation state.
            camera.transform.SetPositionAndRotation(position - rotation * Vector3.forward *
                (MaxPositionPunch * punch), rotation);
            camera.fieldOfView = fov + MaxFovPunch * punch;
            punchedCamera = punch > 0f ? camera : null;
        }

        // Fit after smoothing, using the ACTUAL interpolated pose and FOV. A
        // distant/newly airborne top can force immediate safe pullback; zoom-in
        // then follows the normal smoothing. Positive punch only widens this fit.
        void FitLiveComposition(Camera camera, Vector3 a, Vector3 b, float aspect)
        {
            var rotation = Quaternion.LookRotation(target - position, Vector3.up);
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;
            Vector3 forward = rotation * Vector3.forward;
            float tan = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
            // Small projection guard band covers numerical differences between
            // analytic fitting and Unity's actual camera projection.
            float horizontal = tan * aspect * (1f - 2f * (tuning.HorizontalMargin+.005f));
            float vertical = tan * (1f - 2f * (tuning.VerticalMargin+.005f));
            float pullback = 0f;
            FitTop(a, topRadiusA, false);
            FitTop(b, topRadiusB, true);
            if (pullback > 0f) position -= forward * (pullback + .015f);

            void FitTop(Vector3 root, float r, bool second)
            {
                // Cover the physical assembly, tilt/ground ring and the team
                // chevron. The second chevron may move higher at contact.
                Vector3 center = root + Vector3.up * (.5f * r);
                Vector3 extents = new Vector3(1.35f * r, 1.05f * r, 1.35f * r);
                Vector3 delta = center - position;
                float h = Mathf.Abs(Vector3.Dot(delta, right)) + ProjectExtent(right, extents);
                float v = Mathf.Abs(Vector3.Dot(delta, up)) + ProjectExtent(up, extents);
                float depth = Vector3.Dot(delta, forward) - ProjectExtent(forward, extents);
                Fit(h, v, depth);
                // A camera-facing chevron lies above the root in the image
                // plane. Reserve its maximum scaled width and stacking height.
                delta = root - position;
                h = Mathf.Abs(Vector3.Dot(delta, right)) + .8f * r;
                float baseY = Vector3.Dot(delta, up);
                float markerHeight = 2.95f * r +
                    (second ? 1.6f * Mathf.Max(topRadiusA, topRadiusB) : 0f);
                v = Mathf.Max(Mathf.Abs(baseY), Mathf.Abs(baseY + markerHeight));
                Fit(h, v, Vector3.Dot(delta, forward));
            }
            void Fit(float horizontalExtent, float verticalExtent, float nearestDepth)
            {
                pullback = Mathf.Max(pullback, horizontalExtent / horizontal - nearestDepth);
                pullback = Mathf.Max(pullback, verticalExtent / vertical - nearestDepth);
                pullback = Mathf.Max(pullback, camera.nearClipPlane + .05f - nearestDepth);
            }
        }

        static float ProjectExtent(Vector3 axis, Vector3 extents) =>
            Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y +
            Mathf.Abs(axis.z) * extents.z;
    }

    // Animates imported part roots only; their meshes, original local scales and colliders
    // are never replaced. The analytical pose supports paused and rewound playback.
    internal static class ArenaCinematicsBurst
    {
        public const float Duration = .8f;

        public static void Apply(Transform[] parts, Vector3[] bases, float elapsed, bool reduced)
        {
            float t = reduced ? 1f : Mathf.Clamp01(elapsed / Duration);
            float spread = 1f - (1f - t) * (1f - t);
            float arc = reduced ? 0f : 4f * t * (1f - t);
            for (int i = 0; i < parts.Length; i++)
            {
                float angle = i * 2.399963f + .35f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                parts[i].localPosition = bases[i] + direction * ((.38f + .12f * i) * spread)
                    + Vector3.up * ((.09f + .045f * i) * spread + (.22f + .08f * i) * arc);
                parts[i].localRotation = Quaternion.Euler((25f + 19f * i) * spread,
                    (i % 2 == 0 ? 1f : -1f) * 170f * spread, (i - 1) * 38f * spread);
            }
        }

        public static void Reset(Transform[] parts, Vector3[] bases)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].localPosition = bases[i];
                parts[i].localRotation = Quaternion.identity;
            }
        }
    }
}
