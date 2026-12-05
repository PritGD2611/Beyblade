using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class ArenaPresentation
    {
        sealed class IndexedVisual
        {
            public Transform Root;
            public Transform[] Parts;
            public Vector3[] Bases;
            public TopSpec Spec;
            public LineRenderer Marker;
            public ContactCue Cue;
            public TextMesh Number;
            public MeshRenderer NumberRenderer;
            public LineRenderer NumberLeader;
            public int LabelCandidate=-1;
            public GameObject Launcher;
            public bool Burst, Eliminated;
            public float BurstAge;
            public int Landing;
            public TopState State;
            public MeshRenderer[] Renderers;
        }

        IndexedVisual[] _indexed;
        int _requestedLocalSlot;
        float _indexedShake, _indexedShakeTime;
        Vector3 _indexedCameraCenter;
        float _indexedCameraHeight;
        bool _indexedCameraInitialized, _indexedWasFollowing;
        Rect _indexedLivePlayfield;
        bool _indexedLiveFitActive,_indexedPlayfieldDirty;
        readonly Rect[] _labelBodies=new Rect[8], _labelRects=new Rect[8];
        readonly bool[] _labelBodyVisible=new bool[8], _labelPlaced=new bool[8];
        static readonly Vector2[] LabelDirections={
            Vector2.up,Vector2.right,Vector2.left,Vector2.down,
            new Vector2(.7071f,.7071f),new Vector2(-.7071f,.7071f),
            new Vector2(.7071f,-.7071f),new Vector2(-.7071f,-.7071f)};
        public bool FollowLocal { get; private set; }
        bool IndexedPresentation => _indexed != null;
        public int VisualCount => IndexedPresentation ? _indexed.Length : _a && _b ? 2 : 0;

        /// <summary>Unobstructed live HUD rectangle in bottom-left physical
        /// screen pixels (including exclusion of the active GO strip).
        /// Empty/default clears. This does not change the camera viewport.</summary>
        public void SetIndexedLivePlayfield(Rect screenPixels)
        {
            if(!Finite(screenPixels.xMin)||!Finite(screenPixels.yMin)||
                !Finite(screenPixels.xMax)||!Finite(screenPixels.yMax)||
                screenPixels.width<=0||screenPixels.height<=0)screenPixels=default;
            if(_indexedLivePlayfield==screenPixels)return;
            _indexedLivePlayfield=screenPixels;
            _indexedPlayfieldDirty=true;
        }

        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);

        bool TryIndexedLivePlayfield(out Rect safe)
        {
            safe=default;
            if(!_camera||!IndexedPresentation||_cinematics.Phase!=ArenaCameraPhase.Battle||
                ResultInspectionActive||ResultViewportActive||TestbedViewportActive||
                _terminalLab||_hasReplayTime||_indexedLivePlayfield.width<=0)return false;
            Rect viewport=_camera.pixelRect;
            if(viewport.width<=0||viewport.height<=0||!Finite(_camera.aspect)||_camera.aspect<=0)return false;
            safe=Rect.MinMaxRect(Mathf.Max(viewport.xMin,_indexedLivePlayfield.xMin),
                Mathf.Max(viewport.yMin,_indexedLivePlayfield.yMin),
                Mathf.Min(viewport.xMax,_indexedLivePlayfield.xMax),
                Mathf.Min(viewport.yMax,_indexedLivePlayfield.yMax));
            if(_matchBanner&&_matchBanner.TryGetBattleReservedScreenBounds(out Rect go)&&
                go.xMin<safe.xMax&&go.xMax>safe.xMin)
                safe.yMax=Mathf.Min(safe.yMax,go.yMin-6f);
            // A degenerate intersection cannot provide a usable playfield.
            // Keep the existing finite fit rather than divide by zero or
            // zoom arbitrarily far; callers must provide a usable HUD gap.
            return safe.width>=Mathf.Max(64f,viewport.width*.10f)&&
                safe.height>=Mathf.Max(64f,viewport.height*.10f);
        }

        public void SetFollowLocal(bool enabled)
        {
            FollowLocal = enabled;
            _cinematics.SetFollowLocal(enabled);
            _indexedCameraInitialized = false;
        }

        public static Color CompetitorTint(int slot, int localSlot)
        {
            if (slot == localSlot) return new Color(.19f,.94f,1f);
            switch (slot)
            {
                case 0: return new Color(1f,.72f,.25f);
                case 1: return new Color(1f,.53f,.27f);
                case 2: return new Color(.81f,.64f,1f);
                case 3: return new Color(.45f,1f,.53f);
                case 4: return new Color(1f,.54f,.76f);
                case 5: return new Color(.69f,.81f,1f);
                case 6: return new Color(1f,.93f,.39f);
                default: return new Color(.42f,.95f,.82f);
            }
        }

        Color IndexedTint(int slot) => CompetitorTint(slot,_requestedLocalSlot);

        public void Build(StadiumDefinition stadium, TopPart[][] loadouts)
        {
            if (loadouts == null || loadouts.Length < 2 || loadouts.Length > 8)
                throw new ArgumentException("Expected two to eight loadouts.",nameof(loadouts));
            for (int i=0;i<loadouts.Length;i++)
                if (loadouts[i] == null || loadouts[i].Length != 3)
                    throw new ArgumentException("Each loadout must contain three parts.",nameof(loadouts));
            Build(stadium,loadouts[0],loadouts[1]);
            if (loadouts.Length == 2) return;
            _effects.ConfigureTopMotion(loadouts.Length);
            _indexed = new IndexedVisual[loadouts.Length];
            _indexed[0] = new IndexedVisual {Root=_a,Parts=_partsA,Bases=_basesA,Spec=_visualSpecA,Marker=_markerA,Cue=_cueA,Launcher=_launcherA};
            _indexed[1] = new IndexedVisual {Root=_b,Parts=_partsB,Bases=_basesB,Spec=_visualSpecB,Marker=_markerB,Cue=_cueB,Launcher=_launcherB};
            if (_teamMarkers) _teamMarkers.SetVisibility(false,false);
            if (_powerSurge) _powerSurge.Cancel();
            // Legacy tip particles have two-slot storage; indexed motion uses the pooled ribbons.
            if (_contactSparks) _contactSparks.Clear();
            float maxRadius=0;
            for(int i=0;i<loadouts.Length;i++)
            {
                if(i>=2)
                {
                    var p=loadouts[i];
                    var root=CreateTop(p,"Competitor "+(i+1),out var parts);
                    if(_topMaterials)_topMaterials.AddIndexedSlot(parts,i);
                    var bases=new Vector3[parts.Length];
                    for(int j=0;j<parts.Length;j++)bases[j]=parts[j].localPosition;
                    var spec=_catalog.Assemble(p[0],p[1],p[2],SpinDirection.Right);
                    var marker=CreateMarker("Slot "+(i+1)+" marker",spec.Radius);
                    GameObject launcher=null;
                    if(_catalog.Launcher){launcher=Instantiate(_catalog.Launcher,_stage);launcher.transform.localScale*=WorldScale;}
                    _indexed[i]=new IndexedVisual{Root=root,Parts=parts,Bases=bases,Spec=spec,Marker=marker,Cue=CreateCue("Slot "+(i+1)+" cue",marker),Launcher=launcher};
                }
                maxRadius=Mathf.Max(maxRadius,_indexed[i].Spec.Radius);
                // Cache once; bounds are read from the actual posed meshes
                // during live fitting, not allocated every rendered frame.
                _indexed[i].Renderers=_indexed[i].Root.GetComponentsInChildren<MeshRenderer>(true);
                var label=new GameObject("Competitor number",typeof(TextMesh));
                label.transform.SetParent(_stage,false);
                var mesh=label.GetComponent<TextMesh>();
                mesh.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial=mesh.font.material;
                mesh.text=(i+1).ToString();
                mesh.anchor=TextAnchor.MiddleCenter;
                mesh.alignment=TextAlignment.Center;
                mesh.fontSize=64;
                mesh.characterSize=.095f;
                _indexed[i].Number=mesh;
                _indexed[i].NumberRenderer=label.GetComponent<MeshRenderer>();
                var leader=new GameObject("Competitor label leader",typeof(LineRenderer)).GetComponent<LineRenderer>();
                leader.transform.SetParent(_stage,false);
                leader.sharedMaterial=_indexed[i].Marker.sharedMaterial;
                leader.useWorldSpace=true;leader.positionCount=2;leader.enabled=false;
                leader.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                leader.receiveShadows=false;
                _indexed[i].NumberLeader=leader;
            }
            float separation=Mathf.Min(_stadium.Radius*.63f,_stadium.Radius-maxRadius-.005f)*WorldScale;
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                float angle=Mathf.PI+2*Mathf.PI*i/_indexed.Length;
                var p=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*separation;
                v.Root.position=new Vector3(p.x,SurfaceHeight(p.magnitude)+.04f,p.y);
                if(v.Launcher)v.Launcher.transform.position=v.Root.position+Vector3.up*.45f;
                PoseMarker(v.Marker,p,v.Spec.Radius,i==_requestedLocalSlot);
                v.Marker.enabled=true;
            }
            RefreshIndexedIdentity();
            UpdateAspectViewport();
            TickIndexedCamera(0);
        }

        void ClearIndexedPresentation()
        {
            _indexed=null;
            _indexedCameraInitialized=false;
            _indexedWasFollowing=false;
            _indexedLivePlayfield=default;
            _indexedLiveFitActive=_indexedPlayfieldDirty=false;
            ResetVisualHitStop();
            _indexedShake=0;
            _indexedShakeTime=0;
        }

        void RefreshIndexedIdentity()
        {
            if(_topMaterials)_topMaterials.SetLocalSlot(_requestedLocalSlot);
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                SetMarkerColor(v.Marker,IndexedTint(i));
                v.Number.color=IndexedTint(i);
                // Slot number matches the roster; the local solid cyan ring and
                // YOU roster badge identify the player without a wide world label.
                v.Number.text=(i+1).ToString();
                v.LabelCandidate=-1;
                v.Marker.widthMultiplier=i==_requestedLocalSlot?.07f:.045f;
            }
        }

        Transform IndexedLocalRoot() => _requestedLocalSlot<_indexed.Length?_indexed[_requestedLocalSlot].Root:null;
        Vector3 IndexedImpactDirection(int a,int b)
        {
            return a>=0&&a<_indexed.Length&&b>=0&&b<_indexed.Length
                ?_indexed[b].Root.position-_indexed[a].Root.position:Vector3.forward;
        }

        public void SetSpinDirections(SpinDirection[] directions)
        {
            if(directions==null||directions.Length!=VisualCount)throw new ArgumentException("Direction count must match the arena.",nameof(directions));
            SetSpinDirections(directions[0],directions[1]);
            if(!IndexedPresentation)return;
            for(int i=0;i<_indexed.Length;i++)_indexed[i].Spec.Direction=directions[i];
        }

        static bool SameTerminalState(TopState a,TopState b)=>a.Burst==b.Burst&&a.Out==b.Out&&(a.Rpm>BattleTuning.StopRpm)==(b.Rpm>BattleTuning.StopRpm);

        void ObserveVisualHitStop(float impulse)
        {
            if(ReducedMotion||_presentationPaused||_terminalLab||_hasReplayTime||_cinematics.Phase!=ArenaCameraPhase.Battle||impulse<.035f)return;
            // Snapshot display only; authoritative stepping, network, audio and HUD keep updating.
            QueueVisualHitStop(Mathf.Lerp(.03f,.05f,Mathf.InverseLerp(.035f,.14f,impulse)));
        }

        void ObserveIndexedShake(float impulse)
        {
            if(impulse<.012f)return;
            if(_indexedShakeTime<=0)_indexedShakeTime=.18f;
            _indexedShake=Mathf.Max(_indexedShake,Mathf.InverseLerp(.012f,.14f,impulse));
        }

        public void Render(IReadOnlyList<TopState> states,IReadOnlyList<bool> eliminated=null)
        {
            if(states==null||states.Count!=VisualCount||(eliminated!=null&&eliminated.Count!=states.Count))
                throw new ArgumentException("Snapshot count must match the arena.");
            int survivors=0;
            for(int i=0;i<states.Count;i++)
                if((eliminated==null||!eliminated[i])&&!states[i].Burst&&!states[i].Out&&states[i].Rpm>BattleTuning.StopRpm)survivors++;
            bool eligible=_hasPose&&!ReducedMotion&&!_presentationPaused&&!_terminalLab&&!_hasReplayTime&&
                _cinematics.Phase==ArenaCameraPhase.Battle&&survivors>1;
            // Terminal/elimination transitions must never be delayed, including
            // disconnect flags that do not necessarily change a legacy pose.
            if(eligible&&IndexedPresentation)
                for(int i=0;i<_indexed.Length;i++)
                    if(_indexed[i].Eliminated!=((eliminated!=null&&eliminated[i])||states[i].Burst||states[i].Out||states[i].Rpm<=BattleTuning.StopRpm))
                    {eligible=false;break;}
            if(!eligible)ResetVisualHitStop();
            bool hold=eligible&&ShouldHoldVisualPose();
            if(!IndexedPresentation)
            {
                if(!hold||!SameTerminalState(states[0],_lastA)||!SameTerminalState(states[1],_lastB))Render(states[0],states[1]);
                return;
            }
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                var state=states[i];
                bool outOfMatch=(eliminated!=null&&eliminated[i])||state.Burst||state.Out||state.Rpm<=BattleTuning.StopRpm;
                if(hold&&v.Eliminated==outOfMatch&&SameTerminalState(v.State,state))continue;
                bool newlyEliminated=_hasPose&&!v.Eliminated&&outOfMatch;
                v.State=state;
                v.Eliminated=outOfMatch;
                if(v.Launcher)v.Launcher.SetActive(false);
                RenderTop(v.Root,v.Parts,v.Bases,state,i,ref v.Burst,ref v.BurstAge);
                if(newlyEliminated&&!state.Burst&&!_presentationPaused&&_cinematics.Phase==ArenaCameraPhase.Battle)
                    StartCue(v.Cue,v.Root.position,v.Spec.Radius,CueKind.Result);
                if(!outOfMatch)ObserveLanding(state,v.Root,v.Cue,v.Spec.Radius,ref v.Landing);
                v.Marker.enabled=!outOfMatch||ResultInspectionActive;
                if(v.Marker.enabled)PoseMarker(v.Marker,state.Position*WorldScale,v.Spec.Radius,i==_requestedLocalSlot);
                v.Number.gameObject.SetActive(!outOfMatch||ResultInspectionActive);
                if(outOfMatch&&!ResultInspectionActive)v.NumberLeader.enabled=false;
                _effects.RenderSpinMotion(i,v.Root.position,GroundPosition(state),v.Spec.Radius*WorldScale,state.Rotation,
                    state.Rpm*(v.Spec.Direction==SpinDirection.Left?-1f:1f),state.Stability,state.Velocity*WorldScale,state.Grounded,
                    IndexedTint(i),!outOfMatch&&!StaticTopPresentation,state.HitMomentum,v.Marker);
            }
            for(int i=0;i<_indexed.Length;i++)
                for(int j=i+1;j<_indexed.Length;j++)
                    ObserveSnapshotPair(i,j,states[i],states[j],_indexed[i].Spec.Radius,_indexed[j].Spec.Radius,
                        _indexed[i].Eliminated||_indexed[j].Eliminated);
            _lastA=states[0];_lastB=states[1];_hasPose=true;
            if(_topMaterials)_topMaterials.ObserveIndexed(states,_requestedLocalSlot,StaticTopPresentation);
            if(_surfaceVfx)
            {
                int first=-1,second=-1;
                for(int i=0;i<_indexed.Length;i++)
                    if(!_indexed[i].Eliminated)
                    {
                        if(first<0)first=i;
                        else{second=i;break;}
                    }
                _surfaceVfx.Observe(first>=0?_indexed[first].Root.position:Vector3.zero,
                    second>=0?_indexed[second].Root.position:Vector3.zero,first>=0,second>=0);
            }
            if(_launchIgnitionPending)
            {
                _launchIgnitionPending=false;
                for(int i=0;i<_indexed.Length;i++)
                {
                    var v=_indexed[i];
                    if(!v.Eliminated){StartCue(v.Cue,v.Root.position,v.Spec.Radius,CueKind.Launch);_effects.LaunchIgnition(v.Root.position,i,v.Spec.Radius*WorldScale);}
                }
            }
            var local=_requestedLocalSlot<_indexed.Length?_indexed[_requestedLocalSlot]:null;
            if(local!=null)_effects.RenderTrail(local.Root.position,local.State.Rotation,
                local.Eliminated||StaticTopPresentation?0:local.State.Rpm,_cosmetic);
        }

        void SetIndexedPhase(ArenaCameraPhase phase,int winner)
        {
            bool changed=phase!=_cinematics.Phase||phase==ArenaCameraPhase.Results&&winner!=_resultWinner;
            if(phase!=ArenaCameraPhase.Results)SetResultViewport(false);
            if(phase!=_cinematics.Phase)
            {
                ClearMatchCinematic();ClearImpactPresentation();
                for(int i=0;i<_indexed.Length;i++)_indexed[i].Cue.Line.enabled=false;
            }
            if(phase!=ArenaCameraPhase.Results&&ResultInspectionActive)SetIndexedInspection(false,-1);
            if(phase!=ArenaCameraPhase.Replay)ClearReplayTime();
            _cinematics.SetPhase(phase,winner);
            if(phase!=ArenaCameraPhase.Battle)SetIndexedLivePlayfield(default);
            _resultWinner=phase==ArenaCameraPhase.Results?winner:-2;
            if(changed)_indexedCameraInitialized=false;
            if(phase!=ArenaCameraPhase.Battle&&_effects)_effects.ClearSpinEffects();
            UpdateSurfaceMode();
            if(_atmosphere)_atmosphere.SetStatic(ReducedMotion||phase==ArenaCameraPhase.Results);
        }

        void LaunchIndexedEffects()
        {
            _launchIgnitionPending=true;
            if(_matchBanner)_matchBanner.SetPhase(ArenaCameraPhase.Battle,0,-1,FinishReason.None,ReducedMotion);
            var root=IndexedLocalRoot();
            if(root&&_cosmetic&&_cosmetic.Kind==CosmeticKind.Launch)_effects.LaunchPulse(root.position+Vector3.up*.05f,_cosmetic);
        }

        void PresentIndexedResult(int winner,FinishReason reason)
        {
            if(reason==FinishReason.None||_finishedPresentation||!_hasPose||winner< -1||winner>=_indexed.Length)return;
            SetIndexedPhase(ArenaCameraPhase.Results,winner);
            _finishedPresentation=true;
            if(winner>=0)
            {
                var v=_indexed[winner];
                StartCue(v.Cue,v.Root.position,v.Spec.Radius,CueKind.Result);
                _effects.VictoryCelebration(v.Root.position,winner,v.Spec.Radius*WorldScale);
            }
            // The existing two-player banner accepts only -1/0/1. Map the local outcome for its text.
            if(_matchBanner)_matchBanner.SetPhase(ArenaCameraPhase.Results,0,winner<0?-1:winner==_requestedLocalSlot?0:1,reason,ReducedMotion);
        }

        void SetIndexedInspection(bool enabled,int focusSlot)
        {
            if(enabled&&(!_hasPose||_cinematics.Phase!=ArenaCameraPhase.Results))return;
            if(enabled)SetResultViewport(false);
            ResultInspectionActive=enabled;
            ResultInspectionSlot=enabled&&focusSlot>=0&&focusSlot<_indexed.Length?focusSlot:-1;
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                v.Marker.enabled=enabled||!v.Eliminated;
                v.Number.gameObject.SetActive(enabled||!v.Eliminated);
            }
            _indexedCameraInitialized=false;
            if(enabled)
            {
                // Inspect the recorded terminal pose immediately, even when
                // presentation is paused. Never carry live impact shake into it.
                _indexedShake=0;
                _indexedShakeTime=0;
                TickIndexedCamera(0);
                LayoutIndexedLabels();
            }
        }

        void LateUpdateIndexed(float dt,bool aspectChanged)
        {
            if(_finishVfx)_finishVfx.Tick(dt);
            if(_matchBanner)_matchBanner.Tick(dt);
            if(_surfaceVfx)_surfaceVfx.Tick(dt);
            if(_impactVfx)_impactVfx.Tick(dt);
            if(!CameraShake&&_venue&&_venue.Post)_venue.Post.ClearImpact();
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                AdvanceCue(v.Cue,dt);
                if(v.Burst)
                {
                    v.BurstAge=ReducedMotion||ResultInspectionActive||_presentationPaused||_hasReplayTime?ArenaCinematicsBurst.Duration:Mathf.Min(ArenaCinematicsBurst.Duration,v.BurstAge+dt);
                    ArenaCinematicsBurst.Apply(v.Parts,v.Bases,v.BurstAge,ReducedMotion);
                }
            }
            if(!_presentationPaused||aspectChanged||ResultInspectionActive||_indexedPlayfieldDirty)
                TickIndexedCamera(_presentationPaused?0:dt);
            LayoutIndexedLabels();
        }

        // At most eight labels, sixteen candidates each; no per-frame allocations.
        // Use projected pixel bounds rather than a fixed world offset/size, which
        // caused giant overlapping numbers on close-up and clustered poses.
        void LayoutIndexedLabels()
        {
            if(!_camera)return;
            Rect viewport=_camera.pixelRect;
            if(viewport.width<=0||viewport.height<=0)return;
            float pixels=Mathf.Clamp(viewport.height*.034f,18f,34f);
            // Leave room for the 125% HUD's clock/status above and its
            // two-line telemetry + tactical/action dock below.
            Rect safe=Rect.MinMaxRect(viewport.xMin+viewport.width*.235f,viewport.yMin+viewport.height*.37f,
                viewport.xMin+viewport.width*.765f,viewport.yMin+viewport.height*.85f);
            if(TryIndexedLivePlayfield(out Rect live))
                safe=Rect.MinMaxRect(live.xMin+3,live.yMin+3,live.xMax-3,live.yMax-3);
            float unitPerPixel=2f*Mathf.Tan(_camera.fieldOfView*.5f*Mathf.Deg2Rad)/viewport.height;
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                var p=_camera.WorldToScreenPoint(v.Root.position);
                bool visible=p.z>_camera.nearClipPlane&&(!v.Eliminated||ResultInspectionActive);
                _labelBodyVisible[i]=visible;
                _labelPlaced[i]=false;
                float radius=(v.Spec.Radius*WorldScale*1.28f)/Mathf.Max(.001f,p.z*unitPerPixel)+3f;
                _labelBodies[i]=Rect.MinMaxRect(p.x-radius,p.y-radius,p.x+radius,p.y+radius);
                v.NumberRenderer.enabled=false;
                v.NumberLeader.enabled=false;
            }
            int local=Mathf.Clamp(_requestedLocalSlot,0,_indexed.Length-1);
            for(int order=0;order<_indexed.Length;order++)
            {
                int i=order==0?local:order<=local?order-1:order;
                if(!_labelBodyVisible[i])continue;
                if(ResultInspectionActive&&ResultInspectionSlot>=0&&ResultInspectionSlot!=i)continue;
                var v=_indexed[i];
                var body=_labelBodies[i];
                var meshBounds=v.NumberRenderer.localBounds;
                if(meshBounds.size.y<=.001f||meshBounds.size.x<=.001f)continue;
                float glyphHeight=meshBounds.size.y;
                float width=Mathf.Max(pixels*meshBounds.size.x/glyphHeight,pixels*.45f);
                Vector2 half=new Vector2(width*.5f+3f,pixels*.5f+3f);
                int chosen=-1;
                Rect candidate=default;
                // Retain the previous valid candidate to avoid label hopping.
                for(int attempt=-1;attempt<16;attempt++)
                {
                    int index=attempt<0?v.LabelCandidate:attempt;
                    if(index<0||(attempt>=0&&index==v.LabelCandidate))continue;
                    Vector2 d=LabelDirections[index%8];
                    float distance=body.width*.5f+Mathf.Max(half.x,half.y)+5f+(index>=8?pixels:0);
                    Vector2 center=body.center+d*distance;
                    candidate=new Rect(center-half,half*2f);
                    if(!safe.Contains(candidate.min)||!safe.Contains(candidate.max))continue;
                    bool collision=false;
                    for(int j=0;j<_indexed.Length;j++)
                        if((_labelBodyVisible[j]&&candidate.Overlaps(_labelBodies[j]))||
                           (_labelPlaced[j]&&candidate.Overlaps(_labelRects[j])))
                        {collision=true;break;}
                    if(!collision){chosen=index;break;}
                }
                v.LabelCandidate=chosen;
                if(chosen<0)continue; // roster and ring remain authoritative identity
                _labelPlaced[i]=true;_labelRects[i]=candidate;
                float depth=Mathf.Max(_camera.nearClipPlane+.05f,_camera.WorldToScreenPoint(v.Root.position).z-.35f);
                float scale=pixels*depth*unitPerPixel/glyphHeight;
                var rotation=_camera.transform.rotation;
                v.Number.transform.rotation=rotation;
                v.Number.transform.localScale=Vector3.one*scale;
                Vector2 c=candidate.center;
                v.Number.transform.position=_camera.ScreenToWorldPoint(new Vector3(c.x,c.y,depth))-rotation*(meshBounds.center*scale);
                v.NumberRenderer.enabled=true;
                Vector2 direction=(c-body.center).normalized;
                Vector2 start=body.center+direction*(body.width*.5f-2f);
                Vector2 end=c-direction*(Mathf.Max(half.x,half.y)-2f);
                v.NumberLeader.widthMultiplier=depth*unitPerPixel*1.4f;
                v.NumberLeader.SetPosition(0,_camera.ScreenToWorldPoint(new Vector3(start.x,start.y,depth)));
                v.NumberLeader.SetPosition(1,_camera.ScreenToWorldPoint(new Vector3(end.x,end.y,depth)));
                v.NumberLeader.enabled=true;
            }
        }

        void TickIndexedCamera(float dt)
        {
            if(!_camera)return;
            _indexedPlayfieldDirty=false;
            bool live=TryIndexedLivePlayfield(out Rect playfield);
            if(live!=_indexedLiveFitActive)
            {
                _indexedCameraInitialized=false;
                _indexedLiveFitActive=live;
            }
            if(live)
            {
                FitIndexedLiveCamera(playfield,dt);
                return;
            }
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            float top=0;
            bool any=false;
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                if(ResultInspectionActive&&ResultInspectionSlot>=0&&ResultInspectionSlot!=i)continue;
                if(v.Eliminated&&!ResultInspectionActive&&_resultWinner!=i)continue;
                var p=v.Root.position;
                float margin=v.Spec.Radius*WorldScale+.65f;
                min=Vector2.Min(min,new Vector2(p.x-margin,p.z-margin));
                max=Vector2.Max(max,new Vector2(p.x+margin,p.z+margin));
                top=Mathf.Max(top,p.y+1f);
                any=true;
            }
            float radius=_stadium.Radius*WorldScale;
            bool fixedFrame=!ResultInspectionActive&&_cinematics.Phase!=ArenaCameraPhase.Results&&(!DynamicCamera||ReducedMotion);
            if(!any||fixedFrame)
            {
                min=new Vector2(-radius,-radius);max=new Vector2(radius,radius);
                if(fixedFrame)top=SurfaceHeight(radius)+Mathf.Max(0,_stadium.WallHeight)*WorldScale+1.5f;
            }
            if(ResultInspectionActive&&ResultInspectionSlot<0)
            {
                // All-slot inspection includes arena context, even for a
                // tight terminal cluster. Union rather than replace the
                // bounds: an actual ring-out root can lie beyond the rim.
                min=Vector2.Min(min,new Vector2(-radius,-radius));
                max=Vector2.Max(max,new Vector2(radius,radius));
                top=Mathf.Max(top,SurfaceHeight(radius)+Mathf.Max(0,_stadium.WallHeight)*WorldScale);
            }
            Vector2 center=(min+max)*.5f;
            bool following=FollowLocal&&DynamicCamera&&!ReducedMotion&&!ResultInspectionActive&&_cinematics.Phase!=ArenaCameraPhase.Results&&_requestedLocalSlot<_indexed.Length&&!_indexed[_requestedLocalSlot].Eliminated;
            if(following)
            {
                var p=_indexed[_requestedLocalSlot].Root.position;
                // Bias toward local without forcing the full group to the
                // edge of the viewport or dramatically zooming out.
                center=Vector2.Lerp(center,new Vector2(p.x,p.z),.40f);
            }
            if(_indexedWasFollowing&&!following)_indexedCameraInitialized=false;
            _indexedWasFollowing=following;
            float t=ReducedMotion||!_indexedCameraInitialized||_cinematics.Phase==ArenaCameraPhase.Replay?1:1-Mathf.Exp(-dt*8f);
            _indexedCameraCenter=Vector3.Lerp(_indexedCameraCenter,new Vector3(center.x,0,center.y),t);
            float extentX=Mathf.Max(Mathf.Abs(min.x-_indexedCameraCenter.x),Mathf.Abs(max.x-_indexedCameraCenter.x));
            float extentZ=Mathf.Max(Mathf.Abs(min.y-_indexedCameraCenter.z),Mathf.Abs(max.y-_indexedCameraCenter.z));
            float aspect=Mathf.Max(.3f,_camera.aspect);
            float fov=ArenaAspect.VerticalFov(43f,aspect);
            float tan=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
            // Reserve the left/right roster columns and bottom controls; fit the live geometry conservatively.
            float fit=Mathf.Max(extentX/(tan*aspect*.57f),extentZ/(tan*.60f));
            float desired=top+Mathf.Max(radius*1.65f,fit)+.35f;
            _indexedCameraHeight=!_indexedCameraInitialized||desired>_indexedCameraHeight?desired:Mathf.Lerp(_indexedCameraHeight,desired,t);
            _indexedCameraInitialized=true;
            _indexedShakeTime=Mathf.Max(0,_indexedShakeTime-dt);
            float punch=CameraShake&&!ReducedMotion?_indexedShake*_indexedShakeTime/.18f:0;
            if(_indexedShakeTime<=0)_indexedShake=0;
            _camera.fieldOfView=fov;
            _camera.transform.position=_indexedCameraCenter+new Vector3(Mathf.Sin(_indexedShakeTime*91f)*punch*.10f,_indexedCameraHeight,Mathf.Cos(_indexedShakeTime*81f)*punch*.10f);
            _camera.transform.rotation=Quaternion.Euler(90,0,0);
        }

        // Camera looks straight down; screen x/y correspond to world x/z.
        // For an asymmetric screen interval [lo,hi], all box corners at
        // heights bottom..top satisfy lo <= (world-camera)/(H-y) <= hi.
        // Solve the feasible camera-center interval analytically, including
        // both depth extremes (important when the HUD gap is off-center).
        static float RequiredLiveHeight(float min,float max,float bottom,float top,float lo,float hi)
        {
            float upperHeight=hi>=0?top:bottom;
            float lowerHeight=lo>=0?bottom:top;
            return (max-min+hi*upperHeight-lo*lowerHeight)/(hi-lo);
        }

        static float ClampLiveCenter(float desired,float min,float max,float bottom,float top,float lo,float hi,float height)
        {
            float lower=max-hi*(height-(hi>=0?top:bottom));
            float upper=min-lo*(height-(lo>=0?bottom:top));
            return lower<=upper?Mathf.Clamp(desired,lower,upper):(lower+upper)*.5f;
        }

        void FitIndexedLiveCamera(Rect playfield,float dt)
        {
            float radius=_stadium.Radius*WorldScale;
            Vector3 min=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
            Vector3 max=new Vector3(float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity);
            for(int i=0;i<_indexed.Length;i++)
            {
                var v=_indexed[i];
                if(!v.Root||!v.Root.gameObject.activeInHierarchy)continue;
                // Include stopped/ring-out roots as long as their actual
                // render envelope remains present. Keep ring/cue margin.
                Vector3 p=v.Root.position;
                float margin=v.Spec.Radius*WorldScale+.65f;
                min=Vector3.Min(min,p-new Vector3(margin,.15f,margin));
                max=Vector3.Max(max,p+new Vector3(margin,1f,margin));
                foreach(var renderer in v.Renderers)
                {
                    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    Bounds b=renderer.bounds;
                    min=Vector3.Min(min,b.min);
                    max=Vector3.Max(max,b.max);
                }
            }
            bool fixedFrame=!DynamicCamera||ReducedMotion;
            if(fixedFrame||!Finite(min.x))
            {
                float rim=SurfaceHeight(radius)+Mathf.Max(0,_stadium.WallHeight)*WorldScale;
                // Fixed framing has a stable baseline for ordinary motion;
                // only a genuine envelope outside it expands the frame.
                min=Vector3.Min(min,new Vector3(-radius,SurfaceHeight(0)-.15f,-radius));
                max=Vector3.Max(max,new Vector3(radius,rim+1.5f,radius));
            }
            // Leave physical breathing room for the ring and label placement.
            // Keep a usable center even in the smallest valid HUD intersection.
            float pad=Mathf.Min(20f,Mathf.Min(playfield.width,playfield.height)*.10f);
            Rect safe=Rect.MinMaxRect(playfield.xMin+pad,playfield.yMin+pad,playfield.xMax-pad,playfield.yMax-pad);
            Rect viewport=_camera.pixelRect;
            float aspect=_camera.aspect;
            float fov=ArenaAspect.VerticalFov(43f,aspect);
            float tan=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
            float left=(2*(safe.xMin-viewport.xMin)/viewport.width-1)*tan*aspect;
            float right=(2*(safe.xMax-viewport.xMin)/viewport.width-1)*tan*aspect;
            float bottom=(2*(safe.yMin-viewport.yMin)/viewport.height-1)*tan;
            float top=(2*(safe.yMax-viewport.yMin)/viewport.height-1)*tan;
            Vector2 center=new Vector2((min.x+max.x)*.5f,(min.z+max.z)*.5f);
            bool following=FollowLocal&&DynamicCamera&&!ReducedMotion&&
                _requestedLocalSlot>=0&&_requestedLocalSlot<_indexed.Length&&!_indexed[_requestedLocalSlot].Eliminated;
            if(following)
            {
                var p=_indexed[_requestedLocalSlot].Root.position;
                center=Vector2.Lerp(center,new Vector2(p.x,p.z),.40f);
            }
            if(_indexedWasFollowing&&!following)_indexedCameraInitialized=false;
            _indexedWasFollowing=following;
            float t=ReducedMotion||!_indexedCameraInitialized?1:1-Mathf.Exp(-dt*8f);
            // Smooth the group center, then clamp the actual offset camera to
            // the feasible interval every frame. No smoothing lag can crop a
            // root when the group expands or the HUD rectangle changes.
            _indexedCameraCenter=Vector3.Lerp(_indexedCameraCenter,new Vector3(center.x,0,center.y),t);
            float required=Mathf.Max(RequiredLiveHeight(min.x,max.x,min.y,max.y,left,right),
                RequiredLiveHeight(min.z,max.z,min.y,max.y,bottom,top));
            float desired=Mathf.Max(max.y+radius*1.65f,required)+.35f;
            _indexedCameraHeight=!_indexedCameraInitialized||desired>_indexedCameraHeight?desired:Mathf.Lerp(_indexedCameraHeight,desired,t);
            _indexedCameraInitialized=true;
            _indexedShakeTime=Mathf.Max(0,_indexedShakeTime-dt);
            float punch=CameraShake&&!ReducedMotion?_indexedShake*_indexedShakeTime/.18f:0;
            if(_indexedShakeTime<=0)_indexedShake=0;
            float depth=_indexedCameraHeight-(min.y+max.y)*.5f;
            float x=_indexedCameraCenter.x-(left+right)*.5f*depth+Mathf.Sin(_indexedShakeTime*91f)*punch*.10f;
            float z=_indexedCameraCenter.z-(bottom+top)*.5f*depth+Mathf.Cos(_indexedShakeTime*81f)*punch*.10f;
            x=ClampLiveCenter(x,min.x,max.x,min.y,max.y,left,right,_indexedCameraHeight);
            z=ClampLiveCenter(z,min.z,max.z,min.y,max.y,bottom,top,_indexedCameraHeight);
            _camera.fieldOfView=fov;
            _camera.transform.position=new Vector3(x,_indexedCameraHeight,z);
            _camera.transform.rotation=Quaternion.Euler(90,0,0);
        }
    }
}
