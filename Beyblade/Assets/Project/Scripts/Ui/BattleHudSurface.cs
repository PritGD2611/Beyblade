using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Noninteractive, texture-free glass gradients and rounded live action backgrounds.</summary>
    internal sealed class BattleHudSurface : BaseMeshEffect
    {
        bool _pill,_contrast;
        public void Configure(bool pill,bool contrast)
        { _pill=pill;_contrast=contrast;graphic.SetVerticesDirty(); }
        public void SetContrast(bool value)
        { if(_contrast==value)return;_contrast=value;graphic.SetVerticesDirty(); }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive()||mesh.currentVertCount==0)return;
            Rect r=graphic.rectTransform.rect;
            if(r.width<=0||r.height<=0)return;
            Color c=graphic.color;
            if(_pill)
            {
                mesh.Clear();
                float radius=Mathf.Min(18f,Mathf.Min(r.width,r.height)*.45f);
                mesh.AddVert(r.center,c,Vector2.zero);
                for(int corner=0;corner<4;corner++)
                {
                    Vector2 center=new Vector2(corner==0||corner==3?r.xMax-radius:r.xMin+radius,
                        corner<2?r.yMax-radius:r.yMin+radius);
                    for(int i=0;i<=5;i++)
                    {
                        float a=(corner*90+i*18)*Mathf.Deg2Rad;
                        mesh.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,c,Vector2.zero);
                    }
                }
                for(int i=1;i<=24;i++)mesh.AddTriangle(0,i,i==24?1:i+1);
                return;
            }
            if(_contrast)return; // retain opaque accessibility palette exactly
            mesh.Clear();
            const int nx=8,ny=5;
            for(int y=0;y<=ny;y++)
            for(int x=0;x<=nx;x++)
            {
                float u=x/(float)nx,v=y/(float)ny;
                // A subtle deterministic grain over the vertical glass gradient.
                float grain=((x*17+y*31+x*y*7)%11-5)*.0012f;
                Color shade=new Color(c.r+.012f+.033f*v+grain,c.g+.014f+.045f*v+grain,
                    c.b+.018f+.055f*v+grain,Mathf.Lerp(.92f,.98f,v)*c.a);
                mesh.AddVert(new Vector3(Mathf.Lerp(r.xMin,r.xMax,u),Mathf.Lerp(r.yMin,r.yMax,v)),shade,Vector2.zero);
            }
            for(int y=0;y<ny;y++)
            for(int x=0;x<nx;x++)
            {
                int i=y*(nx+1)+x;
                mesh.AddTriangle(i,i+nx+1,i+nx+2);mesh.AddTriangle(i,i+nx+2,i+1);
            }
        }
    }

    /// <summary>Procedural symbols for the two common live actions, without adding or replacing labels.</summary>
    internal sealed class BattleHudActionIcon : MaskableGraphic
    {
        int _kind;
        public void Configure(int kind)
        {
            raycastTarget=false;
            if(_kind==kind)return;
            _kind=kind;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(_kind==0)return;
            Rect r=rectTransform.rect;
            Vector2 c=r.center;
            float s=Mathf.Min(r.width,r.height)*.34f;
            if(_kind==1)
            {
                Line(mesh,c+new Vector2(-s,-s*.3f),c+new Vector2(-s*.35f,s*.38f));
                Line(mesh,c+new Vector2(-s*.35f,s*.38f),c+new Vector2(s*.20f,-s*.15f));
                Line(mesh,c+new Vector2(s*.20f,-s*.15f),c+new Vector2(s,s*.8f));
            }
            else
            {
                Line(mesh,c+new Vector2(-s,-s),c+new Vector2(-s,s));
                Line(mesh,c+new Vector2(-s,s),c+new Vector2(0,s));
                Line(mesh,c+new Vector2(-s,-s),c+new Vector2(0,-s));
                Line(mesh,c+new Vector2(-s*.5f,0),c+new Vector2(s,0));
                Line(mesh,c+new Vector2(s*.35f,s*.6f),c+new Vector2(s,0));
                Line(mesh,c+new Vector2(s*.35f,-s*.6f),c+new Vector2(s,0));
            }
        }
        void Line(VertexHelper mesh,Vector2 a,Vector2 b)
        {
            Vector2 d=(b-a).normalized;
            Vector2 side=new Vector2(-d.y,d.x)*1.25f;
            int i=mesh.currentVertCount;
            mesh.AddVert(a-side,color,Vector2.zero);mesh.AddVert(a+side,color,Vector2.zero);
            mesh.AddVert(b+side,color,Vector2.zero);mesh.AddVert(b-side,color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
        }
    }

    /// <summary>Pure cosmetic smoothing. Numeric telemetry remains exact.</summary>
    public static class BattleHudMotion
    {
        public static float Fraction(float value)=>float.IsNaN(value)||float.IsInfinity(value)?0:Mathf.Clamp01(value);
        public static float Step(float current,float target,float dt,bool snap,float response)
        {
            target=Fraction(target);
            if(snap)return target;
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<=0)return Fraction(current);
            if(float.IsNaN(response)||float.IsInfinity(response))response=18f;
            float v=Mathf.Lerp(Fraction(current),target,1-Mathf.Exp(-Mathf.Clamp(response,8f,30f)*Mathf.Min(dt,.1f)));
            return Mathf.Abs(v-target)<.001f?target:v;
        }
        public static Color StressColor(float stress,bool contrast)
        {
            stress=Fraction(stress);
            if(contrast)return new Color32(255,194,104,255);
            return stress<.55f
                ? Color.Lerp(new Color32(69,218,239,255),new Color32(255,172,92,255),Mathf.InverseLerp(.15f,.55f,stress))
                : Color.Lerp(new Color32(255,172,92,255),new Color32(255,69,91,255),Mathf.InverseLerp(.55f,.95f,stress));
        }
    }

    internal sealed class BattleHudMeter
    {
        readonly RectTransform _fill;
        readonly Image _image,_tip;
        readonly Text _value;
        readonly Color _team;
        readonly bool _stress;
        readonly BattleHudProfile _profile;
        float _shown;
        float _flash;
        int _percent=-1;
        public BattleHudMeter(RectTransform fill,Image image,Image tip,Text value,Color team,bool stress,BattleHudProfile profile)
        { _fill=fill;_image=image;_tip=tip;_value=value;_team=team;_stress=stress;_profile=profile; }
        public void Set(float raw,float dt,bool snap,bool contrast)
        {
            float target=BattleHudMotion.Fraction(raw);
            _shown=BattleHudMotion.Step(_shown,target,dt,snap,_profile?_profile.BarResponse:18f);
            if(!Mathf.Approximately(_fill.anchorMax.x,_shown))_fill.anchorMax=new Vector2(_shown,1);
            int percent=Mathf.RoundToInt(target*100);
            if(_percent!=percent)
            {
                if(_percent>=0&&Mathf.Abs(percent-_percent)>=10)_flash=.14f;
                _percent=percent;_value.text=percent+"%";
            }
            _flash=snap?0:Mathf.Max(0,_flash-dt);
            Color tint=_stress?BattleHudMotion.StressColor(target,contrast):_team;
            float warning=_profile?_profile.WarningStability:.28f;
            if(!_stress&&target<warning&&!contrast)tint=Color.Lerp(_team,new Color32(255,75,95,255),1-target/warning);
            if(_image.color!=tint)_image.color=tint;
            bool tipVisible=_shown>.035f&&!contrast;
            if(_tip.enabled!=tipVisible)_tip.enabled=tipVisible;
            Color glow=Color.Lerp(new Color32(255,245,220,205),Color.white,_flash/.14f);
            if(_tip.color!=glow)_tip.color=glow;
        }
    }
}
