using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>One bounded result presentation, anchored to supplied terminal top positions.
    /// Never changes pose, simulation time, winner, rewards or replay state.</summary>
    public sealed class FinishPresentationVfx : MonoBehaviour
    {
        const int MaxPieces=48;
        const float GoldenAngle=2.39996323f;
        static readonly int ShapeId=Shader.PropertyToID("_Shape");
        static readonly int PrimaryId=Shader.PropertyToID("_Primary");
        static readonly int SecondaryId=Shader.PropertyToID("_Secondary");
        static readonly int GainId=Shader.PropertyToID("_Gain");
        static readonly int WidthId=Shader.PropertyToID("_Width");
        static readonly Quaternion GroundRotation=Quaternion.Euler(90,0,0);
        static readonly Color Gold=new Color(1f,.72f,.18f);
        static readonly Color Neutral=new Color(.70f,.78f,.88f);
        static readonly Color LossTint=new Color(1f,.28f,.095f);

        sealed class Ring
        {
            public Transform Node;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
        }
        struct Piece
        {
            public Vector3 Anchor,Velocity;
            public Color Tint;
            public float Delay,Lifetime,Size,Phase;
            public bool Celebration;
        }

        readonly Ring[] _rings=new Ring[2];
        readonly Piece[] _pieces=new Piece[MaxPieces];
        readonly Vector3[] _vertices=new Vector3[MaxPieces*4];
        readonly Color[] _colors=new Color[MaxPieces*4];
        readonly int[] _indices=new int[MaxPieces*6];
        FinishVfxProfile _profile;
        bool _ownsProfile,_initialized,_begun,_reduced;
        Material _ringMaterial,_pieceMaterial;
        Mesh _quad,_pieceMesh;
        MeshRenderer _pieceRenderer;
        Transform _pieceNode;
        Camera _camera;
        Vector3 _a,_b;
        Color _winnerTint;
        float _age,_duration;
        int _pieceCount,_visiblePieces;
        public bool Ready=>_rings[0]!=null&&_rings[1]!=null&&_pieceRenderer&&_pieceMesh&&_ringMaterial&&_pieceMaterial;
        public bool Active { get; private set; }
        public FinishReason LastReason { get; private set; }
        public int LastWinner { get; private set; }=-2;
        public int Capacity=>MaxPieces;
        public int ActivePieceCount=>_visiblePieces;
        public int PieceBudget=>VfxQualitySettings.Budget(0,Mathf.CeilToInt(MaxPieces*.5f),MaxPieces,MaxPieces);
        public Vector3 AnchorA=>_a;
        public Vector3 AnchorB=>_b;
        public int ActiveCount
        {
            get
            {
                int count=_visiblePieces;
                foreach(var ring in _rings)if(ring!=null&&ring.Renderer&&ring.Renderer.enabled)count++;
                return count;
            }
        }

        /// <summary>Allocate two rings and one batched piece mesh once per stage.</summary>
        public void Initialize()
        {
            if(_initialized)return;
            _initialized=true;
            _profile=Resources.Load<FinishVfxProfile>("Vfx/FinishVfxProfile");
            _ownsProfile=!_profile;
            if(_ownsProfile)_profile=ScriptableObject.CreateInstance<FinishVfxProfile>();
            var ringShader=Resources.Load<Shader>("BCSImpactWave");
            var pieceShader=Resources.Load<Shader>("BCSAdditiveEnergyRibbon");
            if(!ringShader||!pieceShader||!ringShader.isSupported||!pieceShader.isSupported)return;
            _camera=Camera.main;
            _ringMaterial=new Material(ringShader){name="Finish rings (stage owned)"};
            _pieceMaterial=new Material(pieceShader){name="Finish energy pieces (stage owned)"};
            _pieceMaterial.SetFloat(GainId,_profile.ParticleGain);
            _quad=new Mesh{name="Finish ring quad"};
            _quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            _quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            _quad.triangles=new[]{0,1,2,0,2,3};
            _quad.RecalculateBounds();_quad.UploadMeshData(true);
            for(int i=0;i<_rings.Length;i++)
            {
                var renderer=CreateRenderer("Terminal ring "+i,_quad,_ringMaterial);
                var block=new MaterialPropertyBlock();
                block.SetFloat(ShapeId,1);
                _rings[i]=new Ring{Node=renderer.transform,Renderer=renderer,Block=block};
            }
            _pieceMesh=new Mesh{name="Finish energy batch"};
            _pieceMesh.MarkDynamic();
            var uv=new Vector2[MaxPieces*4];
            for(int i=0;i<MaxPieces;i++)
            {
                int v=i*4,j=i*6;
                uv[v]=Vector2.zero;uv[v+1]=Vector2.right;uv[v+2]=Vector2.one;uv[v+3]=Vector2.up;
                _indices[j]=v;_indices[j+1]=v+1;_indices[j+2]=v+2;
                _indices[j+3]=v;_indices[j+4]=v+2;_indices[j+5]=v+3;
            }
            _pieceMesh.SetVertices(_vertices);_pieceMesh.SetColors(_colors);
            _pieceMesh.uv=uv;_pieceMesh.SetIndices(_indices,0,0,MeshTopology.Triangles,0,false);
            _pieceRenderer=CreateRenderer("Finish energy batch",_pieceMesh,_pieceMaterial);
            _pieceNode=_pieceRenderer.transform;
        }

        MeshRenderer CreateRenderer(string label,Mesh mesh,Material material)
        {
            var node=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            node.layer=gameObject.layer;
            node.transform.SetParent(transform,false);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.enabled=false;
            return renderer;
        }

        /// <summary>Start once per terminal result. Clear explicitly before a different round or replay seek.</summary>
        public void Begin(Vector3 a,Vector3 b,int winner,FinishReason reason,Color tint,bool reduced)
        {
            if(!Ready||!isActiveAndEnabled||_begun||!FinishVfxProfile.ValidOutcome(winner,reason)||
                !Finite(a)||!Finite(b))return;
            _begun=true;Active=true;LastWinner=winner;LastReason=reason;
            _a=a;_b=b;_reduced=reduced;_winnerTint=SafeColor(tint);
            _age=0;_pieceCount=0;_visiblePieces=0;
            _duration=reduced?_profile.ReducedLifetime:reason==FinishReason.Draw?
                _profile.TerminalLifetime:Mathf.Max(_profile.TerminalLifetime,_profile.CelebrationDelay+_profile.CelebrationLifetime);
            if(!reduced&&winner>=0)
            {
                Vector3 win=winner==0?a:b,lose=winner==0?b:a;
                // Only actual burst/ring-out outcomes get elimination fragments.
                if(reason==FinishReason.Burst||reason==FinishReason.RingOut)
                    AddLossPieces(lose,win,reason);
                AddCelebration(win);
            }
            Pose();
        }

        void AddLossPieces(Vector3 lose,Vector3 win,FinishReason reason)
        {
            int count=reason==FinishReason.Burst?_profile.BurstPieces:Mathf.Min(6,_profile.BurstPieces);
            Vector3 outward=lose-win;outward.y=0;
            outward=outward.sqrMagnitude>.0001f?outward.normalized:Vector3.forward;
            for(int i=0;i<count;i++)
            {
                float angle=i*GoldenAngle;
                Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                if(reason==FinishReason.RingOut)radial=(outward*2f+radial).normalized;
                Add(new Piece{Anchor=lose+Vector3.up*.12f,Velocity=radial*(.9f+(i%4)*.24f)+Vector3.up*(.55f+(i%3)*.23f),
                    Tint=Color.Lerp(LossTint,Gold,(i%3)*.22f),Lifetime=Mathf.Min(_profile.TerminalLifetime,.44f+(i%3)*.07f),
                    Size=.075f+(i%3)*.012f,Phase=angle});
            }
        }

        void AddCelebration(Vector3 winner)
        {
            for(int i=0;i<_profile.CelebrationPieces;i++)
            {
                float angle=i*GoldenAngle;
                Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Add(new Piece{Anchor=winner+Vector3.up*.18f,
                    Velocity=radial*(.35f+(i%5)*.10f)+Vector3.up*(1.65f+(i%4)*.21f),
                    Tint=i%3==0?Gold:Color.Lerp(_winnerTint,Color.white,.22f),
                    Delay=_profile.CelebrationDelay+(i%4)*.035f,
                    Lifetime=_profile.CelebrationLifetime-(i%4)*.035f,
                    Size=.067f+(i%3)*.014f,Phase=angle,Celebration=true});
            }
        }
        void Add(Piece piece){if(_pieceCount<MaxPieces)_pieces[_pieceCount++]=piece;}

        /// <summary>Advance only local visual time; invalid or paused deltas do not animate.</summary>
        public void Tick(float dt)
        {
            if(!Active||!isActiveAndEnabled||!Finite(dt)||dt<0)return;
            _age+=dt;
            if(_age>=_duration){StopVisuals();return;}
            Pose();
        }

        void Pose()
        {
            if(LastReason==FinishReason.Draw)
            {
                DrawRing(_rings[0],_a,Neutral,false,false);
                DrawRing(_rings[1],_b,Neutral,false,false);
            }
            else
            {
                Vector3 win=LastWinner==0?_a:_b,lose=LastWinner==0?_b:_a;
                DrawRing(_rings[0],win,_winnerTint,true,false);
                if(LastReason!=FinishReason.Timeout)
                    DrawRing(_rings[1],lose,LossTint,false,LastReason==FinishReason.SpinOut);
                else _rings[1].Renderer.enabled=false;
            }
            PosePieces();
        }

        void DrawRing(Ring ring,Vector3 anchor,Color tint,bool victory,bool contract)
        {
            float delay=victory&&!_reduced?_profile.CelebrationDelay:0f;
            float life=_reduced?_profile.ReducedLifetime:victory?_profile.CelebrationLifetime:_profile.TerminalLifetime;
            float age=_age-delay;
            bool show=age>=0&&age<life;
            ring.Renderer.enabled=show;
            if(!show)return;
            float t=Mathf.Clamp01(age/life),ease=1-(1-t)*(1-t);
            float target=victory?_profile.WinnerRadius:_profile.TerminalRadius;
            float radius=_reduced?target*.55f:contract?Mathf.Lerp(target,.22f,ease):Mathf.Lerp(.28f,target,ease);
            // Keep geometry just above the supplied terminal position; never project a ring-out
            // back into the arena or replace recorded top coordinates.
            ring.Node.SetPositionAndRotation(anchor+Vector3.up*.055f,GroundRotation);
            ring.Node.localScale=new Vector3(radius,radius,1f);
            float gain=_profile.RingGain*(1-t)*(1-t)*(victory?.8f:1f);
            if(_reduced)gain=Mathf.Min(.55f,gain);
            ring.Block.SetColor(PrimaryId,tint);
            ring.Block.SetColor(SecondaryId,victory?Gold:tint);
            ring.Block.SetFloat(GainId,gain);
            ring.Block.SetFloat(WidthId,_reduced?.08f:Mathf.Lerp(.12f,.055f,t));
            ring.Renderer.SetPropertyBlock(ring.Block);
        }

        void PosePieces()
        {
            _visiblePieces=0;
            if(_reduced||_pieceCount==0||PieceBudget==0){_pieceRenderer.enabled=false;return;}
            // Select a deterministic subset of each family, including delayed
            // celebration pieces. Keep all authored entries in the fixed pool
            // so switching tiers never reallocates or replays the result.
            int losses=0,celebrations=0;
            bool half=VfxQualitySettings.Budget(0,1,2,2)==1;
            Vector3 right=_camera?_camera.transform.right:Vector3.right;
            Vector3 up=_camera?_camera.transform.up:Vector3.up;
            Matrix4x4 toLocal=_pieceNode.worldToLocalMatrix;
            Bounds bounds=default;
            for(int i=0;i<_pieceCount;i++)
            {
                Piece p=_pieces[i];
                int ordinal=p.Celebration?celebrations++:losses++;
                if(half&&(ordinal&1)!=0)continue;
                float age=_age-p.Delay;
                if(age<0||age>=p.Lifetime)continue;
                float t=age/p.Lifetime;
                Vector3 center=p.Anchor+p.Velocity*age+Vector3.down*(p.Celebration?1.20f:.75f)*age*age;
                float angle=p.Phase+age*(p.Celebration?3.6f:7f);
                Vector3 u=(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*p.Size*.45f;
                Vector3 v=(-right*Mathf.Sin(angle)+up*Mathf.Cos(angle))*p.Size*(p.Celebration?1f:1.65f);
                float fade=Mathf.Clamp01((1-t)*2.4f);
                Color color=p.Tint;color.a=fade;
                int j=_visiblePieces*4;
                _vertices[j]=toLocal.MultiplyPoint3x4(center-u-v);
                _vertices[j+1]=toLocal.MultiplyPoint3x4(center+u-v);
                _vertices[j+2]=toLocal.MultiplyPoint3x4(center+u+v);
                _vertices[j+3]=toLocal.MultiplyPoint3x4(center-u+v);
                for(int k=0;k<4;k++)
                {
                    _colors[j+k]=color;
                    if(_visiblePieces==0&&k==0)bounds=new Bounds(_vertices[j+k],Vector3.zero);
                    else bounds.Encapsulate(_vertices[j+k]);
                }
                _visiblePieces++;
            }
            _pieceRenderer.enabled=_visiblePieces>0;
            if(_visiblePieces==0)return;
            _pieceMesh.SetVertices(_vertices,0,_vertices.Length,MeshUpdateFlags.DontRecalculateBounds);
            _pieceMesh.SetColors(_colors,0,_colors.Length,MeshUpdateFlags.DontRecalculateBounds);
            _pieceMesh.SetIndices(_indices,0,_visiblePieces*6,MeshTopology.Triangles,0,false);
            bounds.Expand(.04f);_pieceMesh.bounds=bounds;
        }

        void StopVisuals()
        {
            Active=false;_visiblePieces=0;_pieceCount=0;
            foreach(var ring in _rings)if(ring!=null&&ring.Renderer)ring.Renderer.enabled=false;
            if(_pieceRenderer)_pieceRenderer.enabled=false;
        }

        /// <summary>Clear terminal identity and all transient geometry on lifecycle transitions.</summary>
        public void Clear()
        {
            StopVisuals();_begun=false;LastWinner=-2;LastReason=FinishReason.None;
            _age=0;_a=_b=Vector3.zero;
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z);
        static Color SafeColor(Color c)=>Finite(c.r)&&Finite(c.g)&&Finite(c.b)?
            new Color(Mathf.Clamp01(c.r),Mathf.Clamp01(c.g),Mathf.Clamp01(c.b),1):Neutral;
        void OnDisable()=>Clear();
        void OnDestroy()=>ReleaseResources();
        /// <summary>Explicit cleanup for authoring tools as well as runtime destruction.</summary>
        public void ReleaseResources()
        {
            Clear();
            foreach(var ring in _rings)if(ring!=null&&ring.Node)Release(ring.Node.gameObject);
            if(_pieceNode)Release(_pieceNode.gameObject);
            Release(_quad);Release(_pieceMesh);Release(_ringMaterial);Release(_pieceMaterial);
            if(_ownsProfile)Release(_profile);
            _rings[0]=_rings[1]=null;_pieceNode=null;_pieceRenderer=null;
            _quad=null;_pieceMesh=null;_ringMaterial=null;_pieceMaterial=null;_profile=null;_ownsProfile=false;_initialized=false;
        }
        static void Release(Object value)
        {
            if(!value)return;
            if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);
        }
    }
}
