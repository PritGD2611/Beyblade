using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat.Vfx
{
    /// <summary>Optional, fixed-capacity visual feedback for observed live contacts. No input or simulation authority.</summary>
    public sealed class ImpactHudFeedback : MonoBehaviour
    {
        static readonly Color Cool=new Color(.36f,.88f,1f),Warm=new Color(1f,.68f,.29f),Neutral=new Color(.84f,.94f,1f);
        GameObject _overlay;
        RectTransform _tag;
        Image _tagBackground,_accent;
        Text _text;
        CanvasGroup _tagGroup;
        readonly Image[,] _edge=new Image[2,2];
        ImpactHudFeedbackProfile _profile;
        ImpactVfxProfile _contactProfile;
        bool _ownsProfile,_ownsContactProfile,_enabled=true,_reduced,_contrast,_wall;
        ImpactTier _tier;
        int _slot;
        float _age,_cooldown,_edgeAlpha;

        public bool Enabled {get=>_enabled;set=>SetEnabled(value);}
        public bool Active=>_overlay&&_overlay.activeSelf;
        public string Label=>Active?_text.text:string.Empty;
        public int ActiveSlot=>Active?_slot:-1;

        /// <summary>Create a single reusable tag and two short edge accents per side.</summary>
        public void Initialize()
        {
            if(_overlay)return;
            _profile=Resources.Load<ImpactHudFeedbackProfile>("Vfx/ImpactHudFeedbackProfile");
            if(!_profile){_profile=ScriptableObject.CreateInstance<ImpactHudFeedbackProfile>();_ownsProfile=true;}
            _contactProfile=Resources.Load<ImpactVfxProfile>("Vfx/ImpactVfxProfile");
            if(!_contactProfile){_contactProfile=ScriptableObject.CreateInstance<ImpactVfxProfile>();_ownsContactProfile=true;}
            _overlay=new GameObject("Impact HUD noninteractive overlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
            _overlay.layer=5;_overlay.transform.SetParent(transform,false);
            var canvas=_overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=105;
            var scaler=_overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var group=_overlay.GetComponent<CanvasGroup>();group.interactable=false;group.blocksRaycasts=false;
            // Only the middle side margins: even the 125% HUD occupies the
            // upper/lower bands. These are not full-screen flash graphics.
            for(int side=0;side<2;side++)
            {
                bool right=side==1;
                _edge[side,0]=Fill(right?"Right edge core":"Left edge core",_overlay.transform,
                    new Vector2(right?.996f:0,.46f),new Vector2(right?1:.004f,.59f),Color.clear);
                _edge[side,1]=Fill(right?"Right edge feather":"Left edge feather",_overlay.transform,
                    new Vector2(right?.990f:.004f,.475f),new Vector2(right?.996f:.010f,.575f),Color.clear);
            }
            _tag=Region("Impact tag",_overlay.transform,new Vector2(.025f,.505f),new Vector2(.17f,.555f));
            _tagGroup=_tag.gameObject.AddComponent<CanvasGroup>();_tagGroup.interactable=false;_tagGroup.blocksRaycasts=false;
            _tagBackground=Fill("Tag backing",_tag,Vector2.zero,Vector2.one,new Color(.025f,.045f,.07f,.92f));
            _accent=Fill("Tag accent",_tag,new Vector2(0,0),new Vector2(.025f,1),Neutral);
            _text=Region("Impact label",_tag,new Vector2(.06f,.07f),new Vector2(.96f,.93f)).gameObject.AddComponent<Text>();
            _text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");_text.fontStyle=FontStyle.Bold;
            _text.fontSize=23;_text.resizeTextForBestFit=true;_text.resizeTextMinSize=12;_text.resizeTextMaxSize=23;
            _text.alignment=TextAnchor.MiddleCenter;_text.raycastTarget=false;_text.supportRichText=false;
            _overlay.SetActive(false);
        }
        static RectTransform Region(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;
        }
        static Image Fill(string name,Transform parent,Vector2 min,Vector2 max,Color color)
        {
            var image=Region(name,parent,min,max).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }

        /// <summary>Observe a measured contact; slot is local-relative (0=local/left, 1=rival/right). No damage is inferred.</summary>
        public void Observe(float impulse,bool wall,int slot)
        {
            if(!_enabled||_reduced||!isActiveAndEnabled||slot<0||slot>1)return;
            Initialize();
            ImpactTier tier=_contactProfile.Classify(impulse);
            if(tier!=ImpactTier.Medium&&tier!=ImpactTier.Heavy)return;
            if(_cooldown>0)
            {
                // Upgrade a visible medium label once for a stronger real hit,
                // without restarting its clock or producing another edge flash.
                if(Active&&_tier==ImpactTier.Medium&&tier==ImpactTier.Heavy)
                {_tier=tier;_text.text="CRITICAL";}
                return;
            }
            _tier=tier;_slot=slot;_wall=wall;_age=0;_cooldown=_profile.Cooldown;
            _edgeAlpha=_profile.EdgeAlpha(tier);
            _text.text=tier==ImpactTier.Heavy?"CRITICAL":"IMPACT";
            _tag.anchorMin=new Vector2(slot==0?.025f:.83f,.505f);
            _tag.anchorMax=new Vector2(slot==0?.17f:.975f,.555f);
            _tag.offsetMin=_tag.offsetMax=Vector2.zero;
            _overlay.SetActive(true);Pose();
        }

        /// <summary>Advance only visual time. Reduced motion suppresses the overlay entirely.</summary>
        public void Tick(float dt,bool reduced,bool highContrast)
        {
            _contrast=highContrast;
            if(reduced||!_enabled){_reduced=reduced;Clear();return;}
            _reduced=false;
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)return;
            _cooldown=Mathf.Max(0,_cooldown-dt);
            if(!Active)return;
            _age+=dt;
            if(_age>=_profile.TagLife){_overlay.SetActive(false);return;}
            Pose();
        }
        void Pose()
        {
            Color tint=_contrast?Color.white:_wall?(_slot==0?Cool:Warm):Neutral;
            _text.color=tint;_accent.color=tint;
            _tagBackground.color=_contrast?Color.black:new Color(.025f,.045f,.07f,.92f);
            _tagGroup.alpha=Mathf.Clamp01((_profile.TagLife-_age)/.16f);
            float alpha=_edgeAlpha*Mathf.Clamp01(1-_age/_profile.EdgeLife);
            if(_contrast)alpha=Mathf.Min(alpha,.16f);
            for(int side=0;side<2;side++)
            {
                Color c=tint;c.a=_wall&&side!=_slot?0:alpha;
                _edge[side,0].color=c;c.a*=.35f;_edge[side,1].color=c;
            }
        }
        /// <summary>Apply the session preference and immediately hide when disabled.</summary>
        public void SetEnabled(bool enabled)
        {_enabled=enabled;if(!enabled)Clear();}
        /// <summary>Discard current feedback and reset its presentation cooldown.</summary>
        public void Clear()
        {_age=_cooldown=0;_tier=ImpactTier.None;if(_overlay)_overlay.SetActive(false);}
        void OnDisable()=>Clear();
        void OnDestroy()
        {
            if(_ownsProfile&&_profile)Destroy(_profile);
            if(_ownsContactProfile&&_contactProfile)Destroy(_contactProfile);
        }
    }
}
