using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Stage-local materials and fixed-capacity surface response. No simulation writes or global shader state.</summary>
    internal sealed class ArenaSurfaceVfx : MonoBehaviour
    {
        internal const int Capacity = 4;
        internal const float Lifetime = .8f;
        static readonly int ClockId = Shader.PropertyToID("_ArenaClock");
        static readonly int TopAId = Shader.PropertyToID("_TopA");
        static readonly int TopBId = Shader.PropertyToID("_TopB");
        static readonly int RippleId = Shader.PropertyToID("_Ripples");
        readonly Vector4[] _ripples = new Vector4[Capacity];
        readonly Material[] _materials = new Material[4];
        ArenaVisualTheme _theme;
        bool _ownedTheme, _static;
        float _clock;
        int _next;
        Vector4 _a, _b;
        internal ArenaVisualTheme Theme => _theme;
        internal Material MaterialFor(int mode) => _materials[mode];
        internal int ActiveRipples { get { int n=0; foreach(var r in _ripples) if(r.w>0) n++; return n; } }
        internal float Clock => _clock;

        internal void Initialize(string stadiumId, float radius)
        {
            _theme = ArenaVisualTheme.Resolve(stadiumId,out _ownedTheme);
            var shader = Resources.Load<Shader>("BCSArenaSurface");
            if (!shader || !shader.isSupported) return;
            // Four reusable modes: floor, structural alloy, bright rim, and LED trim.
            for(int i=0;i<_materials.Length;i++)
            {
                var m = new Material(shader) { name="Arena theme "+_theme.StadiumId+" / "+i };
                _materials[i]=m;
                m.SetFloat("_SurfaceMode",i);
                m.SetColor("_BaseColor",i==0?_theme.Floor:_theme.Alloy);
                m.SetColor("_Primary",_theme.Primary);
                m.SetColor("_Secondary",_theme.Secondary);
                m.SetFloat("_Metallic",_theme.Metallic);
                m.SetFloat("_Smoothness",_theme.Smoothness);
                m.SetFloat("_Wear",_theme.Wear);
                m.SetFloat("_PatternGain",_theme.Pattern);
                m.SetFloat("_RingGain",_theme.RingGain);
                m.SetFloat("_ArenaRadius",Mathf.Max(.5f,radius));
                m.SetVectorArray(RippleId,_ripples);
            }
        }

        // Rebind only known imported arena material slots, never tops, or shared source assets.
        internal void Apply(GameObject root, bool bowl, bool fallbackFloor=false)
        {
            if(!root||!_materials[0])return;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots=renderer.sharedMaterials;
                bool changed=false;
                for(int i=0;i<slots.Length;i++)
                {
                    if(!slots[i])continue;
                    string name=slots[i].name;
                    int mode= fallbackFloor?0:
                        name=="BCS_StadiumFloor"? (bowl?0:1):
                        name=="BCS_StadiumRim"? (bowl?2:1):
                        name=="BCS_DarkGraphite"||name=="BCS_SatinAlloy"?1:
                        name=="BCS_Cobalt"||name=="BCS_Amber"||name=="BCS_GlassTeal"?3:-1;
                    if(mode<0)continue;
                    slots[i]=_materials[mode];changed=true;
                }
                if(changed)renderer.sharedMaterials=slots;
            }
        }

        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        internal void Observe(Vector3 a, Vector3 b, bool liveA, bool liveB)
        {
            _a = new Vector4(a.x,a.z,0,liveA&&Finite(a.x)&&Finite(a.z)?1:0);
            _b = new Vector4(b.x,b.z,0,liveB&&Finite(b.x)&&Finite(b.z)?1:0);
            if(_a.w==0)_a=Vector4.zero;
            if(_b.w==0)_b=Vector4.zero;
        }

        internal void Impact(Vector2 p,float impulse)
        {
            if(_static||!isActiveAndEnabled||!Finite(p.x)||!Finite(p.y)||!Finite(impulse)||impulse<.012f)return;
            _ripples[_next]=new Vector4(p.x,p.y,0,Mathf.Clamp01(impulse/.14f));
            _next=(_next+1)%Capacity;
        }

        internal void SetStatic(bool value)
        {
            if(_static==value)return;
            _static=value;
            if(value)ResetTransient();
        }

        internal void ResetTransient()
        {
            System.Array.Clear(_ripples,0,Capacity); _next=0;
            Push();
        }

        internal void Tick(float dt)
        {
            if(!_static&&Finite(dt)&&dt>0)
            {
                dt=Mathf.Min(dt,.1f);
                _clock=Mathf.Repeat(_clock+dt,120f);
                for(int i=0;i<Capacity;i++) if(_ripples[i].w>0)
                {
                    _ripples[i].z+=dt;
                    if(_ripples[i].z>=Lifetime)_ripples[i]=Vector4.zero;
                }
            }
            Push();
        }

        void Push()
        {
            foreach(var m in _materials) if(m)
            {
                m.SetFloat(ClockId,_static?0:_clock);
                m.SetVector(TopAId,_a);m.SetVector(TopBId,_b);
                m.SetVectorArray(RippleId,_ripples);
            }
        }
        void OnDisable(){_a=_b=Vector4.zero;_clock=0;ResetTransient();}
        void OnDestroy()
        {
            foreach(var m in _materials)if(m)Destroy(m);
            if(_ownedTheme&&_theme)Destroy(_theme);
        }
    }
}
