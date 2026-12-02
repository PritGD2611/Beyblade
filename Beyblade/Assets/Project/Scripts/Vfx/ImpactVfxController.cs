using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Read-only presentation event for optional audio listeners.</summary>
    public readonly struct ImpactVfxCue
    {
        public readonly Vector3 Point;
        public readonly float Impulse;
        public readonly ImpactTier Tier;
        public readonly bool Wall;
        public ImpactVfxCue(Vector3 point,float impulse,ImpactTier tier,bool wall)
        { Point=point; Impulse=impulse; Tier=tier; Wall=wall; }
    }

    /// <summary>Stage-local contact visuals. Allocates only during initialization and releases on teardown.</summary>
    public sealed class ImpactVfxController : MonoBehaviour
    {
        sealed class Layer
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
        }
        sealed class Contact
        {
            public Layer Flash, Floor, Vertical;
            public bool Active, Wall, HasFlash, HasVertical, Reduced;
            public float Age, RingLifetime, RingRadius, RingGain, FlashRadius, FlashGain, Strength;
            public ImpactTier Tier;
            public Vector3 Point, FloorPoint;
            public Color Primary, Secondary;
            public Quaternion VerticalRotation;
        }

        static readonly int ShapeId=Shader.PropertyToID("_Shape");
        static readonly int PrimaryId=Shader.PropertyToID("_Primary");
        static readonly int SecondaryId=Shader.PropertyToID("_Secondary");
        static readonly int GainId=Shader.PropertyToID("_Gain");
        static readonly int WidthId=Shader.PropertyToID("_Width");
        static readonly Quaternion GroundRotation=Quaternion.Euler(90f,0f,0f);
        const int MaxVerticalRings=2;
        ImpactVfxProfile _profile;
        bool _ownsProfile, _initialized, _reducedMotion;
        Contact[] _pool;
        Material _material;
        Mesh _quad;
        Camera _camera;
        float _flashCooldown;
        public bool Ready => _pool != null && _material && _quad;
        public int Capacity => _pool?.Length ?? 0;
        public int ActiveBudget => Mathf.Min(Capacity,VfxQualitySettings.Budget(2,4,Capacity,Capacity));
        public int VerticalBudget => VfxQualitySettings.Budget(0,1,MaxVerticalRings,MaxVerticalRings);
        bool CoreAllowed => VfxQualitySettings.Budget(0,1,1,1)>0;
        public int ActiveCount
        {
            get
            {
                int count=0;
                if (_pool != null) foreach(var contact in _pool) if(contact.Active) count++;
                return count;
            }
        }
        public int ActiveFlashCount
        {
            get
            {
                int count=0;
                if (_pool != null) foreach(var contact in _pool)
                    if(contact.Active && contact.Flash.Renderer.enabled) count++;
                return count;
            }
        }
        public int ActiveVerticalCount
        {
            get
            {
                int count=0;
                if (_pool != null) foreach(var contact in _pool)
                    if(contact.Active && contact.Vertical.Renderer.enabled) count++;
                return count;
            }
        }

        public event Action<ImpactVfxCue> OnImpactLight;
        public event Action<ImpactVfxCue> OnImpactMedium;
        public event Action<ImpactVfxCue> OnImpactHeavy;

        /// <summary>Preallocate one flash, floor wave and vertical wave per pooled contact.</summary>
        public void Initialize()
        {
            if (_initialized) return;
            _initialized=true;
            _profile=Resources.Load<ImpactVfxProfile>("Vfx/ImpactVfxProfile");
            _ownsProfile=!_profile;
            if(_ownsProfile) _profile=ScriptableObject.CreateInstance<ImpactVfxProfile>();
            var shader=Resources.Load<Shader>("BCSImpactWave");
            if(!shader || !shader.isSupported) return;
            _camera=Camera.main;
            _material=new Material(shader) { name="Impact waves (stage owned)" };
            _quad=new Mesh { name="Impact wave unit quad" };
            _quad.vertices=new[] {new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            _quad.uv=new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            _quad.triangles=new[] {0,1,2,0,2,3};
            _quad.RecalculateBounds();
            _quad.UploadMeshData(true);
            _pool=new Contact[_profile.Capacity];
            for(int i=0;i<_pool.Length;i++)
            {
                _pool[i]=new Contact
                {
                    Flash=CreateLayer("Impact core "+i,0),
                    Floor=CreateLayer("Impact floor wave "+i,1),
                    Vertical=CreateLayer("Impact vertical wave "+i,2)
                };
            }
        }

        Layer CreateLayer(string name,float shape)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.layer=gameObject.layer;
            go.transform.SetParent(transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=_quad;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=_material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.enabled=false;
            var block=new MaterialPropertyBlock();
            block.SetFloat(ShapeId,shape);
            return new Layer { Transform=go.transform,Renderer=renderer,Block=block };
        }

        /// <summary>Use the supplied point for both contact core and floor wave.</summary>
        public ImpactTier Trigger(Vector3 worldPoint,float impulse,Color teamA,Color teamB,bool wall=false) =>
            Trigger(worldPoint,worldPoint,impulse,teamA,teamB,wall);

        /// <summary>Separate the elevated contact point from the sampled stadium surface point.</summary>
        public ImpactTier Trigger(Vector3 contactPoint,Vector3 floorPoint,float impulse,Color teamA,Color teamB,bool wall=false)
        {
            if(!_profile || !isActiveAndEnabled || !Finite(contactPoint) || !Finite(floorPoint)) return ImpactTier.None;
            ImpactTier tier=_profile.Classify(impulse);
            if(tier==ImpactTier.None) return tier;
            if(Ready)
            {
                ApplyBudget();
                Contact contact=RecentEquivalent(contactPoint,tier,wall)?null:Acquire(tier);
                if(contact!=null)
                {
                    Reset(contact);
                    contact.Active=true;contact.Tier=tier;contact.Point=contactPoint;
                    contact.FloorPoint=floorPoint;contact.Wall=wall;contact.Reduced=_reducedMotion;
                    contact.Primary=SafeColor(teamA);contact.Secondary=wall?contact.Primary:SafeColor(teamB);
                    contact.Strength=_profile.Strength(impulse);
                    contact.RingRadius=_profile.RingRadius(tier)*(wall?.72f:1f);
                    contact.RingLifetime=_profile.RingLifetime(tier)*(wall?.8f:1f);
                    contact.RingGain=_profile.RingGain(tier);
                    contact.FlashRadius=_profile.FlashRadius(tier);
                    contact.FlashGain=_profile.FlashGain(tier);
                    // One brief local flash at a time. A dense solver contact batch cannot
                    // stack multiple white cores or continually restart an existing flash.
                    contact.HasFlash=!_reducedMotion && CoreAllowed && _flashCooldown<=0f;
                    if(contact.HasFlash) _flashCooldown=Mathf.Max(_profile.FlashCooldown,_profile.FlashLifetime);
                    contact.HasVertical=!_reducedMotion && tier==ImpactTier.Heavy && !wall &&
                        ActiveVerticalCount<VerticalBudget;
                    Vector3 facing=_camera?_camera.transform.position-contactPoint:Vector3.forward;
                    facing.y=0;
                    contact.VerticalRotation=Quaternion.LookRotation(facing.sqrMagnitude>.0001f?facing:Vector3.forward,Vector3.up);
                    Pose(contact);
                }
            }
            Publish(new ImpactVfxCue(contactPoint,impulse,tier,wall));
            return tier;
        }

        Contact Acquire(ImpactTier incoming)
        {
            bool room=ActiveCount<ActiveBudget;
            Contact candidate=null;
            foreach(var item in _pool)
            {
                if(!item.Active){if(room)return item;continue;}
                if(candidate==null || (int)item.Tier<(int)candidate.Tier ||
                    (item.Tier==candidate.Tier && (item.Age>candidate.Age ||
                    (item.Age==candidate.Age && candidate.HasFlash&&!item.HasFlash)))) candidate=item;
            }
            // Light contacts cannot evict a heavy hit; drop cosmetic overflow instead.
            return candidate!=null && (int)candidate.Tier<=(int)incoming ? candidate : null;
        }

        void ApplyBudget()
        {
            int budget=ActiveBudget;
            for(int count=ActiveCount;count>budget;count--)
            {
                Contact weakest=null;
                foreach(var c in _pool)
                    if(c.Active&&(weakest==null||(int)c.Tier<(int)weakest.Tier||
                        (c.Tier==weakest.Tier&&c.Age>weakest.Age)))weakest=c;
                if(weakest==null)break;
                Reset(weakest);
            }
            int remainingVertical=VerticalBudget;
            foreach(var c in _pool)
            {
                if(!c.Active)continue;
                if(!CoreAllowed||_reducedMotion){c.HasFlash=false;c.Flash.Renderer.enabled=false;}
                if(c.HasVertical&&(_reducedMotion||remainingVertical--<=0))
                {c.HasVertical=false;c.Vertical.Renderer.enabled=false;}
            }
        }

        bool RecentEquivalent(Vector3 point,ImpactTier tier,bool wall)
        {
            // A solver can report the same contact across adjacent substeps. Coalesce
            // only its presentation, preserving every authoritative audio cue.
            foreach(var item in _pool)
                if(item.Active && item.Wall==wall && (int)item.Tier>=(int)tier &&
                    item.Age<.035f && (item.Point-point).sqrMagnitude<.01f) return true;
            return false;
        }

        void Publish(ImpactVfxCue cue)
        {
            var handler=cue.Tier==ImpactTier.Heavy?OnImpactHeavy:
                cue.Tier==ImpactTier.Medium?OnImpactMedium:OnImpactLight;
            // An optional audio listener must never unwind the authoritative collision callback.
            try { handler?.Invoke(cue); }
            catch(Exception exception) { Debug.LogException(exception,this); }
        }

        /// <summary>Advance only the visual clock. No gameplay or global time-scale changes.</summary>
        public void Tick(float unscaledDt)
        {
            if(!Ready || !isActiveAndEnabled || !Finite(unscaledDt) || unscaledDt<0f) return;
            ApplyBudget();
            if(unscaledDt==0f)return;
            _flashCooldown=Mathf.Max(0f,_flashCooldown-unscaledDt);
            foreach(var item in _pool)
            {
                if(!item.Active)continue;
                item.Age+=unscaledDt;
                if(item.Age>=Mathf.Max(item.RingLifetime,
                    item.HasVertical?_profile.VerticalLifetime:item.HasFlash?_profile.FlashLifetime:0f))
                    Reset(item);
                else Pose(item);
            }
        }

        void Pose(Contact c)
        {
            float t=Mathf.Clamp01(c.Age/c.RingLifetime);
            float ease=1f-(1f-t)*(1f-t);
            float fade=(1f-t)*(1f-t);
            float radius=Mathf.Lerp(.14f,c.RingRadius,ease);
            float gain=c.RingGain*(.75f+.25f*c.Strength)*fade;
            // Reduced motion keeps a small stationary soft ring and removes both flash
            // and vertical effects; no camera animation or screen-space brightness.
            if(c.Reduced){radius=c.RingRadius*.52f;gain=Mathf.Min(.65f,gain);}
            Draw(c.Floor,t<1f,c.FloorPoint,GroundRotation,new Vector2(radius,radius),
                c.Primary,c.Secondary,gain,Mathf.Lerp(.13f,.055f,t));

            float flashT=Mathf.Clamp01(c.Age/_profile.FlashLifetime);
            float flashFade=(1f-flashT)*(1f-flashT);
            Quaternion billboard=_camera?_camera.transform.rotation:Quaternion.identity;
            float fr=c.FlashRadius*(.8f+.4f*flashT);
            Draw(c.Flash,c.HasFlash&&flashT<1f,c.Point,billboard,
                new Vector2(fr*(c.Wall?.64f:1f),fr),c.Primary,c.Secondary,c.FlashGain*flashFade,.12f);

            float vt=Mathf.Clamp01(c.Age/_profile.VerticalLifetime);
            float vr=Mathf.Lerp(.18f,_profile.VerticalRadius,1f-(1f-vt)*(1f-vt));
            Draw(c.Vertical,c.HasVertical&&vt<1f,c.Point,c.VerticalRotation,new Vector2(vr,vr),
                c.Secondary,c.Primary,c.RingGain*.62f*(1f-vt)*(1f-vt),Mathf.Lerp(.09f,.05f,vt));
        }

        static void Draw(Layer layer,bool visible,Vector3 position,Quaternion rotation,Vector2 size,
            Color primary,Color secondary,float gain,float width)
        {
            if(layer.Renderer.enabled!=visible) layer.Renderer.enabled=visible;
            if(!visible)return;
            layer.Transform.SetPositionAndRotation(position,rotation);
            layer.Transform.localScale=new Vector3(size.x,size.y,1f);
            layer.Block.SetColor(PrimaryId,primary);
            layer.Block.SetColor(SecondaryId,secondary);
            layer.Block.SetFloat(GainId,gain);
            layer.Block.SetFloat(WidthId,width);
            layer.Renderer.SetPropertyBlock(layer.Block);
        }

        static void Reset(Contact c)
        {
            c.Active=false;c.Age=0;
            if(c.Flash.Renderer)c.Flash.Renderer.enabled=false;
            if(c.Floor.Renderer)c.Floor.Renderer.enabled=false;
            if(c.Vertical.Renderer)c.Vertical.Renderer.enabled=false;
        }

        /// <summary>Suppress motion and clear existing bright effects immediately.</summary>
        public void SetReducedMotion(bool value)
        {
            if(_reducedMotion==value)return;
            _reducedMotion=value;
            Clear();
        }

        /// <summary>Clear on pause, replay seek, hidden stage or terminal inspection.</summary>
        public void Clear()
        {
            if(_pool!=null) foreach(var item in _pool) Reset(item);
            _flashCooldown=0f;
        }

        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        static Color SafeColor(Color c)=>Finite(c.r)&&Finite(c.g)&&Finite(c.b)?
            new Color(Mathf.Clamp01(c.r),Mathf.Clamp01(c.g),Mathf.Clamp01(c.b),1f):Color.white;
        void OnDisable()=>Clear();
        void OnDestroy()=>ReleaseResources();
        // Also used by edit-time authoring tools: Unity does not guarantee
        // OnDestroy on components that have never entered PlayMode.
        public void ReleaseResources()
        {
            Clear();
            if(_pool!=null)foreach(var item in _pool)
            {
                if(item.Flash.Transform)Release(item.Flash.Transform.gameObject);
                if(item.Floor.Transform)Release(item.Floor.Transform.gameObject);
                if(item.Vertical.Transform)Release(item.Vertical.Transform.gameObject);
            }
            Release(_material);Release(_quad);
            if(_ownsProfile)Release(_profile);
            _pool=null;_material=null;_quad=null;_profile=null;_ownsProfile=false;_initialized=false;
        }
        static void Release(UnityEngine.Object value)
        {
            if(!value)return;
            if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);
        }
    }
}
