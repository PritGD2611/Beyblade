using UnityEngine;
using UnityEngine.Rendering;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    // Fixed-capacity procedural ribbons. These are strictly visual, have no
    // colliders, and never use random state or read/write the combat solver.
    internal sealed class ArenaEnergyVfx
    {
        const int Steps=25, BurstCapacity=40, SpinLines=6;
        const int MaxHistorySteps=33;
        const float WakeLife=.34f, FloorLife=.56f;
        const float ImpactMinimum=.003f/.14f, ImpactMedium=.025f/.14f, ImpactHeavy=.075f/.14f;
        enum Shape { Arc, Streak }
        sealed class Ribbon
        {
            public LineRenderer Line;
            public Vector3 Center,Velocity;
            public Color Tint;
            public Shape Kind;
            public bool Ignition,BlendedTint;
            public float Opacity;
            public float Age,Life,Radius,EndRadius,Angle,Sweep,Width,Length;
        }
        // A fixed ring of real sampled poses, newest-first when rendered. The
        // floor history is independent so airborne travel cannot paint a mark.
        sealed class History
        {
            readonly Vector3[] _points=new Vector3[MaxHistorySteps];
            readonly float[] _times=new float[MaxHistorySteps];
            int _head;
            public int Count {get;private set;}
            int Index(int age)=>(_head-age+MaxHistorySteps)%MaxHistorySteps;
            public Vector3 Point(int age)=>_points[Index(age)];
            public float Time(int age)=>_times[Index(age)];
            public void Clear()=>Count=0;
            public void Add(Vector3 point,float time,float minDistance,int budget)
            {
                if(Count>0&&(point-Point(0)).sqrMagnitude<minDistance*minDistance)return;
                _head=(_head+1)%MaxHistorySteps;
                _points[_head]=point;_times[_head]=time;
                Count=Mathf.Min(Count+1,budget);
            }
            public void Expire(float time,float life)
            {
                while(Count>0&&time-Time(Count-1)>=life)Count--;
            }
        }
        readonly Ribbon[] _pool=new Ribbon[BurstCapacity];
        readonly LineRenderer[,] _spin=new LineRenderer[2,SpinLines];
        readonly Vector3[] _previous=new Vector3[2];
        readonly float[] _previousRotation=new float[2],_previousRpm=new float[2];
        readonly bool[] _hasPrevious=new bool[2];
        readonly History[] _wakeHistory={new History(),new History()};
        readonly History[] _floorHistory={new History(),new History()};
        readonly bool[] _motionLive=new bool[2],_wasGrounded=new bool[2];
        readonly float[] _speed=new float[2],_power=new float[2],_radius=new float[2];
        readonly Color[] _tint=new Color[2];
        float _clock;
        Material _material;
        VfxQualityTier _appliedTier;
        int _arcSteps,_arcCount,_airCount,_historyBudget;
        bool _floorEnabled;
        public bool Ready=>_material!=null;
        public ArenaEnergyVfx(Transform parent)
        {
            _appliedTier=VfxQualitySettings.Tier;
            ReadSpinQuality();
            // Resources load guarantees the shader is a player-build dependency,
            // even though no catalog/material asset references this dynamic material.
            var shader=Resources.Load<Shader>("BCSAdditiveEnergyRibbon");
            if(!shader||!shader.isSupported)return;
            _material=new Material(shader){name="Runtime additive energy ribbons"};
            for(int i=0;i<_pool.Length;i++)_pool[i]=new Ribbon{Line=Create(parent,"Energy transient "+i)};
            for(int slot=0;slot<2;slot++)
                for(int i=0;i<SpinLines;i++)_spin[slot,i]=Create(parent,"Energy slot "+slot+" ribbon "+i);
        }
        LineRenderer Create(Transform parent,string name)
        {
            var obj=new GameObject(name,typeof(LineRenderer));
            obj.transform.SetParent(parent,false);
            var line=obj.GetComponent<LineRenderer>();
            line.sharedMaterial=_material;
            line.useWorldSpace=true;line.positionCount=Steps;
            line.textureMode=LineTextureMode.Stretch;
            line.alignment=LineAlignment.View;
            line.shadowCastingMode=ShadowCastingMode.Off;
            line.receiveShadows=false;line.lightProbeUsage=LightProbeUsage.Off;
            line.reflectionProbeUsage=ReflectionProbeUsage.Off;
            line.widthMultiplier=.04f;
            obj.SetActive(false);
            return line;
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        // Preserve faint low-RPM ribbons for explicit lab and legacy snapshots.
        // Full intensity follows the authoritative reference, never the old launch ceiling.
        const float MinimumVisibleRpm=100f;
        static float SpinPower(float rpm)
        {
            float reference=BattleTuning.Current.ReferenceRpm;
            if(!Finite(reference)||reference<=MinimumVisibleRpm)reference=7000f;
            return Mathf.InverseLerp(MinimumVisibleRpm,reference,Mathf.Abs(rpm));
        }
        public static bool Valid(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z);
        static Color Palette(Color c)
        {
            if(!Finite(c.r)||!Finite(c.g)||!Finite(c.b))return new Color(1,.55f,.14f);
            return new Color(Mathf.Clamp01(c.r),Mathf.Clamp01(c.g),Mathf.Clamp01(c.b),1);
        }
        static void Colors(LineRenderer line,Color tint,float opacity,bool streak=false)
        {
            Color accent=tint.r>tint.b?new Color(1,.82f,.20f):new Color(.65f,.96f,1);
            Color start=Color.Lerp(accent,Color.white,streak?.42f:.10f);
            Color end=tint;
            start.a=Mathf.Clamp01(opacity);
            end.a=streak?0:opacity*.04f;
            line.startColor=start;line.endColor=end;
        }
        static void Arc(LineRenderer line,Vector3 center,float radius,float angle,float sweep,float wave=0,int steps=Steps)
        {
            if(line.positionCount!=steps)line.positionCount=steps;
            for(int i=0;i<steps;i++)
            {
                float t=(float)i/(steps-1),a=(angle+sweep*t)*Mathf.Deg2Rad;
                float r=radius*(1+wave*Mathf.Sin(t*13f));
                line.SetPosition(i,center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));
            }
        }
        void ReadSpinQuality()
        {
            _arcSteps=VfxQualitySettings.Budget(12,18,Steps,33);
            _arcCount=VfxQualitySettings.Budget(1,2,2,2);
            _airCount=VfxQualitySettings.Budget(0,1,2,2);
            _historyBudget=VfxQualitySettings.Budget(10,16,Steps,MaxHistorySteps);
            _floorEnabled=VfxQualitySettings.Tier!=VfxQualityTier.Low;
        }
        void RefreshSpinQuality()
        {
            if(_appliedTier==VfxQualitySettings.Tier)return;
            _appliedTier=VfxQualitySettings.Tier;
            ReadSpinQuality();
            // A tier transition clears only cosmetic pose history, not transient
            // impact effects. The next authoritative observation starts a new trace.
            for(int slot=0;slot<2;slot++)HideSpin(slot);
        }
        public void Spin(int slot,Vector3 position,float radius,float rotation,float rpm,float stability,Color tint,bool live)
        {
            if(!Ready||slot<0||slot>1)return;
            RefreshSpinQuality();
            if(_motionLive[slot])HideSpin(slot);
            if(!live||!Valid(position)||!Finite(rpm)||!Finite(rotation)||!Finite(radius)||
                !Finite(stability)||Mathf.Abs(rpm)<MinimumVisibleRpm)
            {
                HideSpin(slot);return;
            }
            radius=Mathf.Clamp(radius,.12f,.85f);
            tint=Palette(tint);
            float power=SpinPower(rpm);
            float steadiness=Mathf.Clamp01(stability);
            // Two partial arcs outside the blade, not a filled disk above it.
            // Actual sampled angle drives the sweep; no independent ticking orbit.
            Vector3 center=position+Vector3.up*.11f;
            for(int i=0;i<_arcCount;i++)
            {
                var line=_spin[slot,i];
                line.widthMultiplier=(.021f+.048f*power)*(i==0?1:.65f);
                Colors(line,i==0?tint:Color.Lerp(tint,Color.white,.32f),(.17f+.65f*power)*(i==0?1:.6f));
                Arc(line,center,radius*(1.22f+i*.20f),-rotation+180*i,
                    (65+power*75)*(rpm<0?-1:1),(1-steadiness)*.065f,_arcSteps);
                line.gameObject.SetActive(true);
            }
            var wake=_spin[slot,2];
            if(wake.positionCount!=_arcSteps)wake.positionCount=_arcSteps;
            // A render frame can repeat the same fixed-step snapshot (especially
            // at high render rates). Keep its existing wake until a new pose
            // arrives; do not flicker off every intervening render.
            bool repeated=_hasPrevious[slot]&&position==_previous[slot]&&
                rotation==_previousRotation[slot]&&rpm==_previousRpm[slot];
            if(repeated)return;
            Vector3 delta=_hasPrevious[slot]?position-_previous[slot]:Vector3.zero;
            delta.y=0;
            // Cap history to one sample and reject discontinuities (seek/teleport).
            float distance=delta.magnitude;
            if(distance>.002f&&distance<radius*3f)
            {
                Vector3 backward=-delta/distance;
                float length=Mathf.Min(radius*2.3f,distance*3.5f);
                Vector3 edge=Vector3.Cross(Vector3.up,backward);
                wake.widthMultiplier=.025f+.06f*power;
                Colors(wake,tint,.6f*power,true);
                for(int i=0;i<_arcSteps;i++)
                {
                    float t=(float)i/(_arcSteps-1);
                    wake.SetPosition(i,center+backward*(radius+length*t)
                        +edge*(Mathf.Sin(t*Mathf.PI)*radius*.18f));
                }
                wake.gameObject.SetActive(true);
            }
            else wake.gameObject.SetActive(false);
            _previous[slot]=position;_previousRotation[slot]=rotation;_previousRpm[slot]=rpm;
            _hasPrevious[slot]=true;
        }
        /// <summary>Render only observed motion; velocity is in visual world units/s and RPM is signed by spin direction.</summary>
        public void SpinMotion(int slot,Vector3 position,Vector3 groundPosition,float radius,float rotation,float rpm,
            float stability,Vector2 velocity,bool grounded,Color tint,bool live)
        {
            if(!Ready||slot<0||slot>1)return;
            RefreshSpinQuality();
            if(!live||!Valid(position)||!Valid(groundPosition)||!Finite(rotation)||!Finite(rpm)||
                !Finite(radius)||!Finite(stability)||!Finite(velocity.x)||!Finite(velocity.y)||Mathf.Abs(rpm)<MinimumVisibleRpm)
            {HideSpin(slot);return;}

            radius=Mathf.Clamp(radius,.12f,.85f);
            tint=Palette(tint);
            float power=SpinPower(rpm);
            float speed=Mathf.Clamp01(velocity.magnitude/5f);
            // A seek, teleport or API switch must not connect unrelated poses.
            if(!_motionLive[slot]||(_hasPrevious[slot]&&
                (position-_previous[slot]).sqrMagnitude>radius*radius*9f))HideSpin(slot);
            _motionLive[slot]=true;
            _radius[slot]=radius;_speed[slot]=speed;_power[slot]=power;_tint[slot]=tint;
            Vector3 center=position+Vector3.up*.11f;
            float sign=rpm<0?-1f:1f;
            for(int i=0;i<_arcCount;i++)
            {
                var line=_spin[slot,i];
                line.widthMultiplier=(.018f+.044f*power)*(i==0?1:.58f);
                Colors(line,i==0?tint:Color.Lerp(tint,Color.white,.35f),(.16f+.57f*power)*(i==0?1:.58f));
                Arc(line,center,radius*(1.22f+i*.20f),-rotation+180*i,
                    (65+power*75)*sign,(1-Mathf.Clamp01(stability))*.065f,_arcSteps);
                line.gameObject.SetActive(true);
            }

            // Air ribbons wind up and out around the actual spinning top. The
            // authoritative angle supplies phase, so RPM sets their angular speed.
            for(int i=0;i<_airCount;i++)
            {
                var air=_spin[slot,4+i];
                air.widthMultiplier=.012f+.018f*power;
                Colors(air,Color.Lerp(tint,Color.white,.72f),.06f+.27f*power,true);
                if(air.positionCount!=_arcSteps)air.positionCount=_arcSteps;
                for(int j=0;j<_arcSteps;j++)
                {
                    float t=(float)j/(_arcSteps-1);
                    float a=(-rotation+i*180f+sign*t*(100+80*power))*Mathf.Deg2Rad;
                    float r=radius*(1.06f+.52f*t);
                    air.SetPosition(j,position+new Vector3(Mathf.Cos(a)*r,.08f+radius*(.28f+.38f*t),Mathf.Sin(a)*r));
                }
                air.gameObject.SetActive(true);
            }

            _wakeHistory[slot].Expire(_clock,WakeLife);
            _floorHistory[slot].Expire(_clock,FloorLife);
            _wakeHistory[slot].Add(center,_clock,.022f,_historyBudget);
            if(grounded&&_floorEnabled)
            {
                if(!_wasGrounded[slot])_floorHistory[slot].Clear();
                _floorHistory[slot].Add(groundPosition+Vector3.up*.025f,_clock,.035f,_historyBudget);
            }
            _wasGrounded[slot]=grounded;
            _previous[slot]=position;_hasPrevious[slot]=true;
            DrawHistory(slot);
        }
        void DrawHistory(int slot)
        {
            float speed=_speed[slot],power=_power[slot],radius=_radius[slot];
            DrawTrace(_spin[slot,2],_wakeHistory[slot],_tint[slot],WakeLife,
                radius*(1.6f+4.6f*speed),(.020f+.056f*speed)*(.45f+.55f*power),.26f+.45f*power);
            if(_floorEnabled)DrawTrace(_spin[slot,3],_floorHistory[slot],_tint[slot],FloorLife,
                radius*(2.1f+6.0f*speed),.014f+.025f*speed,.22f+.31f*power);
            else _spin[slot,3].gameObject.SetActive(false);
        }
        void DrawTrace(LineRenderer line,History history,Color tint,float life,float maxLength,float width,float opacity)
        {
            if(history.Count<2){line.gameObject.SetActive(false);return;}
            // Walk the measured polyline; its length, not an extrapolation of
            // current velocity, defines where the ribbon can appear.
            float length=0;
            int count=1;
            Vector3 tail=history.Point(0);
            for(int i=1;i<history.Count;i++)
            {
                Vector3 next=history.Point(i);
                float segment=Vector3.Distance(tail,next);
                count++;
                if(length+segment>=maxLength)
                {
                    tail=Vector3.Lerp(tail,next,(maxLength-length)/Mathf.Max(segment,.00001f));
                    break;
                }
                length+=segment;tail=next;
            }
            float age=Mathf.Clamp01((_clock-history.Time(0))/life);
            if(line.positionCount!=count)line.positionCount=count;
            line.widthMultiplier=width*(1-age*.65f);
            Colors(line,tint,opacity*(1-age)*(1-age),true);
            for(int i=0;i<count-1;i++)line.SetPosition(i,history.Point(i));
            line.SetPosition(count-1,tail);
            line.gameObject.SetActive(true);
        }
        void HideSpin(int slot)
        {
            _hasPrevious[slot]=false;
            _motionLive[slot]=false;_wasGrounded[slot]=false;
            _wakeHistory[slot].Clear();_floorHistory[slot].Clear();
            for(int i=0;i<SpinLines;i++)if(_spin[slot,i])_spin[slot,i].gameObject.SetActive(false);
        }
        public void StopSpin(int slot)
        {
            if(Ready&&slot>=0&&slot<2)HideSpin(slot);
        }
        Ribbon Take()
        {
            Ribbon chosen=_pool[0];
            foreach(var r in _pool)
            {
                if(!r.Line.gameObject.activeSelf)return r;
                if(r.Age/r.Life>chosen.Age/chosen.Life)chosen=r;
            }
            return chosen;
        }
        void Ring(Vector3 center,Color tint,float radius,float endRadius,float angle,float sweep,float width,float life,
            float opacity=1f,bool ignition=false,bool blendedTint=false)
        {
            if(!Ready||!Valid(center))return;
            var r=Take();r.Kind=Shape.Arc;r.Center=center;r.Velocity=Vector3.zero;r.Tint=Palette(tint);
            r.Radius=radius;r.EndRadius=endRadius;r.Angle=angle;r.Sweep=sweep;
            r.Width=width;r.Age=0;r.Life=life;
            r.Opacity=opacity;r.Ignition=ignition;r.BlendedTint=blendedTint;
            Pose(r,0);r.Line.gameObject.SetActive(true);
        }
        void Spark(Vector3 center,Color tint,Vector3 velocity,float length,float width,float life,
            float opacity=1f,bool ignition=false)
        {
            if(!Ready||!Valid(center)||!Valid(velocity))return;
            var r=Take();r.Kind=Shape.Streak;r.Center=center;r.Velocity=velocity;r.Tint=Palette(tint);
            r.Length=length;r.Width=width;r.Age=0;r.Life=life;
            r.Opacity=opacity;r.Ignition=ignition;r.BlendedTint=false;
            Pose(r,0);r.Line.gameObject.SetActive(true);
        }
        void Fan(Vector3 center,Color tint,Vector3 direction,int count,float strength,float life,bool directed=false,
            bool ignition=false)
        {
            float heading=direction.sqrMagnitude>.0001f?Mathf.Atan2(direction.z,direction.x):0;
            for(int i=0;i<count;i++)
            {
                float a=heading+(directed?((i+.5f)/count-.5f)*2.1f:(i+.5f)*Mathf.PI*2/count);
                float speed=(.75f+strength*1.6f)*(.68f+(i%3)*.16f);
                Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var v=radial*speed+Vector3.up*(.65f+(i%3)*.34f);
                // Contact streaks start just beyond the contact core so they are
                // legible even at the first captured frame, not buried in the tops.
                Vector3 origin=center+Vector3.up*(directed?.16f:.04f)+radial*(directed?.13f+strength*.13f:0);
                Spark(origin,tint,v,directed?.22f+strength*.36f:.10f+strength*.25f,
                    directed?.042f+strength*.038f:.022f+strength*.026f,
                    life-(i%3)*.035f,ignition?.65f:directed?.88f:1f,ignition);
            }
        }
        /// <summary>Compact contact accents; strength is the observed impulse normalized by .14.</summary>
        public void Impact(Vector3 pos,float strength,Vector3 direction,Color primary,Color secondary,bool wall)
        {
            if(!Ready||!Valid(pos)||!Finite(strength)||strength<ImpactMinimum)return;
            strength=Mathf.Clamp01(strength);
            bool medium=strength>=ImpactMedium,heavy=strength>=ImpactHeavy;
            primary=Palette(primary);secondary=Palette(secondary);
            direction.y=0;
            if(!Valid(direction)||direction.sqrMagnitude<.00001f)direction=Vector3.forward;
            direction.Normalize();
            float heading=Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg;
            // Meaningful contact takes visual priority over old launch-location FX.
            if(medium)
                foreach(var r in _pool)
                    if(r.Ignition&&r.Line.gameObject.activeSelf)r.Line.gameObject.SetActive(false);

            // The impact controller owns the main flash, expanding floor ring
            // and heavy vertical ring. This one short arc is a local accent.
            // At the wall the supplied direction faces inward; all arc samples
            // remain in that half-plane rather than cutting through the rim.
            Color clash=wall?primary:Color.Lerp(primary,secondary,.5f);
            float sweep=wall?(heavy?156f:medium?132f:100f):(heavy?205f:medium?165f:110f);
            Ring(pos+Vector3.up*.07f,clash,.14f+strength*.13f,.24f+strength*.25f,
                heading-sweep*.5f,sweep,.016f+strength*.022f,.11f+strength*.09f,
                .26f+strength*.29f,false,!wall);
            if(!medium)return;
            if(wall)
            {
                // Two narrow streak fans along the wall, biased inward.
                Vector3 tangent=Vector3.Cross(Vector3.up,direction);
                int count=heavy?4:2;
                ContactFan(pos,primary,(tangent+direction*.48f).normalized,count,strength,.42f);
                ContactFan(pos,primary,(-tangent+direction*.48f).normalized,count,strength,.42f);
            }
            else
            {
                int count=heavy?5:2;
                ContactFan(pos,primary,direction,count,strength,1.30f);
                ContactFan(pos,secondary,-direction,count,strength,1.30f);
            }
        }
        void ContactFan(Vector3 center,Color tint,Vector3 direction,int count,float strength,float spread)
        {
            float heading=Mathf.Atan2(direction.z,direction.x);
            for(int i=0;i<count;i++)
            {
                float a=heading+((i+.5f)/count-.5f)*spread;
                Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float speed=(.9f+strength*1.7f)*(.78f+(i%3)*.11f);
                Vector3 v=radial*speed+Vector3.up*(.5f+(i%3)*.22f);
                float length=.18f+strength*.38f;
                // The streak points back from its moving head. Start far enough
                // along the fan that its tail cannot extend through the wall.
                Vector3 origin=center+Vector3.up*.12f+radial*(length+.025f);
                Spark(origin,tint,v,length,.018f+strength*.030f,
                    .16f+strength*.08f-(i%3)*.015f,.46f+strength*.26f);
            }
        }
        public void Launch(Vector3 pos,float radius,Color tint)
        {
            Ring(pos+Vector3.up*.035f,tint,radius*1.05f,radius*1.65f,0,260,.048f,.16f,.68f,true);
            Ring(pos+Vector3.up*.10f,Color.Lerp(tint,Color.white,.4f),radius*1.15f,radius*1.52f,
                90,140,.034f,.12f,.55f,true);
            Fan(pos,tint,Vector3.forward,8,.58f,.20f,false,true);
        }
        public void Burst(Vector3 pos,Color tint)
        {
            Ring(pos,tint,.26f,1.35f,0,350,.09f,.40f);
            Ring(pos+Vector3.up*.05f,Color.Lerp(tint,Color.white,.55f),.3f,.94f,160,225,.06f,.23f);
            Fan(pos,tint,Vector3.forward,12,1,.43f);
        }
        public void Victory(Vector3 pos,float radius,Color tint)
        {
            Ring(pos+Vector3.up*.08f,tint,radius*1.22f,radius*2.2f,0,340,.07f,.70f);
            Ring(pos+Vector3.up*.18f,Color.Lerp(tint,Color.white,.5f),radius*1.5f,radius*1.85f,145,260,.045f,.52f);
            Fan(pos,tint,Vector3.forward,8,.65f,.52f);
        }
        void Pose(Ribbon r,float t)
        {
            r.Line.widthMultiplier=r.Width*(1-t*.8f);
            float opacity=r.Opacity*(1-t)*(1-t);
            if(r.BlendedTint)
            {
                // Preserve the actual blend instead of the warm/cool accent
                // selector used for the team-specific spin and spark ribbons.
                Color start=Color.Lerp(r.Tint,Color.white,.18f),end=r.Tint;
                start.a=opacity;end.a=opacity*.04f;
                r.Line.startColor=start;r.Line.endColor=end;
            }
            else Colors(r.Line,r.Tint,opacity,r.Kind==Shape.Streak);
            if(r.Kind==Shape.Arc)
                Arc(r.Line,r.Center,Mathf.Lerp(r.Radius,r.EndRadius,1-(1-t)*(1-t)),r.Angle,r.Sweep);
            else
            {
                var direction=r.Velocity.normalized;
                for(int i=0;i<Steps;i++)
                    r.Line.SetPosition(i,r.Center-direction*(r.Length*(float)i/(Steps-1)*(1-t*.7f)));
            }
        }
        public void Advance(float dt)
        {
            if(!Ready)return;
            RefreshSpinQuality();
            if(!Finite(dt)||dt<=0)return;
            _clock+=dt;
            for(int slot=0;slot<2;slot++)
            {
                if(!_motionLive[slot])continue;
                _wakeHistory[slot].Expire(_clock,WakeLife);
                _floorHistory[slot].Expire(_clock,FloorLife);
                DrawHistory(slot);
            }
            foreach(var r in _pool)
            {
                if(!r.Line.gameObject.activeSelf)continue;
                r.Age+=dt;
                if(r.Age>=r.Life){r.Line.gameObject.SetActive(false);continue;}
                if(r.Kind==Shape.Streak)
                {
                    r.Velocity-=Vector3.up*2.8f*dt;
                    r.Center+=r.Velocity*dt;
                }
                Pose(r,r.Age/r.Life);
            }
        }
        public void Clear()
        {
            if(!Ready)return;
            for(int s=0;s<2;s++)HideSpin(s);
            _clock=0;
            foreach(var r in _pool)if(r.Line)r.Line.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if(!Ready)return;
            Clear();
            foreach(var r in _pool)if(r.Line)Object.Destroy(r.Line.gameObject);
            foreach(var line in _spin)if(line)Object.Destroy(line.gameObject);
            Object.Destroy(_material);
            _material=null;
        }
    }
}
