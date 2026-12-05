using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat.Vfx
{
    /// <summary>Read-only match announcements driven exclusively by the presentation owner.</summary>
    public sealed class MatchCinematicBanner : MonoBehaviour
    {
        static readonly Color Cool=new Color(.35f,.90f,1f), Warm=new Color(1f,.69f,.27f);
        static readonly Color Neutral=new Color(.85f,.92f,1f);
        GameObject _overlay;
        RectTransform _panel;
        CanvasGroup _group;
        Image _left,_right;
        Text _headline,_detail;
        Font _font;
        bool _hasPhase,_reduced;
        ArenaCameraPhase _phase;
        int _localSlot,_winner;
        FinishReason _reason;
        float _age,_life;
        int _layoutWidth,_layoutHeight;
        Rect _layoutSafe;
        bool _layoutEdge,_layoutBattle;
        public bool Active=>_overlay&&_overlay.activeSelf;
        public string Headline=>Active?_headline.text:string.Empty;
        public string Detail=>Active?_detail.text:string.Empty;

        /// <summary>Reserve the actual GO strip throughout Battle, even after its
        /// cosmetic expiry, so reduced-motion framing does not jump.</summary>
        public bool TryGetBattleReservedScreenBounds(out Rect screenPixels)
        {
            screenPixels=default;
            if(!_hasPhase||_phase!=ArenaCameraPhase.Battle||!_panel)return false;
            RefreshLayout();
            var size=new Vector2(_layoutWidth,_layoutHeight);
            Vector2 min=Vector2.Scale(_panel.anchorMin,size);
            Vector2 max=Vector2.Scale(_panel.anchorMax,size);
            screenPixels=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            return screenPixels.width>0&&screenPixels.height>0;
        }

        /// <summary>Allocate the overlay once; all announcements reuse the same graphics.</summary>
        public void Initialize()
        {
            if(_overlay)return;
            _font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _overlay=new GameObject("Match cinematic noninteractive overlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
            _overlay.layer=5;_overlay.transform.SetParent(transform,false);
            var canvas=_overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=110;
            var scaler=_overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor=1;
            _group=_overlay.GetComponent<CanvasGroup>();_group.interactable=false;_group.blocksRaycasts=false;
            _panel=Region("Announcement",_overlay.transform,new Vector2(.36f,.58f),new Vector2(.64f,.66f));
            Fill("Frame",_panel,Vector2.zero,Vector2.one,new Color(.018f,.035f,.062f,.94f));
            Fill("Inset",_panel,new Vector2(.013f,.07f),new Vector2(.987f,.93f),new Color(.045f,.08f,.12f,.91f));
            _left=Fill("Left accent",_panel,Vector2.zero,new Vector2(.012f,1),Cool);
            _right=Fill("Right accent",_panel,new Vector2(.988f,0),Vector2.one,Warm);
            _headline=Label("Announcement headline",_panel,36,FontStyle.Bold);
            _detail=Label("Announcement detail",_panel,22,FontStyle.Normal);
            _overlay.SetActive(false);
        }

        static RectTransform Region(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;
            return rect;
        }
        static Image Fill(string name,Transform parent,Vector2 min,Vector2 max,Color color)
        {
            var image=Region(name,parent,min,max).gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=false;return image;
        }
        Text Label(string name,Transform parent,int size,FontStyle style)
        {
            var text=Region(name,parent,Vector2.zero,Vector2.one).gameObject.AddComponent<Text>();
            text.font=_font;text.fontStyle=style;text.fontSize=size;text.alignment=TextAnchor.MiddleCenter;
            text.resizeTextForBestFit=false;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
            text.raycastTarget=false;text.supportRichText=false;return text;
        }
        static void Bounds(RectTransform rect,Vector2 min,Vector2 max)
        {
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;
        }

        // Size the actual text rows in physical pixels. A geometric-mean
        // canvas scale made these height-limited rows too small at 32:9 and
        // shrank the detail below readable size at 720p/576p.
        void RefreshLayout()
        {
            int width=Mathf.Max(1,Screen.width),height=Mathf.Max(1,Screen.height);
            Rect safe=DisplayOptions.SafeAreaAnchors(Screen.safeArea,width,height);
            bool edge=_phase==ArenaCameraPhase.Intro||_phase==ArenaCameraPhase.Results;
            bool battle=_phase==ArenaCameraPhase.Battle;
            if(width==_layoutWidth&&height==_layoutHeight&&safe==_layoutSafe&&edge==_layoutEdge&&battle==_layoutBattle)return;
            _layoutWidth=width;_layoutHeight=height;_layoutSafe=safe;_layoutEdge=edge;_layoutBattle=battle;
            var pixels=new Rect(safe.x*width,safe.y*height,safe.width*width,safe.height*height);
            pixels=DisplayOptions.CentralSafeArea(pixels,2f);
            float aspect=pixels.width/pixels.height;
            float fraction=edge?(aspect<1.5f?.78f:.48f):(aspect<1.5f?.64f:.30f);
            float panelWidth=pixels.width*fraction;
            float panelHeight=edge?Mathf.Max(28,pixels.height*.048f):Mathf.Max(64,pixels.height*.09f);
            float centerY=edge?pixels.yMax-panelHeight*.5f-Mathf.Max(2,pixels.height*.007f):
                pixels.y+pixels.height*.625f;
            if(battle)
            {
                // Between the duel/roster side cards and below both the clock
                // and indexed remaining strip. Reserve for 125% HUD scale,
                // using the same scale cap as GameHud; no playfield-wide banner.
                float baseline=Mathf.Max(.75f,Mathf.Sqrt(pixels.width/1920f*(pixels.height/1080f)));
                float scale=Mathf.Min(baseline*1.25f,Mathf.Min(pixels.width/1000f,pixels.height/720f));
                panelWidth=pixels.width*.24f;
                panelHeight=Mathf.Max(30,44*scale);
                centerY=pixels.yMax-132*scale-panelHeight*.5f;
            }
            Bounds(_panel,new Vector2((pixels.center.x-panelWidth*.5f)/width,(centerY-panelHeight*.5f)/height),
                new Vector2((pixels.center.x+panelWidth*.5f)/width,(centerY+panelHeight*.5f)/height));
            if(battle)
            {
                Bounds(_headline.rectTransform,new Vector2(.035f,.08f),new Vector2(.31f,.92f));
                Bounds(_detail.rectTransform,new Vector2(.33f,.08f),new Vector2(.965f,.92f));
            }
            else if(edge)
            {
                Bounds(_headline.rectTransform,new Vector2(.035f,.08f),new Vector2(.51f,.92f));
                Bounds(_detail.rectTransform,new Vector2(.52f,.08f),new Vector2(.965f,.92f));
            }
            else
            {
                Bounds(_headline.rectTransform,new Vector2(.035f,.40f),new Vector2(.965f,.96f));
                Bounds(_detail.rectTransform,new Vector2(.035f,.04f),new Vector2(.965f,.39f));
            }
            float headlineHeight=panelHeight*(edge||battle?.84f:.56f);
            float detailHeight=panelHeight*(edge||battle?.84f:.35f);
            _headline.fontSize=Mathf.Max(12,Mathf.FloorToInt(Mathf.Min(36*pixels.height/1080f,headlineHeight/1.45f)));
            _detail.fontSize=Mathf.Max(12,Mathf.FloorToInt(Mathf.Min(22*pixels.height/1080f,detailHeight/1.45f)));
        }

        /// <summary>Announce an actual phase; callers must supply Battle only on a real launch and Results only for an authoritative finish.</summary>
        public void SetPhase(ArenaCameraPhase phase,int localSlot,int winner,FinishReason reason,bool reduced)
        {
            Initialize();
            if(phase==ArenaCameraPhase.Replay){Clear();return;}
            if(phase==ArenaCameraPhase.Results&&(reason==FinishReason.None||winner< -1||winner>1))
            {Clear();return;}
            if(phase!=ArenaCameraPhase.Intro&&phase!=ArenaCameraPhase.Launch&&phase!=ArenaCameraPhase.Battle&&phase!=ArenaCameraPhase.Results)
            {Clear();return;}
            if(_hasPhase&&_phase==phase&&_localSlot==localSlot&&_winner==winner&&_reason==reason)
            {
                _reduced=reduced;if(Active&&reduced)_group.alpha=1;
                return;
            }
            _hasPhase=true;_phase=phase;_localSlot=localSlot;_winner=winner;_reason=reason;_reduced=reduced;_age=0;
            Color tint=Neutral;
            switch(phase)
            {
                case ArenaCameraPhase.Intro:
                    _headline.text="MATCH INTRO";_detail.text="TOPS READY";_life=1.6f;break;
                case ArenaCameraPhase.Launch:
                    _headline.text="READY";_detail.text="PREPARE YOUR LAUNCH";_life=1.25f;tint=Cool;break;
                case ArenaCameraPhase.Battle:
                    _headline.text="GO!";_detail.text="MATCH LIVE";_life=.85f;tint=Cool;break;
                default:
                    bool draw=winner<0||reason==FinishReason.Draw;
                    _headline.text=draw?"DRAW":winner==localSlot?"VICTORY":"DEFEAT";
                    _detail.text=ReasonLabel(reason);_life=2.2f;
                    tint=draw?Neutral:winner==localSlot?Cool:Warm;break;
            }
            _headline.color=tint;_detail.color=Neutral;
            _left.color=phase==ArenaCameraPhase.Intro?Cool:tint;
            _right.color=phase==ArenaCameraPhase.Intro?Warm:tint;
            _group.alpha=reduced?1:.82f;
            _overlay.SetActive(true);
            RefreshLayout();
        }
        static string ReasonLabel(FinishReason reason)
        {
            switch(reason)
            {
                case FinishReason.SpinOut:return "SPIN OUT";
                case FinishReason.RingOut:return "RING OUT";
                case FinishReason.Burst:return "BURST FINISH";
                case FinishReason.Timeout:return "TIME LIMIT";
                case FinishReason.Draw:return "MATCH DRAWN";
                default:return "MATCH FINISHED";
            }
        }
        /// <summary>Advance the cosmetic timer only; does not alter gameplay time or input.</summary>
        public void Tick(float dt)
        {
            if(!Active)return;
            RefreshLayout();
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<=0)return;
            _age+=dt;
            if(_age>=_life){_overlay.SetActive(false);return;}
            _group.alpha=_reduced?1:Mathf.Min(Mathf.Lerp(.82f,1,Mathf.Clamp01(_age/.10f)),Mathf.Clamp01((_life-_age)/.18f));
        }
        /// <summary>Hide immediately and forget the previous phase for a new match.</summary>
        public void Clear()
        {
            _hasPhase=false;_age=0;
            if(_overlay)_overlay.SetActive(false);
        }
        void OnDisable()=>Clear();
    }
}
