using UnityEngine;

namespace BeybladeCombat
{
    public enum ArenaCameraPhase { Intro, Launch, Battle, Results, Replay }

    // Camera poses use world units; all distances scale with the existing stadium radius.
    internal sealed class ArenaCinematics
    {
        ArenaCameraPhase phase;
        int winner = -1;
        float age, radius = 4.8f, shake;
        Vector3 position, target;
        float fov;
        bool initialized;

        public ArenaCameraPhase Phase => phase;

        public void Reset(float worldRadius)
        {
            radius = Mathf.Max(.5f, worldRadius);
            phase = ArenaCameraPhase.Intro;
            winner = -1;
            age = shake = 0;
            initialized = false;
        }

        public void SetPhase(ArenaCameraPhase next, int winningSlot)
        {
            winningSlot = winningSlot == 0 || winningSlot == 1 ? winningSlot : -1;
            if (phase == next && winner == winningSlot) return;
            phase = next;
            winner = winningSlot;
            age = shake = 0;
        }

        public void Impact(float impulse)
        {
            // Small contacts should never cause a minimum-strength camera kick.
            shake = Mathf.Max(shake, Mathf.Clamp((impulse - .012f) * 1.45f, 0f, .22f));
        }

        public void ClearShake() => shake = 0;

        // Static, explicit inspection camera, fitted to the actual rendered geometry.
        // Fit the AABB corners in perspective, not just the centers of the tops.
        // A high elevation gives context on the bowl and reduces rim occlusion.
        public void Inspect(Camera camera,Bounds bounds,bool both,float rimHeight=0)
        {
            // Fit the two top assemblies within a central safe region, and the
            // circular playable arena within a wider region. Close final poses
            // must not turn the arena inspection into a contextless macro shot.
            Bounds context=bounds;
            if(both)context.Encapsulate(new Bounds(Vector3.up*(rimHeight*.5f),new Vector3(radius*2,rimHeight,radius*2)));
            Vector3 focus=context.center;
            Vector3 backward=new Vector3(0,.91f,-.415f).normalized;
            Quaternion rotation=Quaternion.LookRotation(-backward,Vector3.up);
            Vector3 right=rotation*Vector3.right,up=rotation*Vector3.up;
            const float inspectionFov=40f;
            float tan=Mathf.Tan(inspectionFov*.5f*Mathf.Deg2Rad);
            float aspect=Mathf.Max(.1f,camera.aspect);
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
            initialized=true;shake=0;
            camera.transform.SetPositionAndRotation(position,rotation);
            camera.fieldOfView=fov;
        }

        public void Tick(Camera camera, Vector3 a, Vector3 b, int localSlot,
            bool reduced, bool cameraShake, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, .1f);
            age += dt;
            Vector3 desiredTarget = Vector3.zero;
            Vector3 offset = new Vector3(0, 2.05f, -1.6f);
            float desiredFov = 43;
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

            // Fit narrow windows without cropping the arena. Vertical framing remains unchanged.
            float aspect = Mathf.Max(.1f, camera.aspect);
            float fit = Mathf.Max(1f, 1.45f / aspect);
            Vector3 desiredPosition = desiredTarget + offset * (radius * fit);
            // Replay is a function of its current sampled pose, not wall-clock
            // smoothing or prior seek direction. Pausing cannot drift the camera.
            if (!initialized || reduced || phase==ArenaCameraPhase.Replay)
            {
                position = desiredPosition;
                target = desiredTarget;
                fov = desiredFov;
                initialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-dt * (phase == ArenaCameraPhase.Battle ? 5f : 3.5f));
                position = Vector3.Lerp(position, desiredPosition, blend);
                target = Vector3.Lerp(target, desiredTarget, blend);
                fov = Mathf.Lerp(fov, desiredFov, blend);
            }
            if (reduced || !cameraShake || phase == ArenaCameraPhase.Results || phase==ArenaCameraPhase.Replay) shake = 0;
            else shake = Mathf.MoveTowards(shake, 0f, dt * .85f);
            Vector3 kick = new Vector3(Mathf.Sin(age * 77f), 0, Mathf.Cos(age * 91f)) * shake;
            camera.transform.position = position + kick;
            camera.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
            camera.fieldOfView = fov;
        }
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
