using System.Collections.Generic;
using UnityEngine;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    /// <summary>Presentation only; authoritative collision and position data is supplied by the match.</summary>
    public sealed partial class ArenaPresentation : MonoBehaviour
    {
        const float WorldScale = 10f;
        readonly List<Material> _materials = new();
        readonly List<Mesh> _meshes = new();
        Transform _stage, _a, _b;
        Transform[] _partsA, _partsB;
        Vector3[] _basesA,_basesB;
        GameObject _launcherA,_launcherB;
        CombatCatalog _catalog;
        StadiumSpec _stadium;
        float _visualBank;
        bool _authoredBowl;
        static readonly float[] ProfileR={0,.12f,.39f,.62f,.82f,.92f,.96f,1};
        static readonly float[] ProfileH={0,0,.075f,.28f,.61f,1,1,1};
        Camera _camera;
        bool _burstA, _burstB;
        ArenaEffects _effects;
        ArenaAtmosphere _atmosphere;
        ArenaVenue _venue;
        ArenaSurfaceVfx _surfaceVfx;
        TopMaterialVfx _topMaterials;
        TopContactSparks _contactSparks;
        TopTeamMarkers _teamMarkers;
        ImpactVfxController _impactVfx;
        ImpactParticles _impactParticles;
        ContactVfxController _contactVfx;
        BattleSimulation _contactSimulation;
        readonly bool[,] _snapshotContacts=new bool[8,8];
        SpecialMoveCinematic _powerSurge;
        FinishPresentationVfx _finishVfx;
        MatchCinematicBanner _matchBanner;
        bool _finishedPresentation;
        CosmeticDefinition _cosmetic;
        public bool CameraShake=true;
        readonly ArenaCinematics _cinematics = new();
        public bool ReducedMotion { get; private set; }
        public bool DynamicCamera { get; private set; }=true;
        /// <summary>Session-local presentation preference. Never changes simulation or saved settings.</summary>
        public void SetDynamicCamera(bool enabled)
        {
            DynamicCamera=enabled;_cinematics.SetMode(enabled);
        }
        float _burstAgeA,_burstAgeB;
        float _replayTime;
        bool _hasReplayTime,_replayPaused;
        int _localSlot;
        float _spinSignA=1f,_spinSignB=1f;
        LineRenderer _markerA,_markerB;
        TopSpec _visualSpecA,_visualSpecB;
        enum CueKind { Launch, Landing, Result }
        sealed class ContactCue
        {
            public LineRenderer Line;
            public Vector2 Center;
            public float Radius,Age,Duration;
            public CueKind Kind;
        }
        ContactCue _cueA,_cueB;
        int _landingA,_landingB;
        int _resultWinner=-2;
        bool _launchCuePending;
        Renderer[] _renderersA,_renderersB;
        TopState _lastA,_lastB;
        bool _hasPose;
        float _pendingVisualHitStop, _visualHitStopUntil;
        int _visualHitStopStartFrame=-1;
        bool _presentationPaused;
        bool _terminalLab;
        bool _launchIgnitionPending;
        bool _launchIgnited;
        public bool ResultInspectionActive { get; private set; }
        public int ResultInspectionSlot { get; private set; }=-1;
        public bool ResultViewportActive { get; private set; }
        Rect _savedResultRect;
        Rect _savedTestbedRect;
        Rect _unlockedViewport;
        bool _lockedViewport;
        Camera _letterboxClear;
        float _lastViewportAspect;
        public bool TestbedViewportActive { get; private set; }

        // Only the ordinary arena view is locked. Result and testbed panes
        // deliberately use their own available area, including on wide displays.
        void RestoreAspectViewport()
        {
            if (_lockedViewport && _camera)
            {
                _camera.rect = _unlockedViewport;
                _camera.ResetAspect();
            }
            _lockedViewport = false;
            if (_letterboxClear) _letterboxClear.enabled = false;
        }

        void EnableViewportClear()
        {
            if (!_letterboxClear)
            {
                var node = new GameObject("Arena aspect bars", typeof(Camera));
                node.transform.SetParent(transform, false);
                _letterboxClear = node.GetComponent<Camera>();
                _letterboxClear.clearFlags = CameraClearFlags.SolidColor;
                _letterboxClear.backgroundColor = Color.black;
                _letterboxClear.cullingMask = 0;
                _letterboxClear.allowHDR = false;
                _letterboxClear.allowMSAA = false;
            }
            _letterboxClear.depth = _camera.depth - 1;
            _letterboxClear.targetDisplay = _camera.targetDisplay;
            _letterboxClear.enabled = true;
        }

        bool UpdateAspectViewport()
        {
            if (!_camera) return false;
            var manager = DisplaySettingsManager.Instance;
            bool managed = manager != null && !_camera.targetTexture;
            bool requested = managed && manager.Chosen.LockAspect &&
                !ResultViewportActive && !TestbedViewportActive;
            if (requested)
            {
                if (!_lockedViewport) { _unlockedViewport = _camera.rect; _lockedViewport = true; }
                var fitted = ArenaAspect.LockedViewport(_unlockedViewport,
                    Mathf.Max(1, Screen.width) / (float)Mathf.Max(1, Screen.height));
                if (_camera.rect != fitted) _camera.rect = fitted;
                if (fitted != _unlockedViewport) EnableViewportClear();
                else if (_letterboxClear) _letterboxClear.enabled = false;
            }
            else if (_lockedViewport || !TestbedViewportActive) RestoreAspectViewport();
            if (TestbedViewportActive)
            {
                int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
                Rect anchors = DisplayOptions.SafeAreaAnchors(Screen.safeArea, width, height);
                Rect pixels = new Rect(anchors.x * width, anchors.y * height,
                    anchors.width * width, anchors.height * height);
                Rect safe = DisplayOptions.CentralSafeArea(pixels, 2f);
                ArenaAspect.TestbedLayout(safe, width, height, out Rect fitted, out _);
                if (_camera.rect != fitted) _camera.rect = fitted;
                // Every split leaves part of the backbuffer outside the arena
                // camera's clear. The translucent controls also need a fresh
                // background on ordinary .62 layouts, not only in the gutters.
                if (managed) EnableViewportClear();
                else if (_letterboxClear) _letterboxClear.enabled = false;
            }
            // The physical render viewport matters, not the full monitor aspect.
            // Preserve explicitly supplied test/offscreen camera aspects.
            if (managed)
            {
                Rect pixels = _camera.pixelRect;
                if (pixels.width > 0 && pixels.height > 0)
                {
                    float actual = pixels.width / pixels.height;
                    if (Mathf.Abs(_camera.aspect - actual) > .0001f) _camera.aspect = actual;
                }
            }
            float aspect = _camera.aspect;
            bool changed = Mathf.Abs(_lastViewportAspect - aspect) > .0001f;
            _lastViewportAspect = aspect;
            return changed;
        }

        /// <summary>Isolated debug composition; the live result viewport is never reused.</summary>
        public void SetTestbedViewport(bool enabled)
        {
            if(enabled&&(!_camera||!_stage||!_stage.gameObject.activeInHierarchy||ResultViewportActive))return;
            if(TestbedViewportActive==enabled)return;
            if(enabled){RestoreAspectViewport();_savedTestbedRect=_camera.rect;}
            else if(_camera)_camera.rect=_savedTestbedRect;
            TestbedViewportActive=enabled;
            UpdateAspectViewport();
        }

        /// <summary>Temporarily restrict the real arena camera to the left result pane. No simulation or input changes.</summary>
        public void SetResultViewport(bool enabled)
        {
            if(enabled&&(!_camera||!_stage||!_stage.gameObject.activeInHierarchy||ResultInspectionActive||TestbedViewportActive||
                _cinematics.Phase!=ArenaCameraPhase.Results))return;
            if(ResultViewportActive==enabled)return;
            if(enabled)
            {
                RestoreAspectViewport();
                _savedResultRect=_camera.rect;
                _camera.rect=new Rect(0,0,.43f,1);
            }
            else if(_camera)_camera.rect=_savedResultRect;
            ResultViewportActive=enabled;
            _cinematics.SetResultShowcase(enabled);
            UpdateAspectViewport();
        }

        public void Initialize(CombatCatalog catalog)
        {
            _catalog=catalog;
            _effects=gameObject.AddComponent<ArenaEffects>();_effects.Initialize(catalog);
            _effects.SetReducedMotion(ReducedMotion);
            _camera = Camera.main;
            if (!_camera)
            {
                var obj = new GameObject("Arena Camera", typeof(Camera), typeof(AudioListener));
                obj.tag = "MainCamera"; _camera = obj.GetComponent<Camera>();
            }
            _camera.transform.position = new Vector3(0, 9, -8);
            _camera.transform.LookAt(Vector3.zero);
            _camera.fieldOfView = 43;
            _camera.backgroundColor = new Color(.025f,.037f,.06f);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            // No global ambient or unparented light changes: venue illumination
            // belongs to the current stage and excludes the preview layer.
        }

        public void Build(StadiumDefinition stadium, TopPart[] a, TopPart[] b)
        {
            BindContactSimulation(null);
            ClearIndexedPresentation();
            _localSlot=_requestedLocalSlot==1?1:0;
            if(_effects)_effects.SetLocalSlot(_localSlot);
            SetTestbedViewport(false);
            SetResultViewport(false);
            SetResultInspection(false);
            if (_stage) { _stage.gameObject.SetActive(false); Destroy(_stage.gameObject); }
            _effects.Clear();
            _effects.ConfigureTopMotion(2);
            ReleaseResources();
            _stadium = stadium.Spec;
            _spinSignA=_spinSignB=1f;
            _authoredBowl=stadium.Model!=null;
            _visualBank=stadium.Id=="attack"?.065f:stadium.Id=="bank"?.055f:.040f;
            _stage = new GameObject("Arena Presentation").transform;
            _stage.SetParent(transform,false);
            _surfaceVfx = _stage.gameObject.AddComponent<ArenaSurfaceVfx>();
            _surfaceVfx.Initialize(stadium.Id,_stadium.Radius*WorldScale);
            _impactVfx=_stage.gameObject.AddComponent<ImpactVfxController>();
            _impactVfx.Initialize();
            _impactVfx.SetReducedMotion(ReducedMotion);
            _impactParticles=_stage.gameObject.AddComponent<ImpactParticles>();
            _impactParticles.Initialize();
            _impactParticles.SetSurfaceSampler(SurfaceHeight,_stadium.Radius*WorldScale);
            _impactParticles.SetCamera(_camera);
            _impactParticles.SetReducedMotion(ReducedMotion);
            _contactVfx=_stage.gameObject.AddComponent<ContactVfxController>();
            _contactVfx.Initialize();_contactVfx.SetCamera(_camera);_contactVfx.SetReducedMotion(ReducedMotion);
            if(_catalog.ArenaEnvironment) {var env=Instantiate(_catalog.ArenaEnvironment,_stage);env.transform.localScale*=WorldScale;_surfaceVfx.Apply(env,false);}
            if(_catalog.ArenaPodium) {var podium=Instantiate(_catalog.ArenaPodium,_stage);podium.transform.localScale*=WorldScale;_surfaceVfx.Apply(podium,false);}
            BuildDressing(stadium.Id);
            var dressingRoot=_stage.Find("Arena dressing");if(dressingRoot)_surfaceVfx.Apply(dressingRoot.gameObject,false);
            var venueRoot=new GameObject("Arena Venue");
            venueRoot.transform.SetParent(_stage,false);
            _venue = venueRoot.AddComponent<ArenaVenue>();
            _venue.Initialize(_camera,_stadium.Radius*WorldScale,_catalog.ArenaEnvironment!=null,_surfaceVfx);
            var atmosphereRoot = new GameObject("Arena Atmosphere");
            atmosphereRoot.transform.SetParent(_stage,false);
            _atmosphere = atmosphereRoot.AddComponent<ArenaAtmosphere>();
            _atmosphere.Initialize(_stadium.Radius*WorldScale,ReducedMotion);
            if (stadium.Model) {var bowl=Instantiate(stadium.Model,_stage);bowl.transform.localScale*=WorldScale;_surfaceVfx.Apply(bowl,true);}
            else {BuildDebugBowl();var fallback=_stage.Find("Unassigned stadium art");if(fallback)_surfaceVfx.Apply(fallback.gameObject,true,true);}
            _a = CreateTop(a,"Player",out _partsA); _b = CreateTop(b,"Opponent",out _partsB);
            _topMaterials=_stage.gameObject.AddComponent<TopMaterialVfx>();
            _topMaterials.Initialize(_partsA,_partsB);
            _topMaterials.SetLocalSlot(_localSlot);
            _contactSparks=_stage.gameObject.AddComponent<TopContactSparks>();
            _contactSparks.Initialize();
            _contactSparks.SetReducedMotion(ReducedMotion);
            _renderersA=_a.GetComponentsInChildren<Renderer>(true);
            _renderersB=_b.GetComponentsInChildren<Renderer>(true);
            _hasPose=false;
            _visualSpecA=_catalog.Assemble(a[0],a[1],a[2],SpinDirection.Right);
            _visualSpecB=_catalog.Assemble(b[0],b[1],b[2],SpinDirection.Right);
            _powerSurge=_stage.gameObject.AddComponent<SpecialMoveCinematic>();
            _powerSurge.Initialize(_a,_b,_visualSpecA.Radius*WorldScale,_visualSpecB.Radius*WorldScale,a[0].Id,b[0].Id);
            _finishVfx=_stage.gameObject.AddComponent<FinishPresentationVfx>();_finishVfx.Initialize();
            _matchBanner=_stage.gameObject.AddComponent<MatchCinematicBanner>();_matchBanner.Initialize();
            _finishedPresentation=false;
            _teamMarkers=_stage.gameObject.AddComponent<TopTeamMarkers>();
            _teamMarkers.Initialize(_camera,_a,_b,_visualSpecA.Radius*WorldScale,_visualSpecB.Radius*WorldScale);
            _teamMarkers.SetLocalSlot(_localSlot);
            _teamMarkers.SetVisibility(true,true);
            _markerA=CreateMarker("Slot A marker",_visualSpecA.Radius);
            _markerB=CreateMarker("Slot B marker",_visualSpecB.Radius);
            _cueA=CreateCue("Slot A contact cue",_markerA);
            _cueB=CreateCue("Slot B contact cue",_markerB);
            UpdateMarkerColors();
            _basesA=new Vector3[_partsA.Length];_basesB=new Vector3[_partsB.Length];
            for(int i=0;i<_partsA.Length;i++)_basesA[i]=_partsA[i].localPosition;
            for(int i=0;i<_partsB.Length;i++)_basesB[i]=_partsB[i].localPosition;
            _burstA=_burstB=false;
            _burstAgeA=_burstAgeB=0;
            _hasReplayTime=false;
            _replayPaused=false;
            _landingA=_landingB=0;
            _resultWinner=-2;
            _launchCuePending=false;
            _launchIgnitionPending=false;
            _launchIgnited=false;
            _presentationPaused=false;
            _terminalLab=false;
            _a.position=new Vector3(-_stadium.Radius * WorldScale * .55f,.04f,0);
            _b.position=new Vector3(_stadium.Radius * WorldScale * .55f,.04f,0);
            _a.position+=Vector3.up*SurfaceHeight(Mathf.Abs(_a.position.x));
            _b.position+=Vector3.up*SurfaceHeight(Mathf.Abs(_b.position.x));
            // Identify both slots before launch as well as during the battle.
            PoseMarker(_markerA,new Vector2(_a.position.x,_a.position.z),_visualSpecA.Radius,_localSlot==0);
            PoseMarker(_markerB,new Vector2(_b.position.x,_b.position.z),_visualSpecB.Radius,_localSlot==1);
            _markerA.enabled=_markerB.enabled=true;
            if(_catalog.Launcher)
            {
                _launcherA=Instantiate(_catalog.Launcher,_stage);_launcherB=Instantiate(_catalog.Launcher,_stage);
                _launcherA.transform.localScale*=WorldScale;
                _launcherB.transform.localScale*=WorldScale;
                _launcherA.transform.position=_a.position+Vector3.up*.45f;
                _launcherB.transform.position=_b.position+Vector3.up*.45f;
                _launcherB.transform.rotation=Quaternion.Euler(0,180,0)*_launcherB.transform.rotation;
            }
            _cinematics.Reset(stadium.Spec.Radius*WorldScale);
            _cinematics.SetMode(DynamicCamera);
            _cinematics.ObserveMotion(0,0,_visualSpecA.Radius*WorldScale,_visualSpecB.Radius*WorldScale);
            _surfaceVfx.SetStatic(ReducedMotion);
            _surfaceVfx.Observe(_a.position,_b.position,true,true);
            _surfaceVfx.Tick(0);
            UpdateAspectViewport();
            _cinematics.Tick(_camera,_a.position,_b.position,_localSlot,ReducedMotion,CameraShake,0);
            UpdateTopPresentationMode();
            if(_teamMarkers)_teamMarkers.Tick(0,true);
        }
        void BuildDressing(string stadiumId)
        {
            // The authored arena platform ends at radius 1.49m and its top is Y=-.19m.
            // Keep decoration clear of all three bowls, the podium and the existing perimeter pylons.
            if(!_catalog.ArenaEnvironment)return;
            var dressing=new GameObject("Arena dressing").transform;
            dressing.SetParent(_stage,false);
            dressing.localScale=Vector3.one*WorldScale;
            PlaceDressing(_catalog.ArenaFloorAccents,dressing,new Vector3(0,-.185f,0),0);
            PlaceDressing(stadiumId=="attack"?_catalog.RiftPylon:stadiumId=="bank"?_catalog.VortexFin:_catalog.CircuitRail,dressing,new Vector3(0,-.185f,0),0);
            // Rear and side placements leave the camera-facing center unobstructed.
            foreach(float angle in new[]{-75f,-35f,35f,75f})
                PlaceRadial(_catalog.ArenaLightTower,dressing,1.16f,angle);
            foreach(float angle in new[]{-17f,17f})
                PlaceRadial(_catalog.ArenaBannerPanel,dressing,1.12f,angle);
            foreach(float angle in new[]{-110f,110f})
                PlaceRadial(_catalog.ArenaConsole,dressing,.90f,angle);
            for(int i=0;i<8;i++)
                PlaceRadial(_catalog.ArenaRimBeacon,dressing,.78f,i*45f+22.5f);
        }
        static void PlaceRadial(GameObject model,Transform parent,float radius,float angle)
        {
            float rad=angle*Mathf.Deg2Rad;
            PlaceDressing(model,parent,new Vector3(Mathf.Sin(rad)*radius,-.19f,Mathf.Cos(rad)*radius),angle+180);
        }
        static void PlaceDressing(GameObject model,Transform parent,Vector3 position,float yaw)
        {
            if(!model)return;
            var instance=Instantiate(model,parent,false);
            instance.transform.localPosition=position;
            instance.transform.localRotation=Quaternion.Euler(0,yaw,0)*instance.transform.localRotation;
        }
        /// <summary>Choose a presentation phase; winner is the authoritative slot, or -1 for a draw.</summary>
        public void SetCameraPhase(ArenaCameraPhase phase,int winner=-1)
        {
            if(phase!=ArenaCameraPhase.Battle)BindContactSimulation(null);
            if(IndexedPresentation){SetIndexedPhase(phase,winner);return;}
            if(phase!=ArenaCameraPhase.Results)SetResultViewport(false);
            if(phase!=_cinematics.Phase)
            {
                ClearMatchCinematic();
                if(_matchBanner&&phase==ArenaCameraPhase.Launch&&!_presentationPaused)
                    _matchBanner.SetPhase(phase,_localSlot,-1,FinishReason.None,ReducedMotion);
            }
            if(phase!=ArenaCameraPhase.Battle&&_powerSurge)_powerSurge.Cancel();
            if(phase!=_cinematics.Phase)ClearImpactPresentation();
            if(phase!=ArenaCameraPhase.Battle) ResetCinematicVolume();
            if(phase!=ArenaCameraPhase.Results)SetResultInspection(false);
            if(phase!=ArenaCameraPhase.Replay) ClearReplayTime();
            if(phase==ArenaCameraPhase.Results && _stage && _stage.gameObject.activeInHierarchy)
            {
                int validWinner=winner==0||winner==1?winner:-1;
                if(_resultWinner!=validWinner)
                {
                    _resultWinner=validWinner;
                    ClearCues();
                    _launchIgnitionPending=false;
                    _effects.RenderSpinEffects(0,Vector3.zero,0,0,0,0,Color.white,false);
                    _effects.RenderSpinEffects(1,Vector3.zero,0,0,0,0,Color.white,false);
                    _effects.RenderTrail(Vector3.zero,0,0,_cosmetic);
                    if(validWinner>=0&&!_presentationPaused)
                    {
                        var root=validWinner==0?_a:_b;
                        var spec=validWinner==0?_visualSpecA:_visualSpecB;
                        if(root)_effects.VictoryCelebration(root.position,validWinner,spec.Radius*WorldScale);
                    }
                    if(validWinner!=1)StartCue(_cueA,_a.position,_visualSpecA.Radius,CueKind.Result);
                    if(validWinner!=0)StartCue(_cueB,_b.position,_visualSpecB.Radius,CueKind.Result);
                }
            }
            else if(phase==ArenaCameraPhase.Replay)
            {
                ClearCues();
                if(_cinematics.Phase!=ArenaCameraPhase.Replay)
                {
                    if(_effects)_effects.Clear();
                    _launchIgnitionPending=false;
                }
                _resultWinner=-2;
            }
            else _resultWinner=-2;
            _cinematics.SetPhase(phase,winner);
            UpdateSurfaceMode();
            UpdateTopPresentationMode();
            if(_atmosphere)_atmosphere.SetStatic(ReducedMotion||_presentationPaused||_terminalLab||phase==ArenaCameraPhase.Replay||phase==ArenaCameraPhase.Results);
        }
        /// <summary>Present a real, completed authoritative result once per arena build.</summary>
        public void PresentMatchResult(int winner,FinishReason reason)
        {
            if(IndexedPresentation){PresentIndexedResult(winner,reason);return;}
            if(reason==FinishReason.None||!_stage||!_stage.gameObject.activeInHierarchy||_presentationPaused||
                _hasReplayTime||_cinematics.Phase==ArenaCameraPhase.Replay||_finishedPresentation||!_hasPose)return;
            if(winner!=0&&winner!=1&&winner!=-1)return;
            SetCameraPhase(ArenaCameraPhase.Results,winner);
            _finishedPresentation=true;
            Color tint=_effects.TintForSlot(winner>=0?winner:_localSlot);
            if(_finishVfx)_finishVfx.Begin(_a.position,_b.position,winner,reason,tint,ReducedMotion);
            if(_matchBanner)_matchBanner.SetPhase(ArenaCameraPhase.Results,_localSlot,winner,reason,ReducedMotion);
        }
        /// <summary>Show the actual pre-launch introduction without changing the launch timing.</summary>
        public void PresentMatchIntro()
        {
            if(_matchBanner&&_stage&&_stage.gameObject.activeInHierarchy&&_cinematics.Phase==ArenaCameraPhase.Intro)
                _matchBanner.SetPhase(ArenaCameraPhase.Intro,_localSlot,-1,FinishReason.None,ReducedMotion);
        }
        void ClearMatchCinematic(){if(_finishVfx)_finishVfx.Clear();if(_matchBanner)_matchBanner.Clear();}
        /// <summary>Visual-only entry point for a future Power Surge controller. Never changes match time.</summary>
        public void SetCinematicVolume(bool enabled,float seconds=.25f)
        {
            if(!_venue||!_venue.Post)return;
            if(enabled&&(!_stage||!_stage.gameObject.activeInHierarchy||ReducedMotion||_presentationPaused||
                _terminalLab||ResultInspectionActive||_cinematics.Phase!=ArenaCameraPhase.Battle))return;
            _venue.Post.SetCinematic(enabled,seconds);
        }
        void ResetCinematicVolume(){if(_venue&&_venue.Post)_venue.Post.ResetCinematic();}
        /// <summary>Inspect actual terminal geometry without stepping or rebuilding the match.
        /// A slot of -1 frames both tops. Explicit inspection cuts are static even in reduced motion.</summary>
        public void SetResultInspection(bool enabled,int focusSlot=-1)
        {
            if(IndexedPresentation){SetIndexedInspection(enabled,focusSlot);return;}
            if(!enabled)
            {
                if(!ResultInspectionActive)return;
                ResultInspectionActive=false;ResultInspectionSlot=-1;
                if(_hasPose&&_markerA&&_markerB)
                {
                    UpdateMarker(_markerA,_lastA,_visualSpecA.Radius,_localSlot==0);
                    UpdateMarker(_markerB,_lastB,_visualSpecB.Radius,_localSlot==1);
                }
                UpdateTopPresentationMode();
                _cinematics.ClearShake();
                return;
            }
            if(!_stage||!_stage.gameObject.activeInHierarchy||!_hasPose||!_camera||
                _cinematics.Phase!=ArenaCameraPhase.Results)return;
            SetResultViewport(false);
            ResultInspectionSlot=focusSlot==0||focusSlot==1?focusSlot:-1;
            if(!ResultInspectionActive)
            {
                ClearMatchCinematic();
                ClearImpactPresentation();
                ClearCues();
                if(_effects)_effects.Clear();
            }
            ResultInspectionActive=true;
            UpdateTopPresentationMode();
            // Finish the visual burst separation once; inspection never advances a pose.
            if(_burstA){_burstAgeA=ArenaCinematicsBurst.Duration;ArenaCinematicsBurst.Apply(_partsA,_basesA,_burstAgeA,true);}
            if(_burstB){_burstAgeB=ArenaCinematicsBurst.Duration;ArenaCinematicsBurst.Apply(_partsB,_basesB,_burstAgeB,true);}
            UpdateInspection();
        }
        void UpdateInspection()
        {
            if(!ResultInspectionActive||!_camera)return;
            // Retain a persistent slot outline even for a stopped or burst top. For a
            // ring-out place it at the actual visual root instead of projecting onto the bowl.
            InspectMarker(_markerA,_a,_lastA,_visualSpecA.Radius,_localSlot==0);
            InspectMarker(_markerB,_b,_lastB,_visualSpecB.Radius,_localSlot==1);
            Bounds bounds=new Bounds(ResultInspectionSlot==1?_b.position:_a.position,Vector3.zero);
            if(ResultInspectionSlot!=1)Encapsulate(ref bounds,_renderersA,_markerA);
            if(ResultInspectionSlot!=0)Encapsulate(ref bounds,_renderersB,_markerB);
            // A wide inspection must retain the actual arena context, even when
            // both final tops are very close together at the centre of the bowl.
            // Include the playable rim as well as terminal geometry (including
            // a ring-out beyond the rim); never move the recorded tops.
            float radius=_stadium.Radius*WorldScale;
            float rim=SurfaceHeight(radius)+Mathf.Max(0,_stadium.WallHeight)*WorldScale;
            _cinematics.Inspect(_camera,bounds,ResultInspectionSlot<0,rim);
        }
        static void Encapsulate(ref Bounds bounds,Renderer[] renderers,LineRenderer marker)
        {
            foreach(var renderer in renderers)
                if(renderer&&renderer.enabled&&renderer.gameObject.activeInHierarchy)bounds.Encapsulate(renderer.bounds);
            // LineRenderer bounds can depend on the camera-facing ribbon. Fit
            // explicit world points plus width instead, so static inspection
            // never feeds its own camera orientation back into the next frame.
            if(marker&&marker.enabled)
                for(int i=0;i<marker.positionCount;i++)
                    bounds.Encapsulate(new Bounds(marker.transform.TransformPoint(marker.GetPosition(i)),
                        Vector3.one*marker.widthMultiplier));
        }
        void InspectMarker(LineRenderer marker,Transform root,TopState state,float radius,bool local)
        {
            PoseMarker(marker,state.Position*WorldScale,radius,local);
            if(state.Out)
            {
                marker.transform.position=root.position+Vector3.up*.025f;
                for(int i=0;i<marker.positionCount;i++)
                {
                    Vector3 p=marker.GetPosition(i);p.y=0;marker.SetPosition(i,p);
                }
            }
            marker.enabled=true;
        }
        /// <summary>Suppress camera animation/shake and use restrained effects and static burst separation.</summary>
        public void SetReducedMotion(bool enabled)
        {
            if(ReducedMotion==enabled)return;
            ReducedMotion=enabled;
            ClearMatchCinematic();
            if(enabled&&_powerSurge)_powerSurge.Cancel();
            if(_impactVfx)_impactVfx.SetReducedMotion(enabled);
            if(_impactParticles)_impactParticles.SetReducedMotion(enabled);
            if(_contactVfx)_contactVfx.SetReducedMotion(enabled);
            ClearImpactPresentation();
            UpdateSurfaceMode();
            if(_contactSparks)_contactSparks.SetReducedMotion(enabled);
            UpdateTopPresentationMode();
            if(_atmosphere)_atmosphere.SetStatic(enabled||_presentationPaused||_terminalLab||_cinematics.Phase==ArenaCameraPhase.Replay||_cinematics.Phase==ArenaCameraPhase.Results);
            if(enabled)ResetCinematicVolume();
            _cinematics.ClearShake();
            ClearCues();
            if(_effects)_effects.SetReducedMotion(enabled);
            // Don't jump back into a partially played burst when reduced motion
            // is disabled again. Finish an already-observed burst once.
            if(enabled)
            {
                if(_burstA){_burstAgeA=ArenaCinematicsBurst.Duration;ArenaCinematicsBurst.Apply(_partsA,_basesA,_burstAgeA,true);}
                if(_burstB){_burstAgeB=ArenaCinematicsBurst.Duration;ArenaCinematicsBurst.Apply(_partsB,_basesB,_burstAgeB,true);}
            }
        }
        /// <summary>Set playback clock before Render; backward seeks clear old contact effects.
        /// Recorded burst flags produce the same separated pose on every seek.</summary>
        public void SetReplayTime(float seconds)
        {
            if(float.IsNaN(seconds)||float.IsInfinity(seconds))return;
            if(_hasReplayTime&&seconds<_replayTime)
            {
                if(_effects)_effects.Clear();
                ClearImpactPresentation();
            }
            _hasReplayTime=true;_replayTime=Mathf.Max(0,seconds);
            if(_powerSurge)_powerSurge.Cancel();
            if(_surfaceVfx)_surfaceVfx.ResetTransient();
            UpdateTopPresentationMode();
            ClearCues();
        }
        public void SetReplayPaused(bool paused)
        {
            if(_cinematics.Phase!=ArenaCameraPhase.Replay||_replayPaused==paused)return;
            _replayPaused=paused;
            if(paused){if(_effects)_effects.Clear();ClearImpactPresentation();}
        }
        /// <summary>Set by the lab coordinator when inspecting or stepping a paused simulation.</summary>
        public void SetPresentationPaused(bool paused)
        {
            if(_presentationPaused==paused)return;
            _presentationPaused=paused;
            if(paused&&_powerSurge)_powerSurge.Cancel();
            UpdateSurfaceMode();
            UpdateTopPresentationMode();
            if(_atmosphere)_atmosphere.SetStatic(paused||ReducedMotion||_terminalLab||_cinematics.Phase==ArenaCameraPhase.Replay||_cinematics.Phase==ArenaCameraPhase.Results);
            if(paused)
            {
                ClearMatchCinematic();
                ClearImpactPresentation();
                ResetCinematicVolume();
                if(_effects)_effects.Clear();
                _launchIgnitionPending=false;
                ClearCues();
                _cinematics.ClearShake();
            }
        }
        // A naturally completed lab may finish its actual one-shot burst/impact
        // animation, but never keep emitting spin wakes or launch cues. Explicit
        // pause still clears transients and uses the deterministic separated pose.
        public void SetLabTerminal(bool finished)
        {
            if(_terminalLab==finished)return;
            _terminalLab=finished;
            if(finished&&_powerSurge)_powerSurge.Cancel();
            UpdateSurfaceMode();
            UpdateTopPresentationMode();
            if(_atmosphere)_atmosphere.SetStatic(finished||ReducedMotion||_presentationPaused||_cinematics.Phase==ArenaCameraPhase.Replay||_cinematics.Phase==ArenaCameraPhase.Results);
            if(finished)
            {
                ClearMatchCinematic();
                if(_venue&&_venue.Post)_venue.Post.ClearImpact();
                ResetCinematicVolume();
                _launchIgnitionPending=false;
                ClearCues();
                _cinematics.ClearShake();
            }
        }
        public void ClearReplayTime(){_hasReplayTime=false;_replayPaused=false;UpdateTopPresentationMode();}
        bool StaticTopPresentation=>ReducedMotion||_presentationPaused||_terminalLab||_hasReplayTime||_replayPaused||
            ResultInspectionActive||_cinematics.Phase!=ArenaCameraPhase.Battle;
        void UpdateTopPresentationMode()
        {
            if(_effects&&StaticTopPresentation)_effects.ClearSpinEffects();
            if(IndexedPresentation)
            {
                if(_topMaterials)_topMaterials.SetStatic(StaticTopPresentation);
                if(_contactSparks)_contactSparks.Clear();
                if(_teamMarkers)_teamMarkers.SetVisibility(false,false);
                return;
            }
            if(_topMaterials)_topMaterials.SetStatic(StaticTopPresentation);
            if(_contactSparks&&StaticTopPresentation)_contactSparks.Clear();
            if(_effects&&StaticTopPresentation)
            {
                _effects.RenderSpinEffects(0,Vector3.zero,0,0,0,0,Color.white,false);
                _effects.RenderSpinEffects(1,Vector3.zero,0,0,0,0,Color.white,false);
            }
            if(_teamMarkers)
            {
                bool show=!ResultInspectionActive&&_cinematics.Phase!=ArenaCameraPhase.Results;
                _teamMarkers.SetVisibility(show&&(!_hasPose||(!_lastA.Burst&&!_lastA.Out&&_lastA.Rpm>0)),
                    show&&(!_hasPose||(!_lastB.Burst&&!_lastB.Out&&_lastB.Rpm>0)));
                _teamMarkers.Tick(0,StaticTopPresentation);
            }
        }
        void UpdateSurfaceMode()
        {
            if(_surfaceVfx)_surfaceVfx.SetStatic(ReducedMotion||_presentationPaused||_terminalLab||
                _cinematics.Phase==ArenaCameraPhase.Replay||_cinematics.Phase==ArenaCameraPhase.Results);
        }
        public void SetCosmetic(CosmeticDefinition cosmetic)=>_cosmetic=cosmetic;
        /// <summary>Copy the existing launch/loadout directions for visual ribbons only; RPM snapshots remain magnitudes.</summary>
        public void SetSpinDirections(SpinDirection a,SpinDirection b)
        {
            _spinSignA=a==SpinDirection.Left?-1f:1f;
            _spinSignB=b==SpinDirection.Left?-1f:1f;
        }
        public void SetLocalSlot(int slot)
        {
            _requestedLocalSlot=Mathf.Clamp(slot,0,7);
            if(IndexedPresentation){RefreshIndexedIdentity();return;}
            if(_powerSurge&&_localSlot!=(slot==1?1:0))_powerSurge.Cancel();
            if(_localSlot!=(slot==1?1:0))ClearImpactPresentation();
            _localSlot=slot==1?1:0;
            if(_effects)_effects.SetLocalSlot(_localSlot);
            if(_topMaterials)_topMaterials.SetLocalSlot(_localSlot);
            if(_teamMarkers)_teamMarkers.SetLocalSlot(_localSlot);
            if(_contactSparks)_contactSparks.Clear();
            UpdateMarkerColors();
            if(_a&&_b&&_markerA&&_markerB)
            {
                PoseMarker(_markerA,new Vector2(_a.position.x,_a.position.z),_visualSpecA.Radius,_localSlot==0);
                PoseMarker(_markerB,new Vector2(_b.position.x,_b.position.z),_visualSpecB.Radius,_localSlot==1);
            }
            if(_teamMarkers)_teamMarkers.Tick(0,StaticTopPresentation);
        }
        LineRenderer CreateMarker(string label,float radius)
        {
            var obj=new GameObject(label,typeof(LineRenderer));
            obj.transform.SetParent(_stage,false);
            var line=obj.GetComponent<LineRenderer>();
            line.useWorldSpace=false;line.loop=true;line.positionCount=48;line.widthMultiplier=.045f;
            line.enabled=false;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;
            // The thin Lit rings in the fifth release were dark and intersected the bank.
            // Prefer unlit for readable slot identity; Lit is an emissive fallback if stripped.
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader)
            {
                var mat=new Material(shader);_materials.Add(mat);line.sharedMaterial=mat;
            }
            else
            {
                line.sharedMaterial=Material(Color.white,0);
                line.sharedMaterial.EnableKeyword("_EMISSION");
            }
            float size=radius*WorldScale*1.25f;
            for(int i=0;i<line.positionCount;i++)
            {
                float angle=i*2*Mathf.PI/line.positionCount;
                line.SetPosition(i,new Vector3(Mathf.Cos(angle)*size,0,Mathf.Sin(angle)*size));
            }
            return line;
        }
        ContactCue CreateCue(string label,LineRenderer marker)
        {
            var obj=new GameObject(label,typeof(LineRenderer));obj.transform.SetParent(_stage,false);
            var line=obj.GetComponent<LineRenderer>();
            line.useWorldSpace=false;line.loop=true;line.positionCount=48;
            line.sharedMaterial=marker.sharedMaterial;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;line.enabled=false;
            return new ContactCue{Line=line};
        }
        void UpdateMarkerColors()
        {
            Color local=new Color(.19f,.94f,1),rival=new Color(1,.72f,.25f);
            SetMarkerColor(_markerA,_localSlot==0?local:rival);
            SetMarkerColor(_markerB,_localSlot==1?local:rival);
        }
        static void SetMarkerColor(LineRenderer line,Color color)
        {
            if(!line)return;
            line.sharedMaterial.color=color;
            if(line.sharedMaterial.HasProperty("_EmissionColor"))
                line.sharedMaterial.SetColor("_EmissionColor",color*.7f);
        }
        void PoseMarker(LineRenderer marker,Vector2 center,float radius,bool local)
        {
            PoseSurfaceRing(marker,center,radius*WorldScale*BattleTuning.Current.ContactVisualRadiusMultiplier,.045f,!local);
        }
        void PoseSurfaceRing(LineRenderer line,Vector2 center,float radius,float clearance,bool notched)
        {
            float baseY=SurfaceHeight(center.magnitude)+clearance;
            line.transform.position=new Vector3(center.x,baseY,center.y);
            for(int i=0;i<line.positionCount;i++)
            {
                float angle=i*2*Mathf.PI/line.positionCount;
                // Four shallow inward notches distinguish the rival even without color.
                float r=radius*(notched?1f-.13f*(1f-Mathf.Abs(Mathf.Cos(2*angle))):1f);
                var delta=new Vector2(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r);
                float y=SurfaceHeight((center+delta).magnitude)+clearance-baseY;
                line.SetPosition(i,new Vector3(delta.x,y,delta.y));
            }
        }
        void StartCue(ContactCue cue,Vector3 world,float radius,CueKind kind)
        {
            if(cue==null||!cue.Line||_hasReplayTime||!_stage||!_stage.gameObject.activeInHierarchy)return;
            cue.Center=new Vector2(world.x,world.z);
            cue.Radius=radius*WorldScale;
            cue.Kind=kind;cue.Age=0;
            cue.Duration=kind==CueKind.Result?1.5f:kind==CueKind.Launch?.16f:.28f;
            if(ReducedMotion)cue.Duration=kind==CueKind.Result?1f:.22f;
            cue.Line.enabled=true;
            PoseCue(cue);
        }
        void PoseCue(ContactCue cue)
        {
            float progress=ReducedMotion?0:Mathf.Clamp01(cue.Age/cue.Duration);
            float baseRadius=cue.Kind==CueKind.Result?1.85f:cue.Kind==CueKind.Launch?1.3f:1.45f;
            float growth=cue.Kind==CueKind.Result?.25f:cue.Kind==CueKind.Launch?.45f:.9f;
            cue.Line.widthMultiplier=(cue.Kind==CueKind.Launch?.045f:.065f)*(1f-progress*.65f);
            PoseSurfaceRing(cue.Line,cue.Center,cue.Radius*(baseRadius+progress*growth),.065f,false);
        }
        void AdvanceCue(ContactCue cue,float dt)
        {
            if(cue==null||!cue.Line||!cue.Line.enabled)return;
            cue.Age+=dt;
            if(cue.Age>=cue.Duration){cue.Line.enabled=false;return;}
            if(!ReducedMotion)PoseCue(cue);
        }
        void ClearCues()
        {
            _launchCuePending=false;
            if(IndexedPresentation)
                foreach(var v in _indexed)if(v.Cue!=null&&v.Cue.Line)v.Cue.Line.enabled=false;
            if(_cueA!=null&&_cueA.Line)_cueA.Line.enabled=false;
            if(_cueB!=null&&_cueB.Line)_cueB.Line.enabled=false;
        }
        public void Impact(Impact impact)
            =>PresentImpact(impact,true);

        /// <summary>Testbed-only controlled effect, with no automatic special or simulated contact.</summary>
        public void PreviewImpact(Vector2 point,float impulse,bool wall)
            =>PreviewImpact(point,impulse,wall,false);
        public void PreviewImpact(Vector2 point,float impulse,bool wall,bool critical)
        {
            if(!TestbedViewportActive)return;
            PresentImpact(new Impact{Point=point,Impulse=impulse,A=0,B=wall?-1:1,Critical=critical},false);
        }
        /// <summary>Isolated developer preview of sustained ring contact.</summary>
        public void PreviewContact(Vector2 point,float pressure)
        {
            if(!TestbedViewportActive||!_contactVfx)return;
            var sample=new ContactSample(0,1,point,Vector2.right,Vector2.up*.5f,Mathf.Clamp01(pressure),0f);
            PresentContact(sample);
        }
        bool ContactPresentationLive => _stage&&_stage.gameObject.activeInHierarchy&&!_presentationPaused&&!_terminalLab&&
            !ResultInspectionActive&&!_replayPaused&&(_cinematics.Phase==ArenaCameraPhase.Battle||_cinematics.Phase==ArenaCameraPhase.Replay);
        Color ContactTint(int slot)=>IndexedPresentation?IndexedTint(slot):_effects.TintForSlot(slot);
        /// <summary>Consume authoritative fixed-step contact observations without modifying gameplay.</summary>
        public void PresentContact(ContactSample sample)
        {
            if(!_contactVfx||!ContactPresentationLive||sample.A<0||sample.A>=VisualCount||sample.B>=VisualCount)return;
            var p=sample.Point*WorldScale;
            float floor=SurfaceHeight(p.magnitude);
            var normal=new Vector3(sample.Normal.x,0,sample.Normal.y);
            var relative=new Vector3(sample.RelativeVelocity.x,0,sample.RelativeVelocity.y)*WorldScale;
            _contactVfx.ObservePair(sample.A,sample.B,new Vector3(p.x,floor+.15f,p.y),new Vector3(p.x,floor+.045f,p.y),
                normal,relative,sample.Pressure,ContactTint(sample.A),ContactTint(sample.B<0?sample.A:sample.B));
        }
        public void EndContact(ContactSample sample)
        {if(_contactVfx)_contactVfx.EndPair(sample.A,sample.B);}
        /// <summary>Bind the local authoritative contact stream; remote/replay uses visual snapshots.</summary>
        public void BindContactSimulation(BattleSimulation simulation)
        {
            if(_contactSimulation==simulation)return;
            if(_contactSimulation!=null)
            {
                _contactSimulation.OnContactStart-=PresentContact;
                _contactSimulation.OnContactStay-=PresentContact;
                _contactSimulation.OnContactEnd-=EndContact;
            }
            _contactSimulation=simulation;
            if(simulation!=null)
            {
                simulation.OnContactStart+=PresentContact;
                simulation.OnContactStay+=PresentContact;
                simulation.OnContactEnd+=EndContact;
            }
            if(_contactVfx)_contactVfx.Clear();
            System.Array.Clear(_snapshotContacts,0,_snapshotContacts.Length);
        }
        // Network and replay snapshots contain authoritative positions but not a continuous
        // contact stream. Reconstruct only visual ring proximity; never resolve damage here.
        void ObserveSnapshotPair(int i,int j,TopState a,TopState b,float radiusA,float radiusB,bool eliminated)
        {
            if(!_contactVfx||!ContactPresentationLive||_contactSimulation!=null)return;
            var tuning=BattleTuning.Current;
            Vector2 delta=b.Position-a.Position;
            float distance=delta.magnitude, ringA=radiusA*tuning.ContactVisualRadiusMultiplier,
                ringB=radiusB*tuning.ContactVisualRadiusMultiplier;
            if(eliminated||a.Burst||a.Out||b.Burst||b.Out||a.Rpm<=BattleTuning.StopRpm||b.Rpm<=BattleTuning.StopRpm||
                distance>ringA+ringB+(_snapshotContacts[i,j]?tuning.ContactReleaseMargin:0f))
            {_snapshotContacts[i,j]=false;_contactVfx.EndPair(i,j);return;}
            _snapshotContacts[i,j]=true;
            Vector2 n=distance>1e-6f?delta/distance:Vector2.right;
            Vector2 relative=b.Velocity-a.Velocity;
            float pressure=.5f*Mathf.Clamp01(-Vector2.Dot(relative,n)/Mathf.Max(.00001f,tuning.ContactPressureSpeed))+
                .5f*Mathf.Clamp01((ringA+ringB-distance)/Mathf.Max(.00001f,ringA+ringB-radiusA-radiusB));
            PresentContact(new ContactSample(i,j,a.Position+n*(distance*radiusA/Mathf.Max(.00001f,radiusA+radiusB)),n,relative,pressure,0f));
        }
        /// <summary>Repeatable visual-only finish cue; never writes a match result.</summary>
        public void PreviewFinish(int winner,FinishReason reason)
        {
            if(!TestbedViewportActive||!_hasPose||!_a||!_b||reason==FinishReason.None||winner<-1||winner>1)return;
            if(_finishVfx){_finishVfx.Clear();_finishVfx.Begin(_a.position,_b.position,winner,reason,_effects.TintForSlot(winner<0?0:winner),ReducedMotion);}
        }
        void PresentImpact(Impact impact,bool autoSurge)
        {
            if(ResultInspectionActive||(_cinematics.Phase==ArenaCameraPhase.Replay&&_replayPaused)||
                !_stage||!_stage.gameObject.activeInHierarchy||
                float.IsNaN(impact.Impulse)||float.IsInfinity(impact.Impulse)||impact.Impulse<=0)return;
            var pos=impact.Point*WorldScale;
            if(!ArenaEnergyVfx.Valid(new Vector3(pos.x,0,pos.y)))return;
            bool wall=impact.B<0;
            Vector3 direction=wall?new Vector3(-pos.x,0,-pos.y):
                IndexedPresentation?IndexedImpactDirection(impact.A,impact.B):
                _a&&_b?_b.position-_a.position:Vector3.forward;
            direction.y=0;
            float floor=SurfaceHeight(pos.magnitude);
            float height=floor+.12f;
            if(wall)height+=Mathf.Max(0,_stadium.WallHeight)*WorldScale*.35f;
            if(_presentationPaused)return;
            if(_surfaceVfx)_surfaceVfx.Impact(pos,impact.Impulse);
            if(impact.Impulse>=.012f)
            {
                if(_cueA!=null&&_cueA.Kind==CueKind.Launch&&_cueA.Line)_cueA.Line.enabled=false;
                if(_cueB!=null&&_cueB.Kind==CueKind.Launch&&_cueB.Line)_cueB.Line.enabled=false;
                _launchCuePending=false;
            }
            var contact=new Vector3(pos.x,height,pos.y);
            int slot=impact.A==1?1:0;
            float visualImpulse=impact.Critical?Mathf.Max(.1f,impact.Impulse):impact.Impulse;
            if(_contactVfx)
            {
                Vector3 normal=impact.Normal.sqrMagnitude>.001f?new Vector3(impact.Normal.x,0,impact.Normal.y):direction.normalized;
                if(_contactSimulation==null&&ContactPresentationLive)
                    _contactVfx.ObservePair(impact.A,impact.B,contact,new Vector3(pos.x,floor+.045f,pos.y),normal,Vector3.zero,
                        Mathf.Clamp01(impact.Impulse/.05f),ContactTint(impact.A),ContactTint(wall?impact.A:impact.B));
                _contactVfx.TriggerHit(contact,new Vector3(pos.x,floor+.045f,pos.y),normal,impact.Impulse,
                    ContactTint(impact.A),ContactTint(wall?impact.A:impact.B),wall,impact.Critical);
            }
            _effects.Impact(contact,visualImpulse,direction,wall,slot);
            if(_impactVfx)_impactVfx.Trigger(contact,new Vector3(pos.x,floor+.04f,pos.y),visualImpulse,
                IndexedPresentation?IndexedTint(impact.A):_effects.TintForSlot(slot),
                IndexedPresentation?IndexedTint(wall?impact.A:impact.B):_effects.TintForSlot(wall?slot:1-slot),wall);
            if(_impactParticles)_impactParticles.Emit(contact,direction,visualImpulse,wall,floor);
            if(autoSurge&&!IndexedPresentation&&PowerSurgeAllowed&&_powerSurge&&LiveSurgeSlot(slot))_powerSurge.ObserveImpact(impact.Impulse,wall,slot);
            if(autoSurge)ObserveVisualHitStop(visualImpulse);
            if(CameraShake&&!ReducedMotion&&_cinematics.Phase==ArenaCameraPhase.Battle&&!_terminalLab)
            {
                if(IndexedPresentation)ObserveIndexedShake(visualImpulse);else _cinematics.Impact(visualImpulse);
                if(!wall&&_venue&&_venue.Post)_venue.Post.PulseImpact(visualImpulse);
            }
        }
        void ClearImpactPresentation()
        {
            ResetVisualHitStop();_indexedShake=0;_indexedShakeTime=0;
            if(_impactVfx)_impactVfx.Clear();
            if(_impactParticles)_impactParticles.Clear();
            if(_contactVfx)_contactVfx.Clear();
            System.Array.Clear(_snapshotContacts,0,_snapshotContacts.Length);
            if(_effects)_effects.ClearSpinEffects();
            if(_venue&&_venue.Post)_venue.Post.ClearImpact();
            _cinematics.ClearShake();
        }
        // Contact events arrive while simulation advances (or before rendering a
        // received network snapshot). Show that next pose first; only then hold.
        void QueueVisualHitStop(float duration)
        {
            if(_visualHitStopStartFrame>=0&&
                (Time.frameCount<=_visualHitStopStartFrame+1||Time.unscaledTime<_visualHitStopUntil))return;
            _pendingVisualHitStop=Mathf.Max(_pendingVisualHitStop,Mathf.Clamp(duration,.03f,.05f));
        }
        bool ShouldHoldVisualPose()
        {
            if(_pendingVisualHitStop>0f)
            {
                _visualHitStopUntil=Time.unscaledTime+_pendingVisualHitStop;
                _visualHitStopStartFrame=Time.frameCount;
                _pendingVisualHitStop=0f;
                return false;
            }
            if(_visualHitStopStartFrame<0)return false;
            // A frame-quantized hold must show at least one repeated pose, even
            // when a slow frame exceeds the requested 30–60 ms interval.
            if(Time.frameCount<=_visualHitStopStartFrame+1||Time.unscaledTime<_visualHitStopUntil)
                return true;
            ResetVisualHitStop();
            return false;
        }
        void ResetVisualHitStop()
        {
            _pendingVisualHitStop=0f;
            _visualHitStopUntil=0f;
            _visualHitStopStartFrame=-1;
        }
        bool PowerSurgeAllowed=>!IndexedPresentation&&_stage&&_stage.gameObject.activeInHierarchy&&_hasPose&&!StaticTopPresentation;
        bool LiveSurgeSlot(int slot)
        {
            if(slot!=0&&slot!=1)return false;
            var state=slot==0?_lastA:_lastB;return !state.Burst&&!state.Out&&state.Rpm>0;
        }
        /// <summary>Manual presentation preview; no gameplay event, attack or progression change.</summary>
        public bool TryPowerSurge(int slot,int variantOverride=-1,bool low=false)
        {
            if(!PowerSurgeAllowed||!_powerSurge||!LiveSurgeSlot(slot))return false;
            _powerSurge.Prepare();
            return _powerSurge.Begin(slot,variantOverride,low);
        }
        public void CancelPowerSurge(){if(_powerSurge)_powerSurge.Cancel();}
        public void LaunchEffects()
        {
            if(!_stage||!_stage.gameObject.activeInHierarchy||_presentationPaused||
                ResultInspectionActive||_cinematics.Phase==ArenaCameraPhase.Replay)return;
            SetCameraPhase(ArenaCameraPhase.Battle);
            if(IndexedPresentation){LaunchIndexedEffects();return;}
            if(_powerSurge&&!ReducedMotion)_powerSurge.Prepare();
            if(_matchBanner&&!_launchIgnited)_matchBanner.SetPhase(ArenaCameraPhase.Battle,_localSlot,-1,FinishReason.None,ReducedMotion);
            if(_a&&_b)
            {
                StartCue(_cueA,_a.position,_visualSpecA.Radius,CueKind.Launch);
                StartCue(_cueB,_b.position,_visualSpecB.Radius,CueKind.Launch);
                _launchCuePending=true;
            }
            if(!_launchIgnited&&!_presentationPaused)
                _launchIgnitionPending=true;
            var root=IndexedPresentation?IndexedLocalRoot():_localSlot==0?_a:_b;
            if(root&&_cosmetic&&_cosmetic.Kind==CosmeticKind.Launch)_effects.LaunchPulse(root.position+Vector3.up*.05f,_cosmetic);
        }
        public void VictoryEffects()
        {
            if(!_stage||!_stage.gameObject.activeInHierarchy||_presentationPaused||
                ResultInspectionActive||_cinematics.Phase==ArenaCameraPhase.Replay)return;
            var root=IndexedPresentation?IndexedLocalRoot():_localSlot==0?_a:_b;
            if(root&&_cosmetic&&_cosmetic.Kind==CosmeticKind.Victory)_effects.VictoryCrown(root.position+Vector3.up*.28f,_cosmetic);
        }
        // Committed tournament title: existing pooled crown, not an extra gameplay
        // object or inventory grant. VictoryCrown already has a reduced-motion path.
        public void ChampionshipEffects()
        {
            if(!_stage||!_stage.gameObject.activeInHierarchy||_presentationPaused||
                ResultInspectionActive||_cinematics.Phase!=ArenaCameraPhase.Results||_resultWinner!=0)return;
            if(_a)_effects.VictoryCrown(_a.position+Vector3.up*.28f,new Color(1f,.76f,.22f));
        }
        void LateUpdate()
        {
            if(!_stage||!_stage.gameObject.activeInHierarchy||!_a||!_b)return;
            bool aspectChanged=UpdateAspectViewport();
            float dt=Time.unscaledDeltaTime;
            if(_contactVfx)_contactVfx.Tick(dt);
            if(IndexedPresentation){LateUpdateIndexed(dt,aspectChanged);return;}
            if(_finishVfx)_finishVfx.Tick(dt);
            if(_matchBanner)_matchBanner.Tick(dt);
            if(_powerSurge)
            {
                bool allowed=PowerSurgeAllowed;
                if(_powerSurge.Active&&!LiveSurgeSlot(_powerSurge.ActiveSlot))allowed=false;
                if(_powerSurge.PendingSlot>=0&&!LiveSurgeSlot(_powerSurge.PendingSlot))allowed=false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                var keyboard=UnityEngine.InputSystem.Keyboard.current;
                if(allowed&&!_powerSurge.Active&&keyboard!=null)
                {
                    if(keyboard.f8Key.wasPressedThisFrame)TryPowerSurge(_localSlot,1);
                    else if(keyboard.f9Key.wasPressedThisFrame)TryPowerSurge(_localSlot,2);
                }
#endif
                _powerSurge.Tick(dt,allowed);
            }
            if(_surfaceVfx)_surfaceVfx.Tick(dt);
            if(_impactVfx)_impactVfx.Tick(dt);
            if(!CameraShake&&_venue&&_venue.Post)_venue.Post.ClearImpact();
            AdvanceCue(_cueA,dt);AdvanceCue(_cueB,dt);
            if(ResultInspectionActive){UpdateInspection();return;}
            if(_presentationPaused)
            {
                if(aspectChanged&&_camera)_cinematics.Tick(_camera,_a.position,_b.position,_localSlot,ReducedMotion,CameraShake,0);
                if(_teamMarkers)_teamMarkers.Tick(0,true);
                return;
            }
            if(_camera)_cinematics.Tick(_camera,_a.position,_b.position,_localSlot,ReducedMotion,CameraShake,dt);
            if(_teamMarkers)_teamMarkers.Tick(dt,StaticTopPresentation);
            if(!_hasReplayTime)
            {
                if(_burstA)_burstAgeA=Mathf.Min(ArenaCinematicsBurst.Duration,_burstAgeA+dt);
                if(_burstB)_burstAgeB=Mathf.Min(ArenaCinematicsBurst.Duration,_burstAgeB+dt);
            }
            if(_burstA)ArenaCinematicsBurst.Apply(_partsA,_basesA,_burstAgeA,ReducedMotion);
            if(_burstB)ArenaCinematicsBurst.Apply(_partsB,_basesB,_burstAgeB,ReducedMotion);
        }

        Transform CreateTop(TopPart[] parts,string label,out Transform[] visuals)
        {
            var root=new GameObject(label).transform; root.SetParent(_stage,false);
            visuals=new Transform[parts.Length];
            float height=0;
            for(int i=parts.Length-1;i>=0;i--)
            {
                var p=parts[i];
                var part=new GameObject(p.DisplayName).transform; part.SetParent(root,false);
                part.localPosition=Vector3.up*height*WorldScale;
                if(p.Model)
                {
                    var instance=Instantiate(p.Model,part);
                    // Authored modules share a ground pivot. Fit their imported mesh bounds to the
                    // independently configured collision radius and assembled part height.
                    var renderers=instance.GetComponentsInChildren<Renderer>();
                    if(renderers.Length>0)
                    {
                        Bounds bounds=renderers[0].bounds;
                        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                        // Diagonal blades can have a smaller X/Z AABB extent
                        // than their actual radial reach. Use the measured
                        // authored radius when present; legacy art retains its fit.
                        float radial=p.AuthoredVisualRadius>0f&&!float.IsInfinity(p.AuthoredVisualRadius)
                            ?p.AuthoredVisualRadius:Mathf.Max(bounds.extents.x,bounds.extents.z);
                        float horizontal=p.Radius*WorldScale/Mathf.Max(radial,.0001f);
                        float vertical=p.Height*WorldScale/Mathf.Max(bounds.size.y,.0001f);
                        part.localScale=new Vector3(horizontal,vertical,horizontal);
                        bounds=renderers[0].bounds;
                        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                        instance.transform.position+=Vector3.up*(part.position.y-bounds.min.y);
                    }
                }
                else
                {
                    // Development-only visual used until the original Blender asset is assigned.
                    var shape=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shape.name="Unassigned art debug mesh"; shape.transform.SetParent(part,false);
                    shape.transform.localPosition=Vector3.up*p.Height*WorldScale*.5f;
                    shape.transform.localScale=new Vector3(p.Radius*2,p.Height*.5f,p.Radius*2)*WorldScale;
                    var collider=shape.GetComponent<Collider>(); if(collider) Destroy(collider);
                    shape.GetComponent<Renderer>().sharedMaterial=Material(p.Accent,.65f);
                }
                visuals[i]=part;
                height+=p.Height;
            }
            return root;
        }

        void BuildDebugBowl()
        {
            var vertices=new List<Vector3>(); var triangles=new List<int>();
            float radius=_stadium.Radius*WorldScale;
            const int segments=96, rings=16;
            for(int r=0;r<=rings;r++)
            {
                float f=(float)r/rings;
                float height=SurfaceHeight(radius*f);
                for(int j=0;j<=segments;j++)
                {
                    float angle=j*2*Mathf.PI/segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle)*radius*f,height,Mathf.Sin(angle)*radius*f));
                    if(r==0||j==0) continue;
                    int i=r*(segments+1)+j, prev=i-segments-1;
                    triangles.AddRange(new[]{prev-1,prev,i,i,i-1,prev-1});
                }
            }
            var mesh=new Mesh {name="Development stadium bowl"};
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); _meshes.Add(mesh);
            var bowl=new GameObject("Unassigned stadium art",typeof(MeshFilter),typeof(MeshRenderer)); bowl.transform.SetParent(_stage,false);
            bowl.GetComponent<MeshFilter>().sharedMesh=mesh; bowl.GetComponent<MeshRenderer>().sharedMaterial=Material(new Color(.11f,.18f,.23f),.4f);
            var wall=new GameObject("Debug boundary",typeof(LineRenderer)); wall.transform.SetParent(_stage,false);
            var line=wall.GetComponent<LineRenderer>(); line.useWorldSpace=false; line.loop=true; line.positionCount=segments; line.widthMultiplier=.065f;
            line.sharedMaterial=Material(new Color(.20f,.85f,.88f),.2f);
            for(int i=0;i<segments;i++){float t=i*2*Mathf.PI/segments;line.SetPosition(i,new Vector3(Mathf.Cos(t)*radius,SurfaceHeight(radius)+_stadium.WallHeight*WorldScale,Mathf.Sin(t)*radius));}
        }
        float SurfaceHeight(float worldRadius)
        {
            float r=_stadium.Radius*WorldScale;
            if(_authoredBowl&&r>0)
            {
                float fraction=Mathf.Clamp01(worldRadius/r);
                for(int i=1;i<ProfileR.Length;i++)
                    if(fraction<=ProfileR[i])
                        return Mathf.Lerp(ProfileH[i-1],ProfileH[i],Mathf.InverseLerp(ProfileR[i-1],ProfileR[i],fraction))*_visualBank*WorldScale;
            }
            return r>0 ? worldRadius*worldRadius/(2*r)*Mathf.Tan(_stadium.Banking*Mathf.Deg2Rad):0;
        }
        public float DebugSurfaceHeight(float worldRadius)=>SurfaceHeight(worldRadius);
        Material Material(Color color,float smooth)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material=new Material(shader); material.color=color;
            if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",smooth);
            _materials.Add(material); return material;
        }
        public void Render(TopState a,TopState b)
        {
            if(!_a || !_b) return;
            _lastA=a;_lastB=b;_hasPose=true;
            _cinematics.ObserveMotion(a.Velocity.magnitude*WorldScale,b.Velocity.magnitude*WorldScale,_visualSpecA.Radius*WorldScale,_visualSpecB.Radius*WorldScale);
            if(_launcherA)_launcherA.SetActive(false);
            if(_launcherB)_launcherB.SetActive(false);
            RenderTop(_a,_partsA,_basesA,a,0,ref _burstA,ref _burstAgeA);
            RenderTop(_b,_partsB,_basesB,b,1,ref _burstB,ref _burstAgeB);
            if(_surfaceVfx)_surfaceVfx.Observe(_a.position,_b.position,!a.Out&&!a.Burst,!b.Out&&!b.Burst);
            if(_launchIgnitionPending)
            {
                _launchIgnitionPending=false;
                if(!_launchIgnited&&!_presentationPaused&&!ResultInspectionActive&&
                    _stage&&_stage.gameObject.activeInHierarchy&&_cinematics.Phase==ArenaCameraPhase.Battle)
                {
                    _launchIgnited=true;
                    if(!a.Burst&&!a.Out)_effects.LaunchIgnition(_a.position,0,_visualSpecA.Radius*WorldScale);
                    if(!b.Burst&&!b.Out)_effects.LaunchIgnition(_b.position,1,_visualSpecB.Radius*WorldScale);
                }
            }
            if(_launchCuePending)
            {
                // The lab may use custom spawn positions and calls LaunchEffects before
                // its first Render. Anchor to the actual first supplied pose.
                _launchCuePending=false;
                if(_cueA!=null&&_cueA.Line.enabled&&_cueA.Kind==CueKind.Launch)
                { _cueA.Center=new Vector2(_a.position.x,_a.position.z);PoseCue(_cueA); }
                if(_cueB!=null&&_cueB.Line.enabled&&_cueB.Kind==CueKind.Launch)
                { _cueB.Center=new Vector2(_b.position.x,_b.position.z);PoseCue(_cueB); }
            }
            UpdateMarker(_markerA,a,_visualSpecA.Radius,_localSlot==0);
            UpdateMarker(_markerB,b,_visualSpecB.Radius,_localSlot==1);
            ObserveLanding(a,_a,_cueA,_visualSpecA.Radius,ref _landingA);
            ObserveLanding(b,_b,_cueB,_visualSpecB.Radius,ref _landingB);
            var local=_localSlot==0?a:b;
            // The new baseline energy effects have no top-child renderers and
            // therefore cannot expand the existing result-inspection fit bounds.
            bool spinLive=_stage&&_stage.gameObject.activeInHierarchy&&
                _cinematics.Phase==ArenaCameraPhase.Battle&&!_presentationPaused&&!_terminalLab&&
                !ResultInspectionActive&&!_hasReplayTime&&!_replayPaused;
            if(_topMaterials)_topMaterials.Observe(a,b,_localSlot,StaticTopPresentation);
            if(_contactSparks)
            {
                _contactSparks.Observe(0,a,GroundPosition(a),spinLive&&!ReducedMotion);
                _contactSparks.Observe(1,b,GroundPosition(b),spinLive&&!ReducedMotion);
            }
            if(_teamMarkers)
            {
                bool show=!ResultInspectionActive&&_cinematics.Phase!=ArenaCameraPhase.Results;
                _teamMarkers.SetVisibility(show&&_markerA.enabled,show&&_markerB.enabled);
            }
            _effects.RenderSpinMotion(0,_a.position,GroundPosition(a),_visualSpecA.Radius*WorldScale,a.Rotation,a.Rpm*_spinSignA,a.Stability,a.Velocity*WorldScale,a.Grounded,
                _effects.TintForSlot(0),spinLive&&!a.Burst&&!a.Out&&a.Rpm>0,a.HitMomentum,_markerA);
            _effects.RenderSpinMotion(1,_b.position,GroundPosition(b),_visualSpecB.Radius*WorldScale,b.Rotation,b.Rpm*_spinSignB,b.Stability,b.Velocity*WorldScale,b.Grounded,
                _effects.TintForSlot(1),spinLive&&!b.Burst&&!b.Out&&b.Rpm>0,b.HitMomentum,_markerB);
            ObserveSnapshotPair(0,1,a,b,_visualSpecA.Radius,_visualSpecB.Radius,false);
            // Older callers can Render directly after Build before assigning a
            // camera phase. Keep that cosmetic contract while preventing any
            // hidden, paused, inspection or replay render from resurrecting it.
            bool trailLive=_stage&&_stage.gameObject.activeInHierarchy&&!_presentationPaused&&
                !_terminalLab&&!ResultInspectionActive&&!_hasReplayTime&&!_replayPaused&&
                _cinematics.Phase!=ArenaCameraPhase.Results&&_cinematics.Phase!=ArenaCameraPhase.Replay;
            _effects.RenderTrail((_localSlot==0?_a:_b).position,local.Rotation,
                !trailLive||local.Burst||local.Out?0:local.Rpm,_cosmetic);
            if(ResultInspectionActive)UpdateInspection();
        }
        Vector3 GroundPosition(TopState state)
        {
            Vector2 p=state.Position*WorldScale;
            return new Vector3(p.x,SurfaceHeight(p.magnitude),p.y);
        }
        void ObserveLanding(TopState state,Transform root,ContactCue cue,float radius,ref int previous)
        {
            // Count is authoritative. Duplicate snapshots, rewinds and replay scrubs
            // cannot manufacture a contact; a skipped batch yields at most one cue.
            bool landed=state.LandingCount>previous;
            previous=Mathf.Max(previous,state.LandingCount);
            if(_presentationPaused||_terminalLab||_hasReplayTime||_cinematics.Phase==ArenaCameraPhase.Replay||
                _cinematics.Phase==ArenaCameraPhase.Results||state.Burst||state.Out)return;
            if(landed&&state.LandingImpulse>0&&!float.IsInfinity(state.LandingImpulse))
                StartCue(cue,root.position,radius,CueKind.Landing);
        }
        void UpdateMarker(LineRenderer marker,TopState state,float radius,bool local)
        {
            if(!marker)return;
            marker.enabled=!state.Burst&&!state.Out&&state.Rpm>0;
            PoseMarker(marker,state.Position*WorldScale,radius,local);
        }
        void RenderTop(Transform root,Transform[] parts,Vector3[] bases,TopState state,int slot,
            ref bool burst,ref float burstAge)
        {
            Vector2 pos=state.Position*WorldScale;
            root.position=new Vector3(pos.x,SurfaceHeight(pos.magnitude)+.025f+Mathf.Max(0,state.Height)*WorldScale,pos.y);
            root.rotation=Quaternion.Euler(state.Wobble, state.Rotation,0);
            if(state.Burst && !burst)
            {
                // Replay scrubbing must not emit repeated impact flashes.
                if(!_presentationPaused&&!_hasReplayTime&&_cinematics.Phase!=ArenaCameraPhase.Replay&&
                    _cinematics.Phase!=ArenaCameraPhase.Results&&!ResultInspectionActive&&_stage&&_stage.gameObject.activeInHierarchy)
                {
                    if(IndexedPresentation)_effects.Burst(root.position,IndexedTint(slot));
                    else _effects.Burst(root.position,slot);
                }
                burstAge=0;
                burst=true;
            }
            if(state.Burst)
            {
                // Snapshots record the burst flag, not its exact onset time. Use a
                // deterministic separated pose rather than inventing an onset from
                // whatever frame the user first reached during a seek.
                if(_hasReplayTime||_cinematics.Phase==ArenaCameraPhase.Replay||
                    ReducedMotion||ResultInspectionActive||_presentationPaused)burstAge=ArenaCinematicsBurst.Duration;
                ArenaCinematicsBurst.Apply(parts,bases,burstAge,ReducedMotion);
            }
            else if(burst) { ArenaCinematicsBurst.Reset(parts,bases);burst=false;burstAge=0; }
        }
        public void SetVisible(bool visible)
        {
            if(!visible)BindContactSimulation(null);
            if(!visible)SetTestbedViewport(false);
            if(!visible)SetResultViewport(false);
            if(!visible)ClearMatchCinematic();
            if(!visible&&_powerSurge)_powerSurge.Cancel();
            if(!visible)ClearImpactPresentation();
            if(!visible)SetResultInspection(false);
            if(_stage)_stage.gameObject.SetActive(visible);
            if(!visible)
            {
                RestoreAspectViewport();
                if(_effects)_effects.Clear();
                _launchIgnitionPending=false;
                ClearCues();
                _cinematics.ClearShake();
                ClearReplayTime();
            }
        }
        void ReleaseResources(){foreach(var m in _materials) if(m) Destroy(m); _materials.Clear(); foreach(var m in _meshes) if(m) Destroy(m); _meshes.Clear();}
        void OnDestroy(){BindContactSimulation(null);SetTestbedViewport(false);SetResultViewport(false);RestoreAspectViewport();if(_letterboxClear)Destroy(_letterboxClear.gameObject);if(_stage)_stage.gameObject.SetActive(false);ReleaseResources();}
    }
}
