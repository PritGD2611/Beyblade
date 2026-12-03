using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private sealed class IndexedCard
        {
            public RectTransform Root;
            public Image Background, Accent, Stability, Stress;
            public Text Name, Rpm, Detail, Telemetry;
            public CanvasGroup Group;
            public float PreviousRpm, PreviousTime, Decay, AliveUntil;
            public bool Sampled, Eliminated;
        }

        private RectTransform legacyPlayerRoot, legacyRivalRoot, indexedRoot;
        private IndexedCard[] indexedCards;
        private Text indexedRemaining;
        private int indexedCount, indexedLocalSlot;
        private float indexedNextRefresh, indexedLastElapsed = -1;
        private bool indexedTelemetry, indexedLastContrast;
        private int indexedLastRemaining=-1;
        private bool indexedLastSpectating;
        // Contacts may arrive before the roster exists or while the duel uses
        // its standard cards. Keep the last impulse independent of UI lifetime.
        private readonly float[] indexedLastImpulse=new float[8];

        private void SetIndexedHudVisible(bool visible)
        {
            if(indexedRoot)indexedRoot.gameObject.SetActive(visible);
            if(legacyPlayerRoot)legacyPlayerRoot.gameObject.SetActive(!visible);
            if(legacyRivalRoot)legacyRivalRoot.gameObject.SetActive(!visible);
            // Side rails occupy the upper arena edges; reserve the center for
            // multiline status and tactical readout whenever the roster is used.
            float inset=visible?.27f:.08f;
            if(battleStatusBanner)
            {
                battleStatusBanner.anchorMin=new Vector2(inset,0);
                battleStatusBanner.anchorMax=new Vector2(1f-inset,0);
            }
            if(tacticalPanel)
            {
                tacticalPanel.anchorMin=new Vector2(inset,0);
                tacticalPanel.anchorMax=new Vector2(1f-inset,0);
            }
        }

        private void EnsureIndexedHud()
        {
            if(indexedRoot)return;
            indexedRoot=Region(battle,"Competitor roster",Vector2.zero,Vector2.one);
            indexedCards=new IndexedCard[8];
            var remainingPanel=Region(indexedRoot,"Remaining status panel",new Vector2(.26f,1),new Vector2(.74f,1),
                new Vector2(0,-124),new Vector2(0,-89));
            Image(remainingPanel,Theme(Panel),false);
            // Keep the existing direct child lookup used by runtime QA.
            indexedRemaining=Label(Region(indexedRoot,"Remaining competitors",new Vector2(.26f,1),new Vector2(.74f,1),
                new Vector2(4,-124),new Vector2(-4,-89)),"",24,Theme(Ink),TextAnchor.MiddleCenter,true);
            FitText(indexedRemaining,16,24);
            for(int i=0;i<8;i++)
            {
                var root=Region(indexedRoot,"Competitor "+(i+1),Vector2.zero,Vector2.one);
                var c=new IndexedCard{Root=root};
                c.Background=Image(root,Panel,false);
                c.Group=root.gameObject.AddComponent<CanvasGroup>();
                c.Group.interactable=false;c.Group.blocksRaycasts=false;
                c.Accent=Image(Region(root,"Slot accent",new Vector2(0,1),Vector2.one,new Vector2(0,-4),Vector2.zero),Cyan,false);
                c.Name=Label(Region(root,"Identity",new Vector2(0,.74f),Vector2.one,new Vector2(8,0),new Vector2(-8,-5)),"",21,Ink,TextAnchor.MiddleLeft,true);
                FitText(c.Name,13,21);
                c.Rpm=Label(Region(root,"RPM",new Vector2(0,.48f),new Vector2(1,.74f),new Vector2(8,0),new Vector2(-8,0)),"",28,Ink,TextAnchor.MiddleLeft,true);
                FitText(c.Rpm,16,28);
                c.Detail=Label(Region(root,"Stability and stress",new Vector2(0,.26f),new Vector2(1,.48f),new Vector2(8,0),new Vector2(-8,0)),"",19,Ink,TextAnchor.MiddleLeft);
                FitText(c.Detail,13,19);
                var stabilityTrack=Region(root,"Stability track",new Vector2(.04f,.23f),new Vector2(.48f,.26f));
                Image(stabilityTrack,Dark,false);
                c.Stability=Image(Region(stabilityTrack,"Stability fill",Vector2.zero,Vector2.one),Cyan,false);
                var stressTrack=Region(root,"Stress track",new Vector2(.52f,.23f),new Vector2(.96f,.26f));
                Image(stressTrack,Dark,false);
                c.Stress=Image(Region(stressTrack,"Stress fill",Vector2.zero,Vector2.one),Orange,false);
                c.Telemetry=Label(Region(root,"Telemetry",Vector2.zero,new Vector2(1,.23f),new Vector2(8,1),new Vector2(-8,0)),"",20,Ink,TextAnchor.MiddleLeft);
                FitText(c.Telemetry,13,20);
                indexedCards[i]=c;
                root.gameObject.SetActive(false);
            }
            indexedRoot.gameObject.SetActive(false);
        }

        private void LayoutIndexedHud(int count)
        {
            if(indexedCards==null||count<2)return;
            int left=(count+1)/2,right=count-left;
            float height=Mathf.Max(1,centralSafeArea.height/Mathf.Max(.01f,canvasScaler.scaleFactor));
            float dockTop=battleActions.Count==0?LiveDockBottom:Mathf.Max(LiveDockBottom,battleActionDock.offsetMax.y);
            float available=Mathf.Max(1,height-dockTop-36f);
            float step=Mathf.Min(146f,available/Mathf.Max(left,right));
            for(int i=0;i<indexedCards.Length;i++)
            {
                var c=indexedCards[i];
                c.Root.gameObject.SetActive(i<count);
                if(i>=count)continue;
                bool rightSide=i>=left;
                int row=rightSide?i-left:i;
                float top=-16f-row*step;
                c.Root.anchorMin=new Vector2(rightSide?.74f:.01f,1f);
                c.Root.anchorMax=new Vector2(rightSide?.99f:.26f,1f);
                c.Root.offsetMin=new Vector2(0,top-step+6f);
                c.Root.offsetMax=new Vector2(0,top);
            }
        }

        public void ResetIndexedTelemetry()
        {
            Array.Clear(indexedLastImpulse,0,indexedLastImpulse.Length);
            ResetIndexedSamples();
        }

        private void ResetIndexedSamples()
        {
            indexedLastElapsed=-1;
            indexedNextRefresh=0;
            indexedLastRemaining=-1;
            if(indexedCards==null)return;
            foreach(var c in indexedCards)
            {
                c.Sampled=false;c.Eliminated=false;c.PreviousRpm=c.PreviousTime=c.Decay=c.AliveUntil=0;
            }
        }

        /// <summary>Observe authoritative collision data for F3 telemetry; no gameplay or simulated contact is emitted.</summary>
        public void RecordImpact(Impact impact)
        {
            if(float.IsNaN(impact.Impulse)||float.IsInfinity(impact.Impulse)||impact.Impulse<0)return;
            if(impact.A>=0&&impact.A<8)indexedLastImpulse[impact.A]=impact.Impulse;
            if(impact.B>=0&&impact.B<8)indexedLastImpulse[impact.B]=impact.Impulse;
        }

        public void ShowBattle(IReadOnlyList<TopState> states,IReadOnlyList<bool> eliminated,IReadOnlyList<string> names,
            int localSlot,float elapsed,string status,bool telemetry=false)
        {
            if(states==null||states.Count<2||states.Count>8||
                (eliminated!=null&&eliminated.Count!=states.Count)||(names!=null&&names.Count!=states.Count))
                throw new ArgumentException("Expected two to eight matching competitor snapshots.");
            Initialize(dispatch);
            bool entering=screen!=Screen.Battle||!indexedRoot||!indexedRoot.gameObject.activeSelf;
            Switch(Screen.Battle);
            EnsureIndexedHud();
            SetIndexedHudVisible(true);
            elapsed=Mathf.Max(0,Safe(elapsed));
            bool rewound=elapsed<indexedLastElapsed;
            bool reset=indexedLastElapsed<0||states.Count!=indexedCount||rewound;
            bool relayout=entering||states.Count!=indexedCount;
            if(rewound)ResetIndexedTelemetry();
            else if(reset)ResetIndexedSamples();
            if(relayout)LayoutIndexedHud(states.Count);
            bool identityChanged=reset||indexedLocalSlot!=localSlot||indexedLastContrast!=highContrast;
            bool refresh=entering||reset||identityChanged||indexedTelemetry!=telemetry||elapsed>=indexedNextRefresh;
            indexedCount=states.Count;indexedLocalSlot=localSlot;indexedTelemetry=telemetry;indexedLastContrast=highContrast;
            indexedLastElapsed=elapsed;
            if(refresh)indexedNextRefresh=elapsed+.10f;
            int remaining=0;
            bool localEliminated=false;
            for(int i=0;i<states.Count;i++)
            {
                var c=indexedCards[i];
                var s=states[i];
                bool gone=(eliminated!=null&&eliminated[i])||s.Burst||s.Out||s.Rpm<=BattleTuning.StopRpm;
                if(!gone)remaining++;
                if(i==localSlot)localEliminated=gone;
                if(!gone||!c.Eliminated)c.AliveUntil=elapsed;
                bool transition=gone!=c.Eliminated;
                c.Eliminated=gone;
                if(!refresh&&!transition)continue;
                float rpm=Mathf.Max(0,Safe(s.Rpm));
                if(c.Sampled&&elapsed>c.PreviousTime+.01f)
                    c.Decay=(rpm-c.PreviousRpm)/(elapsed-c.PreviousTime);
                if(!c.Sampled||elapsed>c.PreviousTime+.01f)
                {c.PreviousRpm=rpm;c.PreviousTime=elapsed;c.Sampled=true;}
                string name=names!=null&&!string.IsNullOrWhiteSpace(names[i])?names[i].Replace('\r',' ').Replace('\n',' '):"Competitor "+(i+1);
                SetText(c.Name,$"{i+1:00}  {(i==localSlot?"YOU / ":"")}{name}");
                SetText(c.Rpm,gone?(s.Burst?"BURST":s.Out?"RING OUT":rpm<=BattleTuning.StopRpm?"STOPPED":"ELIMINATED"):$"{rpm:N0} RPM");
                int stability=Mathf.RoundToInt(Mathf.Clamp01(Safe(s.Stability))*100f);
                int stress=Mathf.RoundToInt(Mathf.Clamp01(Safe(s.BurstStress))*100f);
                SetText(c.Detail,$"STB {stability}%  /  BURST {stress}%");
                c.Stability.rectTransform.anchorMax=new Vector2(stability*.01f,1);
                c.Stress.rectTransform.anchorMax=new Vector2(stress*.01f,1);
                // New authoritative snapshots carry the actual per-step decay and
                // lifetime. Keep sample-based fallback for older recorded poses.
                float decay=s.TimeAlive>0f?-Mathf.Max(0f,Safe(s.RpmDecayPerSecond)):c.Decay;
                float impulse=s.LastHitImpulse>0f?Safe(s.LastHitImpulse):indexedLastImpulse[i];
                float alive=s.TimeAlive>0f?Safe(s.TimeAlive):c.AliveUntil;
                SetText(c.Telemetry,telemetry?$"{decay:+0;-0;0} RPM/s | {impulse:F3} Ns | {alive:F0}s":"");
                Color tint=ArenaPresentation.CompetitorTint(i,localSlot);
                c.Accent.color=gone?Theme(Muted):tint;
                c.Name.color=gone?Theme(Muted):highContrast?Theme(Ink):tint;
                c.Rpm.color=gone?Theme(Muted):Theme(Ink);
                c.Stability.color=gone?Theme(Muted):tint;
                c.Stress.color=gone?Theme(Muted):Theme(Orange);
                c.Background.color=Theme(Panel);
                c.Telemetry.color=gone?Theme(Muted):Theme(Ink);
                c.Group.alpha=gone?(highContrast?1f:.55f):1f;
            }
            if(remaining!=indexedLastRemaining||localEliminated!=indexedLastSpectating||reset)
            {
                indexedLastRemaining=remaining;indexedLastSpectating=localEliminated;
                SetText(indexedRemaining,$"{remaining}/{states.Count} REMAINING"+(localEliminated?"  •  SPECTATING":""));
            }
            int seconds=Mathf.FloorToInt(Mathf.Min(elapsed,359999f));
            if(displayedSeconds!=seconds){displayedSeconds=seconds;SetText(elapsedText,$"{seconds/60:00}:{seconds%60:00}");}
            int lines=1;
            if(status!=null)foreach(char ch in status)if(ch=='\n')lines++;
            bool wrap=status!=null&&status.Length>80;
            if(statusLines!=lines||statusWrap!=wrap)
            {
                statusLines=lines;statusWrap=wrap;UpdateBattleStatusLayout();
                battleStatus.fontSize=lines>1?20:24;battleStatus.resizeTextMaxSize=lines>1?20:24;
            }
            SetText(battleStatus,status??string.Empty);
        }

        public static string FormatLobbySlots(IReadOnlyList<string> names,IReadOnlyList<bool> ready,int capacity,int hostSlot,int localSlot)
        {
            capacity=Mathf.Clamp(capacity,2,8);
            var body=new StringBuilder(capacity*45);
            for(int i=0;i<capacity;i++)
            {
                if(i>0)body.Append('\n');
                body.Append(i+1).Append(". ");
                string name=names!=null&&i<names.Count?names[i]:null;
                if(string.IsNullOrWhiteSpace(name)){body.Append("EMPTY");continue;}
                body.Append(name.Replace('\r',' ').Replace('\n',' '));
                if(i==hostSlot)body.Append(" [HOST]");
                if(i==localSlot)body.Append(" [YOU]");
                body.Append(ready!=null&&i<ready.Count&&ready[i]?"  •  READY":"  •  WAITING");
            }
            return body.ToString();
        }
    }
}
