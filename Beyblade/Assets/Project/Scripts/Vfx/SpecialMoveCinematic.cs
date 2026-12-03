using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BeybladeCombat.Vfx
{
    /// <summary>Isolated, skippable cosmetic scene. Never owns match time, camera or input.</summary>
    public sealed class SpecialMoveCinematic : MonoBehaviour
    {
        public const int RenderLayer=29;
        const int LightLayer=4;
        readonly Transform[] _sources=new Transform[2],_copies=new Transform[2];
        readonly float[] _radii=new float[2];
        readonly string[] _blades=new string[2];
        readonly SpiritVariant[] _variants=new SpiritVariant[3];
        readonly Image[] _speedLines=new Image[16];
        SpecialMoveProfile _profile;
        SpiritVariant _variant;
        GameObject _stage,_overlay;
        Camera _camera;
        UniversalAdditionalCameraData _cameraData;
        Light _key,_rim;
        RenderTexture _view;
        SurgeEnergyRig _energy;
        Volume _volume;
        VolumeProfile _ownedVolume;
        RawImage _image;
        RectTransform _viewport;
        RectTransform _panel;
        ArenaPresentation _arena;
        int _layoutWidth,_layoutHeight;
        Rect _layoutSafe;
        bool _layoutTestbed;
        readonly Vector3[] _viewCorners=new Vector3[4];
        Image _flash,_accent;
        CanvasGroup _group;
        Text _headline,_subtitle;
        Font _font;
        bool _ownsProfile,_ownsFallback,_low,_initialized,_ready;
        float _elapsed,_cooldown;
        int _slot,_startedFrame,_pending=-1;
        public bool Active{get;private set;}
        public float Elapsed=>_elapsed;
        public Texture View=>_view;
        public int ActiveSlot=>Active?_slot:-1;
        public int PendingSlot=>_pending;
        public bool Prepared=>_ready;
        public int ActiveRibbonCount=>Active&&_energy?_energy.ActiveRibbonCount:0;
        public int ActiveSpeedLineCount
        {
            get
            {
                int count=0;
                if(Active)foreach(var line in _speedLines)if(line&&line.enabled&&line.color.a>0)count++;
                return count;
            }
        }
        public string VariantName=>_variant?_variant.Name:string.Empty;
        public event Action<SpiritVariant> OnSpecialStart,OnSpecialEnd;

        /// <summary>Cache actual visual roots and catalog IDs; no clone or effect allocation in the collision callback.</summary>
        public void Initialize(Transform a,Transform b,float radiusA,float radiusB,string bladeA,string bladeB)
        {
            _sources[0]=a;_sources[1]=b;_radii[0]=radiusA;_radii[1]=radiusB;_blades[0]=bladeA;_blades[1]=bladeB;
            _profile=Resources.Load<SpecialMoveProfile>("Vfx/SpecialMoveProfile");
            if(!_profile){_profile=ScriptableObject.CreateInstance<SpecialMoveProfile>();_ownsProfile=true;}
            _variants[0]=Resources.Load<SpiritVariant>("Vfx/AstralWings");
            if(!_variants[0]){_variants[0]=ScriptableObject.CreateInstance<SpiritVariant>();_ownsFallback=true;}
            _variants[1]=Resources.Load<SpiritVariant>("Vfx/FirePhoenix");
            _variants[2]=Resources.Load<SpiritVariant>("Vfx/StormDragon");
            _initialized=true;
        }
        public SpiritVariant ResolveVariant(int slot,int variantOverride=-1)
        {
            if(variantOverride>=0&&variantOverride<_variants.Length)return _variants[variantOverride]?_variants[variantOverride]:_variants[0];
            if(slot<0||slot>1)return null;
            for(int i=1;i<_variants.Length;i++)if(_variants[i]&&_variants[i].Matches(_blades[slot]))return _variants[i];
            return _variants[0];
        }
        /// <summary>Called by the existing authoritative impact path; defer presentation creation until LateUpdate.</summary>
        public void ObserveImpact(float impulse,bool wall,int slot)
        {
            if(!_initialized||Active||_pending>=0||_cooldown>0||slot<0||slot>1||!_profile.Accepts(impulse,wall))return;
            _pending=slot;
        }
        /// <summary>Prewarm the isolated studio outside the collision callback, without activating its camera or UI.</summary>
        public bool Prepare()=>_initialized&&EnsureStage();
        /// <summary>Manual preview does not create gameplay events or rewards.</summary>
        public bool Begin(int slot,int variantOverride=-1,bool low=false)
        {
            if(!_initialized||Active||!isActiveAndEnabled||slot<0||slot>1||!_sources[slot])return false;
            var variant=ResolveVariant(slot,variantOverride);if(!variant)return false;
            if(!_ready)return false;
            _slot=slot;_variant=variant;_low=low||_profile.LowDetail;_elapsed=0;_pending=-1;_startedFrame=Time.frameCount;
            _cooldown=_profile.Cooldown;
            // Reuse the render-only copies and one render target for every surge.
            _copies[0].gameObject.SetActive(slot==0);_copies[1].gameObject.SetActive(slot==1);
            _copies[slot].localRotation=Quaternion.identity;
            _stage.SetActive(true);_camera.enabled=true;_overlay.SetActive(true);_image.texture=_view;
            _headline.text="POWER SURGE  /  "+variant.Name.ToUpperInvariant();
            _accent.color=variant.Secondary;_rim.color=variant.Primary;
            Active=true;RefreshOverlayLayout();Canvas.ForceUpdateCanvases();ResizeView();Pose();Publish(OnSpecialStart);return true;
        }
        bool EnsureStage()
        {
            if(_stage)return _ready;
            _stage=new GameObject("Isolated Power Surge studio");_stage.layer=RenderLayer;_stage.transform.SetParent(transform,false);
            // Spatial isolation in addition to the private render layer: live
            // cameras keep their exact existing culling and transform state.
            _stage.transform.position=new Vector3(10000,0,0);_stage.SetActive(false);
            for(int i=0;i<2;i++)
            {
                var root=Node("Render-only top "+i,_stage.transform);_copies[i]=root;
                if(_sources[i])CopyGeometry(_sources[i],root);
                float scale=.49f/Mathf.Max(.05f,_radii[i]);root.localScale=Vector3.one*scale;root.localPosition=Vector3.up*.035f;
            }
            var effect=Node("Surge effect pool",_stage.transform);_energy=effect.gameObject.AddComponent<SurgeEnergyRig>();_energy.Initialize();
            if(!_energy.Ready)return false;
            var cameraRoot=Node("Private cinematic camera",_stage.transform);_camera=cameraRoot.gameObject.AddComponent<Camera>();
            _camera.enabled=false;_camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=Color.black;
            _camera.cullingMask=1<<RenderLayer;_camera.nearClipPlane=.06f;_camera.farClipPlane=20f;_camera.allowHDR=true;_camera.allowMSAA=false;
            _camera.fieldOfView=42;_camera.aspect=16f/9f;_camera.depth=-20;
            _view=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32){name="Power Surge isolated output",filterMode=FilterMode.Bilinear};
            if(!_view.Create())return false;_camera.targetTexture=_view;
            _cameraData=_camera.GetUniversalAdditionalCameraData();_cameraData.renderPostProcessing=true;_cameraData.volumeLayerMask=1<<RenderLayer;
            _cameraData.requiresDepthOption=CameraOverrideOption.Off;_cameraData.requiresColorOption=CameraOverrideOption.Off;
            _cameraData.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
            var volumeNode=Node("Private cinematic volume",_stage.transform);_volume=volumeNode.gameObject.AddComponent<Volume>();
            _volume.isGlobal=true;_volume.priority=200;_volume.weight=1;
            var authored=Resources.Load<VolumeProfile>("Vfx/CinematicVolume");if(!authored)_ownedVolume=VfxVolumeProfiles.Create(VfxRenderProfile.Cinematic);
            _volume.sharedProfile=authored?authored:_ownedVolume;
            _key=Spot("Focused white key",new Vector3(-1.1f,2.3f,-1.6f),new Color(.82f,.92f,1),5.5f,43f);
            _rim=Spot("Element rim",new Vector3(1.1f,1.6f,.8f),Color.cyan,3.8f,57f);
            CreateOverlay();_ready=true;return true;
        }
        static Transform Node(string name,Transform parent)
        {var g=new GameObject(name);g.layer=RenderLayer;g.transform.SetParent(parent,false);return g.transform;}
        static void CopyGeometry(Transform source,Transform destination)
        {
            var filter=source.GetComponent<MeshFilter>();var renderer=source.GetComponent<MeshRenderer>();
            if(filter&&renderer&&filter.sharedMesh)
            {
                var f=destination.gameObject.AddComponent<MeshFilter>();f.sharedMesh=filter.sharedMesh;
                var r=destination.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=renderer.sharedMaterials;
                r.renderingLayerMask=LightLayer;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            foreach(Transform child in source)
            {
                var clone=Node(child.name,destination);clone.localPosition=child.localPosition;clone.localRotation=child.localRotation;clone.localScale=child.localScale;
                CopyGeometry(child,clone);
            }
        }
        Light Spot(string name,Vector3 p,Color color,float intensity,float angle)
        {
            var n=Node(name,_stage.transform);n.localPosition=p;n.localRotation=Quaternion.LookRotation(Vector3.up*.16f-p);
            var l=n.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.color=color;l.intensity=intensity;l.range=6;l.spotAngle=angle;
            l.shadows=LightShadows.None;l.cullingMask=1<<RenderLayer;l.renderingLayerMask=LightLayer;l.GetUniversalAdditionalLightData().renderingLayers=LightLayer;return l;
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max,Vector2 offsetMin,Vector2 offsetMax)
        {
            var g=new GameObject(name,typeof(RectTransform));g.layer=5;var r=(RectTransform)g.transform;r.SetParent(parent,false);
            r.anchorMin=min;r.anchorMax=max;r.offsetMin=offsetMin;r.offsetMax=offsetMax;return r;
        }
        Image Fill(string name,Transform parent,Vector2 min,Vector2 max,Color color)
        {var r=Rect(name,parent,min,max,Vector2.zero,Vector2.zero);var i=r.gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=false;return i;}
        Text Label(string name,Transform parent,Vector2 min,Vector2 max,int size,FontStyle style,TextAnchor alignment,Color color)
        {
            var r=Rect(name,parent,min,max,new Vector2(14,0),new Vector2(-14,0));var text=r.gameObject.AddComponent<Text>();text.font=_font;text.fontSize=size;
            text.fontStyle=style;text.alignment=alignment;text.color=color;text.raycastTarget=false;text.resizeTextForBestFit=false;return text;
        }
        void CreateOverlay()
        {
            _font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _overlay=new GameObject("Power Surge noninteractive overlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
            _overlay.layer=5;_overlay.transform.SetParent(transform,false);var canvas=_overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=950;
            var scaler=_overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scaler.scaleFactor=1;
            _group=_overlay.GetComponent<CanvasGroup>();_group.interactable=false;_group.blocksRaycasts=false;
            // Reserve the expanded 125% battle HUD bands above and below the
            // inset. The cinematic remains skippable and never covers controls.
            var panel=Rect("Cinematic frame",_overlay.transform,new Vector2(.16f,.325f),new Vector2(.84f,.735f),Vector2.zero,Vector2.zero);
            _panel=panel;
            _arena=GetComponentInParent<ArenaPresentation>();
            Fill("Frame",panel,Vector2.zero,Vector2.one,new Color(.03f,.06f,.1f,.98f));
            _accent=Fill("Element rail",panel,new Vector2(0,.985f),Vector2.one,Color.cyan);
            var viewport=Rect("Black studio view",panel,new Vector2(.008f,.09f),new Vector2(.992f,.90f),Vector2.zero,Vector2.zero);
            _viewport=viewport;
            viewport.gameObject.AddComponent<RectMask2D>();
            Fill("View background",viewport,Vector2.zero,Vector2.one,Color.black);
            var imageRect=Rect("Isolated camera output",viewport,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _image=imageRect.gameObject.AddComponent<RawImage>();_image.raycastTarget=false;
            for(int i=0;i<_speedLines.Length;i++)
            {var line=Fill("Speed streak "+i,viewport,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Color.clear);line.rectTransform.sizeDelta=new Vector2(145,2.5f);_speedLines[i]=line;}
            _flash=Fill("Single local flash",viewport,Vector2.zero,Vector2.one,Color.clear);
            _headline=Label("Surge title",panel,new Vector2(.01f,.90f),new Vector2(.99f,.98f),28,FontStyle.Bold,TextAnchor.MiddleLeft,Color.white);
            _subtitle=Label("Skip hint",panel,new Vector2(.01f,.008f),new Vector2(.99f,.085f),19,FontStyle.Normal,TextAnchor.MiddleLeft,new Color(.65f,.8f,.9f));
            _overlay.SetActive(false);
        }
        /// <summary>Advance only the cosmetic clock; input skips without consuming the game's input.</summary>
        public void Tick(float dt,bool allow)
        {
            if(!allow){Cancel();return;}if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)return;
            _cooldown=Mathf.Max(0,_cooldown-dt);
            if(!_ready&&!Prepare())return;
            if(!Active&&_pending>=0){int slot=_pending;_pending=-1;Begin(slot);return;}
            if(!Active)return;
            if(Time.frameCount!=_startedFrame&&SkipPressed()){Cancel();return;}
            Advance(dt);
        }
        /// <summary>Deterministic presentation clock used by controlled previews and native tests.</summary>
        public void Advance(float dt)
        {
            if(!Active||float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)return;
            _elapsed=Mathf.Min(_profile.Duration,_elapsed+dt);
            if(_elapsed>=_profile.Duration){Cancel();return;}
            if(RefreshOverlayLayout())Canvas.ForceUpdateCanvases();
            ResizeView();Pose();
        }

        // Reserve real pixel-height title/hint rows. In the testbed stay wholly
        // inside the arena pane, not over the independent scrollable controls.
        // Cap the actual rendered inset so extreme wide outputs don't produce
        // a mostly empty seven-to-one cinematic.
        bool RefreshOverlayLayout()
        {
            int width=Mathf.Max(1,Screen.width),height=Mathf.Max(1,Screen.height);
            Rect safe=DisplayOptions.SafeAreaAnchors(Screen.safeArea,width,height);
            bool testbed=_arena&&_arena.TestbedViewportActive;
            if(width==_layoutWidth&&height==_layoutHeight&&safe==_layoutSafe&&testbed==_layoutTestbed)return false;
            _layoutWidth=width;_layoutHeight=height;_layoutSafe=safe;_layoutTestbed=testbed;
            Rect pixels=DisplayOptions.CentralSafeArea(new Rect(safe.x*width,safe.y*height,safe.width*width,safe.height*height),2f);
            Rect available=pixels;
            if(testbed)
            {
                ArenaAspect.TestbedLayout(pixels,width,height,out Rect camera,out _);
                available=new Rect(camera.x*width,camera.y*height,camera.width*width,camera.height*height);
            }
            float panelHeight=available.height*(testbed?.74f:.41f);
            int titleSize=Mathf.Max(15,Mathf.RoundToInt(28*pixels.height/1080f));
            int hintSize=Mathf.Max(12,Mathf.RoundToInt(19*pixels.height/1080f));
            float titleHeight=Mathf.Max(25,titleSize*1.55f),hintHeight=Mathf.Max(22,hintSize*1.55f);
            float viewHeight=Mathf.Max(1,panelHeight-titleHeight-hintHeight-4);
            float panelWidth=Mathf.Min(available.width*(testbed?.94f:.68f),viewHeight*2.4f/.984f);
            float centerY=available.y+available.height*(testbed?.50f:.53f);
            _panel.anchorMin=new Vector2((available.center.x-panelWidth*.5f)/width,(centerY-panelHeight*.5f)/height);
            _panel.anchorMax=new Vector2((available.center.x+panelWidth*.5f)/width,(centerY+panelHeight*.5f)/height);
            _panel.offsetMin=_panel.offsetMax=Vector2.zero;
            _headline.fontSize=titleSize;_subtitle.fontSize=hintSize;
            // At compact width, retain readable text and shorten only the
            // explanatory wording; never remove the skip affordance.
            _subtitle.text=panelWidth<430?"COSMETIC • ANY INPUT TO SKIP":"COSMETIC VIEW  •  ANY INPUT TO SKIP";
            _headline.rectTransform.anchorMin=new Vector2(.01f,1-titleHeight/panelHeight);
            _headline.rectTransform.anchorMax=new Vector2(.99f,.995f);
            _subtitle.rectTransform.anchorMin=new Vector2(.01f,0);
            _subtitle.rectTransform.anchorMax=new Vector2(.99f,hintHeight/panelHeight);
            _viewport.anchorMin=new Vector2(.008f,(hintHeight+2)/panelHeight);
            _viewport.anchorMax=new Vector2(.992f,1-(titleHeight+2)/panelHeight);
            return true;
        }

        // Match the actual inset instead of stretching a fixed 960x540 image.
        // Retain its identity; URP owns the post buffers for this camera.
        void ResizeView()
        {
            if(!_viewport||!_view)return;
            _viewport.GetWorldCorners(_viewCorners);
            int width=Mathf.RoundToInt(Vector3.Distance(_viewCorners[0],_viewCorners[3]));
            int height=Mathf.RoundToInt(Vector3.Distance(_viewCorners[0],_viewCorners[1]));
            if(width<=1||height<=1)return;
            float scale=VfxQualitySettings.Scale(.667f,.833f,1f,1f);
            int cap=Mathf.Max(1,Mathf.Min(4096,SystemInfo.maxTextureSize));
            scale=Mathf.Min(scale,cap/(float)Mathf.Max(width,height));
            width=Mathf.Max(1,Mathf.RoundToInt(width*scale));
            height=Mathf.Max(1,Mathf.RoundToInt(height*scale));
            if(_view.IsCreated()&&_view.width==width&&_view.height==height)return;
            _view.Release();_view.width=width;_view.height=height;_view.Create();
            _camera.aspect=width/(float)height;
        }
        static bool SkipPressed()
        {
            var k=Keyboard.current;var m=Mouse.current;var g=Gamepad.current;
            return (k!=null&&k.anyKey.wasPressedThisFrame)||(m!=null&&(m.leftButton.wasPressedThisFrame||m.rightButton.wasPressedThisFrame))||
                (g!=null&&(g.buttonSouth.wasPressedThisFrame||g.buttonNorth.wasPressedThisFrame||g.buttonEast.wasPressedThisFrame||g.buttonWest.wasPressedThisFrame||g.startButton.wasPressedThisFrame));
        }
        void Pose()
        {
            float t=_elapsed;float charge=SpecialMoveProfile.Progress(t,_profile.SetupEnd,_profile.ChargeEnd);
            float reveal=SpecialMoveProfile.Progress(t,_profile.RevealStart,_profile.ReleaseStart),release=SpecialMoveProfile.Progress(t,_profile.ReleaseStart,_profile.Duration);
            bool minimum=VfxQualitySettings.Tier==VfxQualityTier.Low;
            bool post=VfxQualitySettings.PostFxEnabled&&!minimum;
            _cameraData.renderPostProcessing=post;
            _cameraData.antialiasing=post?AntialiasingMode.FastApproximateAntialiasing:AntialiasingMode.None;
            _rim.enabled=!minimum;
            _energy.Pose(t,_profile,_variant,_low);
            _copies[_slot].localRotation=Quaternion.Euler(0,t*360f*(.5f+charge),0);
            float rise=SpecialMoveProfile.Progress(t,_profile.SetupEnd,_profile.ChargeEnd);
            float cameraRise=Mathf.SmoothStep(0,1,rise);
            float revealApproach=Mathf.SmoothStep(0,1,SpecialMoveProfile.Progress(t,_profile.RevealStart,_profile.RevealStart+.38f));
            Vector3 p=new Vector3(Mathf.Sin(t*.9f)*.18f,Mathf.Lerp(1.65f,2.4f,cameraRise)-revealApproach*.22f,Mathf.Lerp(-3.0f,-6.3f,cameraRise)+revealApproach*.75f+reveal*.15f);
            Vector3 focus=new Vector3(0,Mathf.Lerp(.45f,1.75f,cameraRise)-revealApproach*.19f,0);
            float baselineFov=Mathf.Lerp(37,43,cameraRise)+revealApproach*1.5f-reveal*.5f;
            float fittedFov=ArenaAspect.VerticalFov(baselineFov,_camera.aspect);
            // A horizontal FOV cap must not crop the authored vertical reveal.
            float pullback=Mathf.Max(1,Mathf.Tan(baselineFov*.5f*Mathf.Deg2Rad)/Mathf.Tan(fittedFov*.5f*Mathf.Deg2Rad));
            p=focus+(p-focus)*pullback;
            _camera.transform.localPosition=p;_camera.transform.localRotation=Quaternion.LookRotation(focus-p);
            _camera.fieldOfView=fittedFov;
            _key.intensity=5.5f+charge*2f;_rim.intensity=3.8f+reveal*3f;
            _volume.weight=post?(_low?.55f:Mathf.Lerp(.4f,1f,Mathf.Clamp01(t/Mathf.Max(.01f,_profile.SetupEnd)))):0;
            _group.alpha=Mathf.Min(Mathf.Clamp01(t/.12f),1-release);
            // One local white-to-element flash, not a strobing full-screen effect.
            float flash=_low||minimum?0:Mathf.Max(0,1-Mathf.Abs(t-(_profile.EruptionEnd+.045f))/.065f)*.82f;
            _flash.color=Color.Lerp(Color.white,_variant.Secondary,Mathf.Clamp01((t-_profile.EruptionEnd)/.11f));_flash.canvasRenderer.SetAlpha(flash);
            int speedBudget=_low?0:VfxQualitySettings.Budget(0,8,16,16);
            for(int i=0;i<_speedLines.Length;i++)
            {
                var line=_speedLines[i];line.enabled=i<speedBudget;if(!line.enabled)continue;
                float a=i*2.399963f;float r=.68f+Mathf.Repeat(t*2+i*.17f,1)*.26f;
                var rect=line.rectTransform;Vector2 direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                // A circular radial motion in UI units, even inside a very wide or tall inset.
                Vector2 size=_viewport.rect.size;
                float radius=Mathf.Min(size.x,size.y)*r*.5f;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=direction*radius;
                float lineScale=Mathf.Clamp(_layoutHeight/1080f,.5f,2f);
                rect.localRotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg);rect.sizeDelta=new Vector2(75+130*reveal,2.5f)*lineScale;
                Color c=_variant.Secondary;c.a=reveal*(1-release)*.44f;line.color=c;
            }
        }
        /// <summary>Cancel the overlay, private camera and all transients immediately.</summary>
        public void Cancel()
        {
            _pending=-1;if(!Active)return;Active=false;
            if(_camera)_camera.enabled=false;if(_energy)_energy.Clear();if(_overlay)_overlay.SetActive(false);if(_stage)_stage.SetActive(false);
            Publish(OnSpecialEnd);_elapsed=0;
        }
        void Publish(Action<SpiritVariant> handler)
        {if(handler==null)return;foreach(Action<SpiritVariant> action in handler.GetInvocationList())try{action(_variant);}catch(Exception ex){Debug.LogWarning("Power Surge audio hook: "+ex.Message);}}
        void OnDisable()=>Cancel();
        void OnDestroy()
        {
            Cancel();if(_camera)_camera.targetTexture=null;if(_view){_view.Release();Destroy(_view);}
            if(_energy)_energy.ReleaseResources();
            if(_stage)Destroy(_stage);if(_overlay)Destroy(_overlay);
            if(_ownedVolume){foreach(var c in _ownedVolume.components)if(c)Destroy(c);Destroy(_ownedVolume);}
            if(_ownsProfile&&_profile)Destroy(_profile);if(_ownsFallback&&_variants[0])Destroy(_variants[0]);
        }
    }
}
