using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        RectTransform launchRoster;
        Text[] launchRosterLines;
        RectTransform battleLaunchTrack, battleLaunchMarker;
        Image battleLaunchMarkerImage;

        Color LaunchRatingColor(LaunchRating rating) => rating == LaunchRating.Perfect || rating == LaunchRating.Great
            ? TargetGreen : rating == LaunchRating.Good ? Cyan : rating == LaunchRating.Unknown ? Ink : Orange;

        /// <summary>Keep the committed marker fixed while the authority receives other launches.</summary>
        public void ShowCommittedLaunch(LaunchResult result, float aim, string status, float age)
        {
            ShowLaunch(result.Charge, aim, result.BonusText + "\n" + status);
            SetLaunchInteractable(false);
            SetText(launchFeedback, result.Readout);
            Color ratingColor = LaunchRatingColor(result.Rating);
            float flash = PresentationReducedMotion || highContrast ? 0f : Mathf.Clamp01(1f - age / .35f);
            launchFeedback.color = Theme(Color.Lerp(ratingColor, Ink, flash));
            chargeText.color = Theme(ratingColor);
        }

        /// <summary>Preview each confirmed launch in the intro roster; unsubmitted slots remain waiting.</summary>
        public void ShowLaunchRoster(IReadOnlyList<string> lines, int localSlot)
        {
            Initialize(dispatch);
            if(screen!=Screen.Launch||lines==null||lines.Count<2||lines.Count>8)return;
            if(!launchRoster||launchRosterLines==null||launchRosterLines.Length!=lines.Count)
            {
                ClearLaunchRoster();
                int rows=(lines.Count+1)/2;
                launchRoster=Region(launch,"Online launch roster",new Vector2(.10f,1),new Vector2(.90f,1),
                    new Vector2(0,-50-rows*32f),new Vector2(0,-12));
                Image(launchRoster,Panel,false);AddChrome(launchRoster,false);
                FitText(Label(Region(launchRoster,"Launch roster heading",new Vector2(0,1),Vector2.one,
                    new Vector2(12,-34),new Vector2(-12,-4)),"ROUND LAUNCHES",21,Ink,TextAnchor.MiddleLeft,true),15,21);
                var body=Region(launchRoster,"Launch roster rows",Vector2.zero,Vector2.one,new Vector2(12,4),new Vector2(-12,-36));
                launchRosterLines=new Text[lines.Count];
                for(int i=0;i<lines.Count;i++)
                {
                    int row=i/2,column=i%2;
                    launchRosterLines[i]=Label(Region(body,"Slot "+(i+1),new Vector2(column*.5f,1f-(row+1f)/rows),
                        new Vector2((column+1)*.5f,1f-row/(float)rows),new Vector2(4,0),new Vector2(-4,0)),"",19,
                        ArenaPresentation.CompetitorTint(i,localSlot),TextAnchor.MiddleLeft,true);
                    FitText(launchRosterLines[i],15,19);
                }
            }
            for(int i=0;i<lines.Count;i++)SetText(launchRosterLines[i],lines[i]);
            launchRoster.gameObject.SetActive(true);
        }

        public void ClearLaunchRoster()
        {
            if(launchRoster){launchRoster.gameObject.SetActive(false);Destroy(launchRoster.gameObject);}
            launchRoster=null;launchRosterLines=null;
        }

        /// <summary>Briefly color the existing battle status, keeping the live camera exclusion layout intact.</summary>
        public void SetBattleLaunchRating(LaunchRating rating)
        {
            if(battleStatus)battleStatus.color=Theme(LaunchRatingColor(rating));
            if(rating==LaunchRating.Unknown&&battleLaunchTrack)battleLaunchTrack.gameObject.SetActive(false);
        }

        /// <summary>A frozen, continuous marker inside the existing status banner's top padding.</summary>
        public void ShowBattleLaunchMarker(float charge,LaunchRating rating)
        {
            SetBattleLaunchRating(rating);
            if(!battleStatusBanner||rating==LaunchRating.Unknown)return;
            if(!battleLaunchTrack)
            {
                battleLaunchTrack=Region(battleStatusBanner,"Committed launch marker track",new Vector2(.10f,1),new Vector2(.90f,1),
                    new Vector2(0,-5),new Vector2(0,-1));
                Image(battleLaunchTrack,Line,false);
                float target=LaunchFeedbackConfig.Target;
                Image(Region(battleLaunchTrack,"Launch target",new Vector2(target,0),new Vector2(target,1),
                    new Vector2(-2,-1),new Vector2(2,0)),TargetGreen,false);
                battleLaunchMarker=Region(battleLaunchTrack,"Exact committed charge",Vector2.zero,new Vector2(0,1),
                    new Vector2(-3,-1),new Vector2(3,0));
                battleLaunchMarkerImage=Image(battleLaunchMarker,Ink,false);
            }
            float power=Mathf.Clamp01(charge);
            battleLaunchMarker.anchorMin=new Vector2(power,0);
            battleLaunchMarker.anchorMax=new Vector2(power,1);
            battleLaunchMarkerImage.color=Theme(LaunchRatingColor(rating));
            battleLaunchTrack.gameObject.SetActive(true);
        }
    }
}
