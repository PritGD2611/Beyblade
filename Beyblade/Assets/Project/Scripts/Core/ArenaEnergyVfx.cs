using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat
{
    // Fixed-capacity procedural ribbons. These are strictly visual, have no
    // colliders, and never use random state or read/write the combat solver.
    internal sealed class ArenaEnergyVfx
    {
        const int Steps=25, BurstCapacity=40;
        enum Shape { Arc, Streak }
        sealed class Ribbon
        {
            public LineRenderer Line;
            public Vector3 Center,Velocity;
            public Color Tint;
            public Shape Kind;
            public bool Ignition;
            public float Opacity;
            public float Age,Life,Radius,EndRadius,Angle,Sweep,Width,Length;
        }
        readonly Ribbon[] _pool=new Ribbon[BurstCapacity];
        readonly LineRenderer[,] _spin=new LineRenderer[2,3];
        readonly Vector3[] _previous=new Vector3[2];
        readonly float[] _previousRotation=new float[2],_previousRpm=new float[2];
        readonly bool[] _hasPrevious=new bool[2];
        Material _material;
        public bool Ready=>_material!=null;
        public ArenaEnergyVfx(Transform parent)
        {
            // Resources load guarantees the shader is a player-build dependency,
            // even though no catalog/material asset references this dynamic material.
            var shader=Resources.Load<Shader>("BCSAdditiveEnergyRibbon");
            if(!shader||!shader.isSupported)return;
            _material=new Material(shader){name="Runtime additive energy ribbons"};
            for(int i=0;i<_pool.Length;i++)_pool[i]=new Ribbon{Line=Create(parent,"Energy transient "+i)};
            for(int slot=0;slot<2;slot++)
                for(int i=0;i<3;i++)_spin[slot,i]=Create(parent,"Energy slot "+slot+" ribbon "+i);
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
        static void Arc(LineRenderer line,Vector3 center,float radius,float angle,float sweep,float wave=0)
        {
            for(int i=0;i<Steps;i++)
            {
                float t=(float)i/(Steps-1),a=(angle+sweep*t)*Mathf.Deg2Rad;
                float r=radius*(1+wave*Mathf.Sin(t*13f));
                line.SetPosition(i,center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));
            }
        }
        public void Spin(int slot,Vector3 position,float radius,float rotation,float rpm,float stability,Color tint,bool live)
        {
            if(!Ready||slot<0||slot>1)return;
            if(!live||!Valid(position)||!Finite(rpm)||!Finite(rotation)||!Finite(radius)||
                !Finite(stability)||Mathf.Abs(rpm)<100)
            {
                HideSpin(slot);return;
            }
            radius=Mathf.Clamp(radius,.12f,.85f);
            tint=Palette(tint);
            float power=Mathf.Clamp01((Mathf.Abs(rpm)-100)/1150f);
            float steadiness=Mathf.Clamp01(stability);
            // Two partial arcs outside the blade, not a filled disk above it.
            // Actual sampled angle drives the sweep; no independent ticking orbit.
            Vector3 center=position+Vector3.up*.11f;
            for(int i=0;i<2;i++)
            {
                var line=_spin[slot,i];
                line.widthMultiplier=(.021f+.048f*power)*(i==0?1:.65f);
                Colors(line,i==0?tint:Color.Lerp(tint,Color.white,.32f),(.17f+.65f*power)*(i==0?1:.6f));
                Arc(line,center,radius*(1.22f+i*.20f),-rotation+180*i,
                    (65+power*75)*(rpm<0?-1:1),(1-steadiness)*.065f);
                line.gameObject.SetActive(true);
            }
            var wake=_spin[slot,2];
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
                for(int i=0;i<Steps;i++)
                {
                    float t=(float)i/(Steps-1);
                    wake.SetPosition(i,center+backward*(radius+length*t)
                        +edge*(Mathf.Sin(t*Mathf.PI)*radius*.18f));
                }
                wake.gameObject.SetActive(true);
            }
            else wake.gameObject.SetActive(false);
            _previous[slot]=position;_previousRotation[slot]=rotation;_previousRpm[slot]=rpm;
            _hasPrevious[slot]=true;
        }
        void HideSpin(int slot)
        {
            _hasPrevious[slot]=false;
            for(int i=0;i<3;i++)if(_spin[slot,i])_spin[slot,i].gameObject.SetActive(false);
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
            float opacity=1f,bool ignition=false)
        {
            if(!Ready||!Valid(center))return;
            var r=Take();r.Kind=Shape.Arc;r.Center=center;r.Velocity=Vector3.zero;r.Tint=Palette(tint);
            r.Radius=radius;r.EndRadius=endRadius;r.Angle=angle;r.Sweep=sweep;
            r.Width=width;r.Age=0;r.Life=life;
            r.Opacity=opacity;r.Ignition=ignition;
            Pose(r,0);r.Line.gameObject.SetActive(true);
        }
        void Spark(Vector3 center,Color tint,Vector3 velocity,float length,float width,float life,
            float opacity=1f,bool ignition=false)
        {
            if(!Ready||!Valid(center)||!Valid(velocity))return;
            var r=Take();r.Kind=Shape.Streak;r.Center=center;r.Velocity=velocity;r.Tint=Palette(tint);
            r.Length=length;r.Width=width;r.Age=0;r.Life=life;
            r.Opacity=opacity;r.Ignition=ignition;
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
        public void Impact(Vector3 pos,float strength,Vector3 direction,Color primary,Color secondary,bool wall)
        {
            if(!Ready)return;
            // Meaningful contact takes visual priority over old launch-location FX.
            if(strength>=.085f)
                foreach(var r in _pool)
                    if(r.Ignition&&r.Line.gameObject.activeSelf)r.Line.gameObject.SetActive(false);
            Ring(pos+Vector3.up*.07f,primary,.18f+strength*.20f,.42f+strength*.68f,
                0,310,.038f+strength*.067f,.18f+strength*.15f,.48f+strength*.40f);
            if(strength>=.085f)
            {
                Ring(pos+Vector3.up*.10f,secondary,.25f+strength*.16f,.48f+strength*.63f,
                    135,170,.044f+strength*.026f,.20f+strength*.09f,.68f);
                Fan(pos,primary,direction,4+(int)(strength*4),strength,.28f,true);
                if(!wall&&strength>.35f)Fan(pos,secondary,-direction,4,strength*.85f,.25f,true);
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
            Colors(r.Line,r.Tint,r.Opacity*(1-t)*(1-t),r.Kind==Shape.Streak);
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
