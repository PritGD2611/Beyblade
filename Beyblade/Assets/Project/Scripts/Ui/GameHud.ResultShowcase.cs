using System;
using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        RectTransform resultShowcase;
        Text resultShowcaseTitle,resultShowcaseDetail;
        Action<bool> resultViewportChanged;
        bool resultShowcaseRequested,resultShowcaseSplit;
        public bool PresentationReducedMotion { get; private set; }
        public bool PresentationHighContrast=>highContrast;
        public bool ResultShowcaseSplit=>resultShowcaseSplit;

        /// <summary>Honor the existing accessibility preference in all presentation-only UI motion.</summary>
        public void SetPresentationReducedMotion(bool enabled)
        {
            PresentationReducedMotion=enabled;
            SetMenuReducedMotion(enabled);
        }

        /// <summary>Present the actual terminal arena beside the original result controls on wide displays.</summary>
        public void EnableResultShowcase(Action<bool> onViewportChanged,string outcome,string finish)
        {
            if(screen!=Screen.Menu)return;
            if(resultShowcase==null)
            {
                resultShowcase=Region(menuSafe,"Terminal arena showcase",Vector2.zero,Vector2.one);
                resultShowcase.SetSiblingIndex(0);
                Image(Region(resultShowcase,"Result data backing",new Vector2(.43f,0),Vector2.one),Dark,false);
                Image(Region(resultShowcase,"Showcase divider",new Vector2(.43f,0),new Vector2(.43f,1),
                    new Vector2(-1,0),new Vector2(1,0)),Cyan,false);
                var heading=Region(resultShowcase,"Terminal shot caption",new Vector2(.035f,.83f),new Vector2(.395f,.925f));
                Image(heading,new Color32(7,13,23,218),false);AddChrome(heading,false);
                FitText(Label(Region(heading,"Arena showcase eyebrow",new Vector2(.04f,.54f),new Vector2(.96f,.96f)),
                    "ARENA  /  FINAL POSE",20,Muted,TextAnchor.MiddleLeft,true),13,20);
                resultShowcaseTitle=Label(Region(heading,"Actual outcome",new Vector2(.04f,.06f),new Vector2(.96f,.55f)),
                    "",34,Ink,TextAnchor.MiddleLeft,true);FitText(resultShowcaseTitle,18,34);
                var footer=Region(resultShowcase,"Arena showcase status",new Vector2(.035f,.07f),new Vector2(.395f,.15f));
                Image(footer,new Color32(7,13,23,218),false);AddChrome(footer,true);
                resultShowcaseDetail=Label(Region(footer,"Actual terminal reason",new Vector2(.04f,.12f),new Vector2(.96f,.88f)),
                    "",23,Ink,TextAnchor.MiddleCenter,true);FitText(resultShowcaseDetail,14,23);
            }
            resultViewportChanged=onViewportChanged;resultShowcaseRequested=true;
            resultShowcaseTitle.text=outcome??string.Empty;
            resultShowcaseTitle.color=outcome=="VICTORY"?Cyan:outcome=="DEFEAT"?Orange:Theme(Ink);
            resultShowcaseDetail.text=finish??string.Empty;
            RestoreMenuShell();Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.StopMovement();scroll.verticalNormalizedPosition=1f;
        }

        // At small/narrow aspect ratios keep the original full-width results and
        // explicit inspection action; the data and controls must remain readable.
        bool ApplyResultShowcaseLayout()
        {
            if(!resultShowcaseRequested)return false;
            // Terminal camera framing uses the full screen's 43% split. Fall
            // back to the existing arena-inspection action on capped displays.
            bool fullWidth=Mathf.Abs(centralSafeArea.width-lastWidth)<1f&&Mathf.Abs(centralSafeArea.height-lastHeight)<1f;
            bool split=!inspectingArena&&fullWidth&&UnityEngine.Screen.width>=1300&&menuSafe.rect.width>=1300f&&menuSafe.rect.width>=menuSafe.rect.height*1.45f;
            resultShowcase.gameObject.SetActive(split);
            menuBackdrop.color=split?Color.clear:Theme(new Color32(7,13,23,218));
            SetMenuBackdropMotion(!split);
            if(resultShowcaseSplit!=split)
            {resultShowcaseSplit=split;resultViewportChanged?.Invoke(split);}
            if(!split)return false;
            menuShell.anchorMin=new Vector2(.445f,.06f);
            menuShell.anchorMax=new Vector2(.985f,.94f);
            return true;
        }

        void ClearResultShowcase()
        {
            if(!resultShowcaseRequested)return;
            resultShowcaseRequested=false;
            if(resultShowcase)resultShowcase.gameObject.SetActive(false);
            if(resultShowcaseSplit)resultViewportChanged?.Invoke(false);
            resultShowcaseSplit=false;resultViewportChanged=null;
            if(menuBackdrop){menuBackdrop.color=Theme(new Color32(7,13,23,218));SetMenuBackdropMotion(true);}
            if(menuShell&&menu)RestoreMenuShell();
        }
    }
}
