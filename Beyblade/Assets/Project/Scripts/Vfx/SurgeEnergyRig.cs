using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Fixed geometry and ribbon pools for the isolated cosmetic cinematic.</summary>
    internal sealed class SurgeEnergyRig : MonoBehaviour
    {
        const int Layer=29;
        readonly List<Mesh> _meshes=new();
        readonly LineRenderer[] _air=new LineRenderer[5],_runes=new LineRenderer[12],_bolts=new LineRenderer[6],_rays=new LineRenderer[24];
        readonly MeshRenderer[] _spirits=new MeshRenderer[3];
        Material _energy,_ribbon;
        MeshRenderer _beam,_star;
        LineRenderer _wave;
        MaterialPropertyBlock _block;
        internal bool Ready=>_energy&&_ribbon&&_beam;
        internal int RibbonCount=>48;
        internal int ActiveRibbonCount
        {
            get
            {
                int count=_wave&&_wave.enabled?1:0;
                foreach(var r in _air)if(r&&r.enabled)count++;
                foreach(var r in _runes)if(r&&r.enabled)count++;
                foreach(var r in _bolts)if(r&&r.enabled)count++;
                foreach(var r in _rays)if(r&&r.enabled)count++;
                return count;
            }
        }

        internal void Initialize()
        {
            var shader=Resources.Load<Shader>("BCSSurgeEnergy");var line=Resources.Load<Shader>("BCSAdditiveEnergyRibbon");
            if(!shader||!shader.isSupported||!line||!line.isSupported)return;
            _block=new MaterialPropertyBlock();
            _energy=new Material(shader){name="Surge HDR geometry"};_ribbon=new Material(line){name="Surge ribbons"};
            _ribbon.SetFloat("_Gain",2.8f);
            _beam=MeshObject("Surge pillar",BeamMesh());_star=MeshObject("Surge radial crown",StarMesh());
            for(int i=0;i<_air.Length;i++)_air[i]=Line("Inward spiral "+i,48);
            for(int i=0;i<_runes.Length;i++)_runes[i]=Line("Energy glyph "+i,5);
            for(int i=0;i<_bolts.Length;i++)_bolts[i]=Line("Branch lightning "+i,12);
            for(int i=0;i<_rays.Length;i++)_rays[i]=Line("Surge ray "+i,2);
            _wave=Line("Release shockwave",65);
            for(int i=0;i<3;i++)_spirits[i]=MeshObject(((SpiritShape)i).ToString()+" manifestation",SpiritMesh((SpiritShape)i));
            Clear();
        }
        MeshRenderer MeshObject(string name,Mesh mesh)
        {
            _meshes.Add(mesh);var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));g.layer=Layer;g.transform.SetParent(transform,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;var r=g.GetComponent<MeshRenderer>();r.sharedMaterial=_energy;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        LineRenderer Line(string name,int points)
        {
            var g=new GameObject(name);g.layer=Layer;g.transform.SetParent(transform,false);var r=g.AddComponent<LineRenderer>();
            r.sharedMaterial=_ribbon;r.useWorldSpace=false;r.positionCount=points;r.numCapVertices=0;r.numCornerVertices=0;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.alignment=LineAlignment.View;return r;
        }
        static Mesh BeamMesh()
        {
            // Six crossed panels make the volumetric column readable from any angle.
            var v=new List<Vector3>();var uv=new List<Vector2>();var c=new List<Color>();var t=new List<int>();
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/6;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));int k=v.Count;
                v.Add(-d*.5f);v.Add(d*.5f);v.Add(d*.68f+Vector3.up);v.Add(-d*.68f+Vector3.up);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                for(int j=0;j<4;j++)c.Add(new Color(0,0,0,.55f));t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            return MeshFrom("Crossed energy column",v,uv,c,t);
        }
        static Mesh StarMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var c=new List<Color>();var t=new List<int>();
            for(int i=0;i<32;i++)
            {
                float a=i*2*Mathf.PI/32f;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));Vector3 n=new Vector3(-d.z,0,d.x);
                int k=v.Count;float l=i%2==0?1f:.65f;v.Add(d*.11f-n*.045f);v.Add(d*.11f+n*.045f);v.Add(d*l+Vector3.up*(i%3==0?.21f:.025f));
                c.Add(new Color(1,0,0,1));c.Add(new Color(1,0,0,1));c.Add(new Color(0,0,0,0));uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);t.AddRange(new[]{k,k+1,k+2});
            }
            return MeshFrom("Radial tapered rays",v,uv,c,t);
        }
        static Mesh MeshFrom(string name,List<Vector3> v,List<Vector2> uv,List<Color> c,List<int> t)
        {var m=new Mesh{name=name};m.SetVertices(v);m.SetUVs(0,uv);m.SetColors(c);m.SetTriangles(t,0);m.RecalculateBounds();return m;}

        // Original stylized feather and scale silhouettes: each tapered plate
        // has a brighter internal spine, darker colored edges, and a pointed tip.
        sealed class ShapeBuilder
        {
            readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<Color> c=new();readonly List<int> t=new();
            internal void Plate(Vector2 start,Vector2 tip,float width,float z=0,float alpha=1)
            {
                Vector2 dir=(tip-start).normalized,n=new Vector2(-dir.y,dir.x)*width;
                Vector2 middle=Vector2.Lerp(start,tip,.4f);int k=v.Count;
                v.Add(new Vector3(start.x,start.y,z));v.Add(new Vector3(middle.x+n.x,middle.y+n.y,z));v.Add(new Vector3(tip.x,tip.y,z));v.Add(new Vector3(middle.x-n.x,middle.y-n.y,z));v.Add(new Vector3(middle.x,middle.y,z-.012f));
                c.Add(new Color(.32f,0,0,alpha));c.Add(new Color(0,0,0,alpha*.72f));c.Add(new Color(.45f,0,0,alpha*.7f));c.Add(new Color(0,0,0,alpha*.72f));c.Add(new Color(.93f,0,0,alpha));
                for(int i=0;i<5;i++)uv.Add(Vector2.zero);t.AddRange(new[]{k,k+1,k+4,k+1,k+2,k+4,k+2,k+3,k+4,k+3,k,k+4});
            }
            internal Mesh Finish(string name)=>MeshFrom(name,v,uv,c,t);
        }
        static Mesh SpiritMesh(SpiritShape shape)
        {
            var b=new ShapeBuilder();
            if(shape==SpiritShape.Dragon)
            {
                // A long S-shaped dragon with a crowned angular head, whiskers,
                // hooked wings and progressively smaller overlapping scale plates.
                Vector2 previous=new Vector2(-1.12f,-.72f);
                for(int i=1;i<=19;i++)
                {
                    float f=i/19f;var next=new Vector2(-1.12f+2.15f*f,.67f*f-.55f+.35f*Mathf.Sin(f*Mathf.PI*2.6f));
                    b.Plate(previous,next+new Vector2(.12f,.07f),Mathf.Lerp(.035f,.16f,f),-.02f);
                    b.Plate(next,next+new Vector2(-.13f,.18f+f*.11f),.045f,0,.85f);previous=next;
                }
                Vector2 head=previous+new Vector2(.05f,.13f);
                b.Plate(previous,head+new Vector2(.3f,.07f),.22f,-.04f);b.Plate(head,head+new Vector2(.42f,-.09f),.095f,-.07f);
                b.Plate(head,head+new Vector2(-.14f,.43f),.07f);b.Plate(head+new Vector2(.13f,0),head+new Vector2(.11f,.38f),.055f);
                b.Plate(head,head+new Vector2(.64f,.22f),.025f);b.Plate(head,head+new Vector2(.59f,-.3f),.025f);
                for(int sign=-1;sign<=1;sign+=2)for(int j=0;j<8;j++)
                {
                    float f=j/7f;b.Plate(new Vector2(-.07f,.08f),new Vector2(sign*(.55f+.86f*f),.99f-.57f*f),.085f, .04f+j*.012f,.8f);
                }
            }
            else
            {
                bool fire=shape==SpiritShape.Phoenix;
                for(int s=-1;s<=1;s+=2)
                {
                    // Swept wings with broad upper feathers and a second row of
                    // smaller layered coverts. No copied character anatomy/art.
                    for(int j=0;j<13;j++)
                    {
                        float f=j/12f;Vector2 root=new Vector2(s*(.12f+.85f*f),.22f+.27f*f);
                        Vector2 tip=new Vector2(s*(.55f+1.12f*f),.04f+1.0f*f-.38f*f*f);
                        b.Plate(root,tip,.085f+.035f*f,.018f*j,.9f);
                        if(j<9)b.Plate(new Vector2(s*(.1f+.65f*f),.18f),new Vector2(s*(.42f+.89f*f),-.19f+.58f*f),.075f,-.06f,.7f);
                    }
                }
                b.Plate(new Vector2(0,-.36f),new Vector2(0,.66f),.18f,-.15f);
                b.Plate(new Vector2(0,.42f),new Vector2(.22f,.64f),.115f,-.19f);
                b.Plate(new Vector2(.1f,.56f),new Vector2(.38f,.49f),.065f,-.2f);
                if(fire)for(int j=0;j<4;j++)b.Plate(new Vector2(-.02f,.56f),new Vector2(-.13f-j*.06f,.89f+j*.065f),.043f,-.05f);
                for(int j=0;j<7;j++){float f=(j-3)/3f;b.Plate(new Vector2(f*.075f,-.17f),new Vector2(f*.65f,-1.02f+Mathf.Abs(f)*.27f),.07f,.035f*j);}
            }
            return b.Finish("Original "+shape+" spirit mesh");
        }
        void Draw(MeshRenderer r,bool visible,Color p,Color s,float gain,float time,float mode)
        {
            r.enabled=visible;if(!visible)return;_block.Clear();_block.SetColor("_Primary",p);_block.SetColor("_Secondary",s);
            _block.SetFloat("_Gain",gain);_block.SetFloat("_Clock",time);_block.SetFloat("_Mode",mode);r.SetPropertyBlock(_block);
        }
        static void Style(LineRenderer r,bool visible,Color color,float alpha,float width)
        {r.enabled=visible;if(!visible)return;color.a=Mathf.Clamp01(alpha);r.startColor=color;r.endColor=new Color(color.r,color.g,color.b,color.a*.16f);r.widthMultiplier=width;}
        static float P(float t,float a,float b)=>SpecialMoveProfile.Progress(t,a,b);
        static Vector3 Radial(float a,float r,float y)=>new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
        internal void Pose(float t,SpecialMoveProfile p,SpiritVariant v,bool low)
        {
            if(!Ready)return;float charge=P(t,p.SetupEnd,p.ChargeEnd),eruption=P(t,p.ChargeEnd,p.EruptionEnd),release=P(t,p.ReleaseStart,p.Duration);
            int airBudget=Mathf.Min(low?2:_air.Length,VfxQualitySettings.Budget(2,3,5,5));
            int runeBudget=VfxQualitySettings.Budget(4,8,12,12);
            int boltBudget=Mathf.Min(low?3:_bolts.Length,VfxQualitySettings.Budget(0,3,6,6));
            int rayBudget=Mathf.Min(low?12:_rays.Length,VfxQualitySettings.Budget(6,12,24,24));
            float reveal=P(t,p.RevealStart,p.ReleaseStart);bool charging=t<p.ChargeEnd,spirit=t>=p.RevealStart;
            float dissolve=1-release;Color blue=new Color(.06f,.48f,1f),white=new Color(.85f,.97f,1f);Color element=v.Primary,edge=v.Secondary;
            bool beam=t>p.SetupEnd+.15f&&t<p.RevealStart+.3f;
            float columnCollapse=P(t,p.RevealStart,p.RevealStart+.3f);
            float beamWidth=charging?Mathf.Lerp(.035f,.19f,charge):Mathf.Lerp(.22f,.9f,Mathf.Clamp01(eruption*3));
            _beam.transform.localScale=new Vector3(beamWidth*Mathf.Lerp(1,.23f,columnCollapse),(charging?Mathf.Lerp(.2f,2.15f,charge):Mathf.Lerp(2.15f,3.8f,Mathf.Clamp01(eruption*4)))*Mathf.Lerp(1,.18f,columnCollapse),beamWidth*Mathf.Lerp(1,.23f,columnCollapse));
            Draw(_beam,beam,spirit?element:blue,white,(charging?.8f+charge:3.4f)*(1-columnCollapse)*dissolve,t,0);
            bool burst=t>=p.ChargeEnd&&t<p.RevealStart||t>=p.ReleaseStart;
            float burstPhase=t<p.RevealStart?eruption:release;
            _star.transform.localPosition=Vector3.up*.04f;_star.transform.localRotation=Quaternion.Euler(0,t*62,0);_star.transform.localScale=Vector3.one*Mathf.Lerp(.45f,1.9f,Mathf.Clamp01(burstPhase*2));
            Draw(_star,burst&&VfxQualitySettings.Budget(0,1,1,1)>0,spirit?element:blue,white,2.8f*(1-burstPhase),t,1);
            for(int i=0;i<_air.Length;i++)
            {
                var l=_air[i];bool revealRibbon=spirit&&i<3;
                bool show=(t<p.RevealStart||revealRibbon)&&i<airBudget;Style(l,show,revealRibbon?Color.Lerp(element,edge,.28f):Color.Lerp(white,blue,charge*.6f),revealRibbon?.34f*dissolve:(.25f+.55f*charge)*dissolve,revealRibbon?.034f:.025f+.035f*charge);
                if(show)for(int j=0;j<l.positionCount;j++)
                {float f=j/(float)(l.positionCount-1),a=i*1.2566f+f*5.6f-t*(3+charge*7);float r=Mathf.Lerp(1.27f,.32f,f)*Mathf.Lerp(1,.73f,charge);
                    l.SetPosition(j,revealRibbon?Radial(a,Mathf.Lerp(1.6f,.38f,release)*(1-.15f*f),.35f+f*1.9f+i*.08f-release*.2f):Radial(a,r,.08f+f*.55f+i*.045f));}
            }
            for(int i=0;i<_runes.Length;i++)
            {
                var l=_runes[i];bool show=t>=p.SetupEnd&&i<Mathf.CeilToInt(charge*runeBudget)&&t<p.Duration;Style(l,show,spirit?edge:blue,.75f*dissolve,.024f);
                if(show){float a=i*2*Mathf.PI/runeBudget+t*.33f;l.SetPosition(0,Radial(a-.11f,.76f,.025f));l.SetPosition(1,Radial(a-.05f,.89f,.025f));l.SetPosition(2,Radial(a+.08f,.85f,.025f));l.SetPosition(3,Radial(a+.12f,.74f,.025f));l.SetPosition(4,Radial(a,.80f,.025f));}
            }
            bool lightning=t>=p.LightningStart&&t<p.LightningEnd;
            for(int i=0;i<_bolts.Length;i++)
            {
                var l=_bolts[i];bool show=lightning&&i<boltBudget;float phase=t*16+i*1.7f;Style(l,show,v.Lightning,.55f+.3f*Mathf.Sin(phase)*Mathf.Sin(phase),i<3?.036f:.018f);
                if(show)for(int j=0;j<12;j++){float f=j/11f,a=i*2.09f+f*1.7f+t*2.3f;float r=.25f+Mathf.Sin(f*Mathf.PI)*.64f+.12f*Mathf.Sin(j*12.3f+Mathf.Floor(t*14)*3.4f+i);l.SetPosition(j,Radial(a,r,(i<3?3.2f:1.65f)*(1-f)+.03f));}
            }
            for(int i=0;i<_rays.Length;i++)
            {
                var l=_rays[i];bool show=(burst||spirit)&&i<rayBudget;float a=i*2.39996f+t*.9f;float f=Mathf.Repeat(t*2.2f+i*.173f,1);float r=spirit?Mathf.Lerp(1.8f,.2f,release):Mathf.Lerp(.2f,1.6f,f);
                Style(l,show,spirit?edge:white,(1-f)*dissolve*.72f,.016f+.015f*(1-f));if(show){var q=Radial(a,r,.12f+f*(spirit?1.7f:.65f));l.SetPosition(0,q);l.SetPosition(1,q+Radial(a,.12f+.2f*f,.05f));}
            }
            Style(_wave,burst,spirit?edge:blue,(1-burstPhase)*.9f,.05f*(1-burstPhase)+.012f);
            if(burst)for(int j=0;j<65;j++)_wave.SetPosition(j,Radial(j*2*Mathf.PI/64,Mathf.Lerp(.38f,2.1f,burstPhase),.035f));
            for(int i=0;i<3;i++)
            {
                var r=_spirits[i];bool show=spirit&&i==(int)v.Shape&&release<1;float grow=Mathf.SmoothStep(0,1,P(t,p.RevealStart,p.RevealStart+.35f));
                float orbit=reveal*2*Mathf.PI;float dive=P(t,p.RevealStart+.78f,p.ReleaseStart);
                r.transform.localPosition=new Vector3(Mathf.Sin(orbit)*.36f*(1-dive),1.75f+Mathf.Sin(reveal*Mathf.PI)*.22f-release*1.05f, -.35f-Mathf.Sin(reveal*Mathf.PI)*.35f-dive*.65f);
                r.transform.localRotation=Quaternion.Euler(-12f,Mathf.Sin(orbit)*23f,Mathf.Sin(orbit)*9f);
                r.transform.localScale=Vector3.one*(.99f+.12f*dive)*grow*Mathf.Lerp(1,.18f,release);
                Draw(r,show,element,edge,1.35f*grow*dissolve,t,1);
            }
        }
        internal void Clear()
        {if(_beam)_beam.enabled=false;if(_star)_star.enabled=false;if(_wave)_wave.enabled=false;foreach(var r in _air)if(r)r.enabled=false;foreach(var r in _runes)if(r)r.enabled=false;foreach(var r in _bolts)if(r)r.enabled=false;foreach(var r in _rays)if(r)r.enabled=false;foreach(var r in _spirits)if(r)r.enabled=false;}
        internal void ReleaseResources(){Clear();foreach(var m in _meshes)if(m)Destroy(m);_meshes.Clear();if(_energy)Destroy(_energy);if(_ribbon)Destroy(_ribbon);_energy=null;_ribbon=null;}
        void OnDestroy()=>ReleaseResources();
    }
}
