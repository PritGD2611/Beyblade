using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace BeybladeCombat
{
    /// <summary>Procedural original audio fallback, triggered by gameplay events.</summary>
    public sealed class BattleAudio : MonoBehaviour
    {
        AudioSource _source, _spin, _music, _contactVoice, _landingVoice, _uiVoice;
        AudioClip _impact,_heavyImpact,_launch,_win,_loss,_draw,_burst,_hum,_menuMusic,_battleMusic,_click,_landing,_careerReady,_careerAward;
        float _effectsVolume=1, _musicVolume=.75f;
        float _cueGain=1,_contactGain=1,_landingGain=1,_uiGain=1,_spinGain;
        float _nextImpact,_nextLanding;
        int _lastLandingA,_lastLandingB;
        readonly int[] _indexedLandings=new int[8];
        bool _syncLandingOnMotion;
        bool _replayMode,_replayPaused;
        bool _labPaused;
        public bool ReplayMode=>_replayMode;
        public bool ReplayPaused=>_replayPaused;
        public bool LabPaused=>_labPaused;
        public void Initialize()
        {
            _source=gameObject.AddComponent<AudioSource>(); _source.playOnAwake=false;
            _spin=gameObject.AddComponent<AudioSource>(); _spin.playOnAwake=false; _spin.loop=true;
            _music=gameObject.AddComponent<AudioSource>(); _music.playOnAwake=false; _music.loop=true;
            // Separate, bounded voices: rapid collisions cannot stack unbounded one-shots
            // or interrupt a landing, launch/result cue or menu confirmation.
            _contactVoice=CreateVoice();_landingVoice=CreateVoice();_uiVoice=CreateVoice();
            var mixer=Resources.Load<AudioMixer>("CombatAudio");
            if(mixer)
            {
                var sfx=mixer.FindMatchingGroups("SFX");
                var music=mixer.FindMatchingGroups("Music");
                if(sfx.Length>0)
                {
                    _source.outputAudioMixerGroup=_spin.outputAudioMixerGroup=sfx[0];
                    _contactVoice.outputAudioMixerGroup=_landingVoice.outputAudioMixerGroup=_uiVoice.outputAudioMixerGroup=sfx[0];
                }
                if(music.Length>0)_music.outputAudioMixerGroup=music[0];
            }
            _impact=ContactClip(false);
            _heavyImpact=ContactClip(true);
            _landing=LandingClip();
            _launch=LaunchClip();
            _win=Stinger("Victory",new[]{0,4,7,12},1.05f);
            _loss=Stinger("Defeat",new[]{7,3,0,-5},.85f);
            _draw=Stinger("Draw",new[]{0,7,5,0},.8f);
            _burst=BurstClip();
            _hum=SpinClip(); _spin.clip=_hum;
            _click=Tone("UI confirmation",.07f,560,880,false);
            _careerReady=Stinger("Circuit ready",new[]{0,7,12},.42f);
            _careerAward=Stinger("Circuit award",new[]{0,4,7,12,16},.95f);
            _menuMusic=Music("Menu pulse",false); _battleMusic=Music("Circuit drive",true);
        }
        AudioSource CreateVoice()
        {
            var voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;
            return voice;
        }
        static AudioClip LandingClip()
        {
            const int rate=22050;const float seconds=.12f;
            var data=new float[Mathf.RoundToInt(rate*seconds)];
            uint seed=18181;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                seed=unchecked(seed*1664525u+1013904223u);
                float noise=(seed>>8)/16777215f*2-1;
                float attack=Mathf.Clamp01(t*2000);
                float tip=Mathf.Sin(2*Mathf.PI*(460*t-900*t*t))*Mathf.Exp(-t*43)*.25f;
                float floor=Mathf.Sin(2*Mathf.PI*1320*t)*Mathf.Exp(-t*85)*.09f;
                // Short, high tip click, followed by a much quieter contact body.
                float click=Mathf.Sin(2*Mathf.PI*2350*t)*Mathf.Exp(-t*240)*.095f;
                data[i]=(tip*.82f+floor+click+noise*Mathf.Exp(-t*180)*.06f)*attack*Mathf.Clamp01((seconds-t)*160);
            }
            return BoundedClip("Tip landing",data,rate,.32f);
        }
        static AudioClip LaunchClip()
        {
            const int rate=22050;const float seconds=.48f;
            var data=new float[Mathf.RoundToInt(rate*seconds)];
            uint seed=2357;float phase=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                float sweep=Mathf.Clamp01(t/.27f);
                phase+=Mathf.Lerp(170,960,sweep)*2*Mathf.PI/rate;
                seed=unchecked(seed*1664525u+1013904223u);
                float noise=(seed>>8)/16777215f*2-1;
                // Mechanical ratchet teeth, a release clack, then a rising blade
                // sweep. The teeth accelerate during the initial pull.
                float teethPhase=25*t+150*t*t;
                float tooth=Mathf.Pow(Mathf.Max(0,Mathf.Cos(2*Mathf.PI*teethPhase)),12);
                float ratchet=(noise*.10f+Mathf.Sin(2*Mathf.PI*1780*t)*.075f)*tooth*
                    Mathf.Clamp01((.19f-t)*14);
                float release=Mathf.Sin(2*Mathf.PI*(330*t-480*t*t))*Mathf.Exp(-t*32)*.13f;
                float spin=(Mathf.Sin(phase)+.28f*Mathf.Sin(phase*2)+.09f*Mathf.Sin(phase*3))*
                    Mathf.Clamp01(t*24)*Mathf.Exp(-t*5)*.17f;
                data[i]=(ratchet+release+spin)*Mathf.Clamp01(t*1200)*Mathf.Clamp01((seconds-t)*60);
            }
            return BoundedClip("Launch",data,rate,.38f);
        }
        // Original synthesized 16-second arrangements, generated once at startup.
        static AudioClip Music(string name,bool battle)
        {
            const int rate=22050, duration=16;
            var samples=new float[rate*duration];
            int[] chords={0,-3,5,7};
            int[] riff={0,7,12,7,3,7,10,7,0,7,12,15,10,7,3,7};
            float beat=.25f;
            uint random=7241;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate, step=t/beat;
                int n=(int)step;float f=step-n;
                float bass=55*Mathf.Pow(2,chords[(n/16)%4]/12f);
                float melody=bass*4*Mathf.Pow(2,riff[n%riff.Length]/12f);
                float env=Mathf.Sin(Mathf.PI*Mathf.Clamp01(f));env*=env;
                float local=f*beat;
                float note=(Mathf.Sin(2*Mathf.PI*melody*local)+.22f*Mathf.Sin(4*Mathf.PI*melody*local))*env*(battle?.043f:.024f);
                float low=(Mathf.Sin(2*Mathf.PI*bass*local)+.17f*Mathf.Sin(6*Mathf.PI*bass*local))*env*.085f;
                float kick=battle&&n%4==0?Mathf.Sin(2*Mathf.PI*(85*local-135*local*local))*Mathf.Exp(-local*23)*.12f:0;
                random=unchecked(random*1664525u+1013904223u);
                float noise=((random>>8)/16777215f*2-1);
                float hat=battle&&n%2==1?noise*Mathf.Exp(-local*65)*.024f:0;
                float pad=(Mathf.Sin(2*Mathf.PI*bass*2*local)+Mathf.Sin(2*Mathf.PI*bass*3*local))*env*.015f;
                float edge=Mathf.Min(1,Mathf.Min(t,duration-t)*50);
                samples[i]=(note+low+kick+hat+pad)*edge;
            }
            var clip=AudioClip.Create(name,samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }
        static AudioClip ContactClip(bool heavy)
        {
            const int rate=22050;
            float seconds=heavy?.36f:.19f;
            int count=Mathf.RoundToInt(rate*seconds);
            var samples=new float[count];uint random=heavy?1471u:831u;
            for(int i=0;i<count;i++)
            {
                float t=(float)i/rate;
                random=unchecked(random*1664525u+1013904223u);
                float noise=(random>>8)/16777215f*2-1;
                float attack=Mathf.Min(1,t*2200);
                float body=heavy?
                    Mathf.Sin(2*Mathf.PI*(150*t-160*t*t))*Mathf.Exp(-t*15)*.25f:
                    Mathf.Sin(2*Mathf.PI*440*t)*Mathf.Exp(-t*54)*.075f;
                float ring=heavy?590:1730;
                float metal=(Mathf.Sin(2*Mathf.PI*ring*t)+.46f*Mathf.Sin(2*Mathf.PI*ring*1.61f*t)+
                    .24f*Mathf.Sin(2*Mathf.PI*ring*2.23f*t))*Mathf.Exp(-t*(heavy?20:47))*(heavy?.10f:.14f);
                float scrape=noise*Mathf.Exp(-t*(heavy?100:150))*(heavy?.12f:.075f);
                samples[i]=(body+metal+scrape)*attack*Mathf.Clamp01((seconds-t)*100);
            }
            return BoundedClip(heavy?"Heavy collision":"Rim contact",samples,rate,.42f);
        }
        static AudioClip BurstClip()
        {
            const int rate=22050;const float seconds=.52f;
            var data=new float[Mathf.RoundToInt(rate*seconds)];uint seed=8137;
            // A locking snap and three staggered, independently pitched fragments.
            float[] offsets={.028f,.081f,.156f};
            float[] frequencies={1280,790,1860};
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                seed=unchecked(seed*1664525u+1013904223u);
                float noise=(seed>>8)/16777215f*2-1;
                float value=(noise*.14f+Mathf.Sin(2*Mathf.PI*(180*t-220*t*t))*.20f)*
                    Mathf.Exp(-t*30)*Mathf.Clamp01(t*2000);
                for(int j=0;j<offsets.Length;j++)
                {
                    float age=t-offsets[j];if(age<0)continue;
                    float hz=frequencies[j];
                    value+=(Mathf.Sin(2*Mathf.PI*hz*age)+.35f*Mathf.Sin(2*Mathf.PI*hz*1.43f*age))*
                        Mathf.Clamp01(age*1400)*Mathf.Exp(-age*39)*(.105f-j*.016f);
                }
                data[i]=value*Mathf.Clamp01((seconds-t)*100);
            }
            return BoundedClip("Burst",data,rate,.42f);
        }
        static AudioClip SpinClip()
        {
            // Exact integer cycles in a half-second loop, including the blade
            // harmonics and sidebands. No random discontinuity at the seam.
            const int rate=22050,count=rate/2;
            var data=new float[count];
            for(int i=0;i<count;i++)
            {
                float phase=2*Mathf.PI*i/count;
                float mechanical=.105f*Mathf.Sin(60*phase)+.043f*Mathf.Sin(180*phase)+.022f*Mathf.Sin(300*phase);
                float air=(Mathf.Sin(431*phase)+.68f*Mathf.Sin(517*phase)+.51f*Mathf.Sin(613*phase)+
                    .33f*Mathf.Sin(787*phase))*.016f;
                data[i]=mechanical+air*(.65f+.35f*Mathf.Cos(6*phase));
            }
            return BoundedClip("Spin",data,rate,.20f);
        }
        static AudioClip BoundedClip(string name,float[] data,int rate,float ceiling)
        {
            float peak=0;
            foreach(float sample in data)peak=Mathf.Max(peak,Mathf.Abs(sample));
            // Preserve each event's natural envelope; attenuate only when necessary.
            if(peak>ceiling)
            {
                float scale=ceiling/peak;
                for(int i=0;i<data.Length;i++)data[i]*=scale;
            }
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        static AudioClip Stinger(string name,int[] notes,float seconds)
        {
            const int rate=22050;int count=Mathf.RoundToInt(seconds*rate);var samples=new float[count];
            for(int i=0;i<count;i++)
            {
                float t=(float)i/rate,value=0;
                for(int n=0;n<notes.Length;n++)
                {
                    float age=t-n*seconds*.16f;
                    if(age<0)continue;
                    float hz=220*Mathf.Pow(2,notes[n]/12f);
                    float env=Mathf.Min(age*100,1)*Mathf.Exp(-age*5);
                    // Bright bell partial decays quickly over the melodic body.
                    value+=(Mathf.Sin(2*Mathf.PI*hz*age)+.26f*Mathf.Sin(4*Mathf.PI*hz*age)+
                        .18f*Mathf.Sin(2*Mathf.PI*hz*3*age)*Mathf.Exp(-age*12))*env*.078f;
                }
                samples[i]=value*Mathf.Clamp01((seconds-t)*30);
            }
            return BoundedClip(name,samples,rate,.36f);
        }
        static AudioClip Tone(string name,float seconds,float f0,float f1,bool noise,bool looping=false)
        {
            const int rate=22050; int count=Mathf.RoundToInt(rate*seconds); var data=new float[count];
            float phase=0; uint state=2357;
            for(int i=0;i<count;i++){
                float t=(float)i/count; phase+=Mathf.Lerp(f0,f1,t)*2*Mathf.PI/rate;
                state=unchecked(state*1664525u+1013904223u);
                float sample=noise? ((state>>8)/16777215f*2-1)*.5f+Mathf.Sin(phase)*.5f:Mathf.Sin(phase);
                float env=looping?1:Mathf.Min(1,t*80)*Mathf.Pow(1-t,2);
                data[i]=sample*env*.22f;
            }
            var clip=AudioClip.Create(name,count,1,rate,false);clip.SetData(data,0);return clip;
        }
        void PlayVoice(AudioSource voice,AudioClip clip,float strength=1)
        {
            strength=Mathf.Clamp01(strength);
            if(voice==_source)_cueGain=strength;
            else if(voice==_contactVoice)_contactGain=strength;
            else if(voice==_landingVoice)_landingGain=strength;
            else if(voice==_uiVoice)_uiGain=strength;
            voice.Stop();
            voice.clip=clip;
            voice.volume=_effectsVolume*strength;
            voice.Play();
        }
        public void Launch()
        {
            if(_replayMode)return;
            StopTransientEffects();
            PlayVoice(_source,_launch);
            // Start with a quiet spin bed until the first authoritative motion sample.
            _spinGain=0;_spin.volume=0;_spin.pitch=1;_spin.panStereo=0;_spin.Play();PlayMusic(true);
        }
        public void Impact(float strength)
        {
            if(_replayMode&&_replayPaused)return;
            if(float.IsNaN(strength)||float.IsInfinity(strength)||strength<.005f)return;
            bool heavy=strength>=.09f;
            if(Time.unscaledTime<_nextImpact&&(!heavy||_contactVoice.clip==_heavyImpact))return;
            // A dense eight-top contact batch must not let an earlier light
            // collision suppress a later heavy one. Keep one bounded voice.
            _nextImpact=Time.unscaledTime+.035f;
            PlayVoice(_contactVoice,heavy?_heavyImpact:_impact,Mathf.Clamp(strength*13,.12f,1));
        }
        public void UpdateSpin(float rpm)
        {
            if(_replayMode||_labPaused)return;
            if(float.IsNaN(rpm)||float.IsInfinity(rpm))rpm=0;
            float reference=Mathf.Max(1f,BattleTuning.Current.ReferenceRpm);
            _spin.pitch=Mathf.Clamp(rpm/(reference*.75f),.3f,1.8f);
            _spinGain=Mathf.Clamp01(rpm/reference)*.25f;
            _spin.volume=_spinGain*_effectsVolume;
        }
        public void Finish(bool win,bool burst)=>Finish(win?0:1,0,burst);
        public void ResumeSpin()
        {
            if(_replayMode||_labPaused)return;
            if(!_spin.isPlaying){_spinGain=0;_spin.volume=0;_spin.Play();}
            // Single-step while paused can advance landings; don't replay them on resume.
            _syncLandingOnMotion=true;
        }
        /// <summary>Change the lab's pause state at its current authoritative pose.
        /// Pausing cuts running combat tails but keeps UI and music. Explicit single
        /// steps still deliver their own contacts through Impact and UpdateMotion.</summary>
        public void SetLabPaused(bool paused,TopState a,TopState b)
        {
            if(_replayMode||_labPaused==paused)return;
            _labPaused=paused;
            // Baseline before advancing physics: do not discard the first new
            // post-resume sample, or manufacture a landing from an old snapshot.
            _lastLandingA=Mathf.Max(0,a.LandingCount);
            _lastLandingB=Mathf.Max(0,b.LandingCount);
            _syncLandingOnMotion=false;
            _nextImpact=_nextLanding=0;
            _source.Stop();_contactVoice.Stop();_landingVoice.Stop();
            StopSpin();
            if(!paused)
            {
                _spin.pitch=1;_spin.Play();PlayMusic(true);
            }
        }
        static bool Spins(TopState state)=>!state.Burst&&!state.Out&&state.Rpm>0&&!float.IsInfinity(state.Rpm);
        public void UpdateMotion(TopState a,TopState b)
        {
            if(_replayMode)return;
            if(_labPaused)
            {
                ObserveLandings(a,b);
                return;
            }
            bool activeA=Spins(a),activeB=Spins(b);
            int count=(activeA?1:0)+(activeB?1:0);
            float rpm=count==0?0:((activeA?a.Rpm:0)+(activeB?b.Rpm:0))/count;
            UpdateSpin(rpm);
            float wobble=Mathf.Clamp01(((activeA?a.Wobble:0)+(activeB?b.Wobble:0))/90f);
            if(float.IsNaN(wobble))wobble=0;
            _spin.pitch*=1f+wobble*.12f;
            _spinGain*=count*.5f;
            if((activeA&&!a.Grounded)||(activeB&&!b.Grounded))_spinGain*=.65f;
            // Translation adds a restrained whoosh emphasis without adding a
            // source or increasing the existing maximum spin gain. Position
            // supplies a subtle stereo cue; only active tops contribute.
            float speedA=activeA?SafeSpeed(a.Velocity):0,speedB=activeB?SafeSpeed(b.Velocity):0;
            float speed=count==0?0:(speedA+speedB)/count;
            _spinGain*=Mathf.Lerp(.76f,1f,Mathf.Clamp01(speed/2.5f));
            float lateral=(activeA?SafeLateral(a.Position.x):0)+(activeB?SafeLateral(b.Position.x):0);
            _spin.panStereo=count==0?0:Mathf.Clamp(lateral/count,-.28f,.28f);
            _spin.volume=_spinGain*_effectsVolume;
            ObserveLandings(a,b);
        }
        static float SafeSpeed(Vector2 velocity)
        {
            float speed=velocity.magnitude;
            return float.IsNaN(speed)||float.IsInfinity(speed)?0:Mathf.Min(2.5f,speed);
        }
        public void UpdateIndexedMotion(IReadOnlyList<TopState> states)
        {
            if(states==null||states.Count<2||states.Count>8||_replayMode)return;
            if(states.Count==2){UpdateMotion(states[0],states[1]);return;}
            int count=0;float rpm=0,wobble=0,speed=0,lateral=0,landing=0;
            bool airborne=false;
            for(int i=0;i<states.Count;i++)
            {
                var s=states[i];
                if(_syncLandingOnMotion)_indexedLandings[i]=s.LandingCount;
                if(s.LandingCount>_indexedLandings[i]&&!s.Out&&!s.Burst)landing=Mathf.Max(landing,s.LandingImpulse);
                _indexedLandings[i]=Mathf.Max(_indexedLandings[i],s.LandingCount);
                if(!Spins(s))continue;
                count++;rpm+=s.Rpm;wobble+=s.Wobble;speed+=SafeSpeed(s.Velocity);lateral+=SafeLateral(s.Position.x);airborne|=!s.Grounded;
            }
            _syncLandingOnMotion=false;
            if(!_labPaused)
            {
                UpdateSpin(count==0?0:rpm/count);
                float wobbleAmount=count==0?0:Mathf.Clamp01(wobble/(count*45f));
                if(!float.IsNaN(wobbleAmount))_spin.pitch*=1f+wobbleAmount*.12f;
                _spinGain*=Mathf.Min(1f,count*.5f)*(airborne?.65f:1f);
                _spinGain*=Mathf.Lerp(.76f,1f,Mathf.Clamp01((count==0?0:speed/count)/2.5f));
                _spin.panStereo=count==0?0:Mathf.Clamp(lateral/count,-.28f,.28f);
                _spin.volume=_spinGain*_effectsVolume;
            }
            if(landing>0&&!float.IsInfinity(landing)&&Time.unscaledTime>=_nextLanding)
            {PlayVoice(_landingVoice,_landing,Mathf.Clamp(landing*18,.06f,.65f));_nextLanding=Time.unscaledTime+.06f;}
        }
        static float SafeLateral(float x)=>float.IsNaN(x)||float.IsInfinity(x)?0:Mathf.Clamp(x*.7f,-.28f,.28f);
        void ObserveLandings(TopState a,TopState b)
        {
            if(_syncLandingOnMotion)
            {
                _lastLandingA=Mathf.Max(_lastLandingA,a.LandingCount);
                _lastLandingB=Mathf.Max(_lastLandingB,b.LandingCount);
                _syncLandingOnMotion=false;
            }
            bool landedA=a.LandingCount>_lastLandingA,landedB=b.LandingCount>_lastLandingB;
            float impulse=Mathf.Max(landedA&&!a.Out&&!a.Burst?a.LandingImpulse:0,
                landedB&&!b.Out&&!b.Burst?b.LandingImpulse:0);
            if(impulse>0&&!float.IsInfinity(impulse)&&Time.unscaledTime>=_nextLanding)
            {
                PlayVoice(_landingVoice,_landing,Mathf.Clamp(impulse*18,.06f,.65f));
                _nextLanding=Time.unscaledTime+.06f;
            }
            _lastLandingA=Mathf.Max(_lastLandingA,a.LandingCount);
            _lastLandingB=Mathf.Max(_lastLandingB,b.LandingCount);
        }
        public void Finish(int winner,int localSlot,bool burst)
        {
            if(_replayMode)return;
            StopSpin();StopTransientEffects();
            // Return to the quieter menu arrangement while the result stinger plays.
            PlayMusic(false);
            if(burst)PlayVoice(_contactVoice,_burst,.8f);
            PlayVoice(_source,winner<0?_draw:winner==localSlot?_win:_loss);
        }
        public void StopSpin(){_spin.Stop();_spinGain=0;_spin.volume=0;_spin.panStereo=0;}
        public void StopTransientEffects()
        {
            _source.Stop();_contactVoice.Stop();_landingVoice.Stop();_uiVoice.Stop();
            _lastLandingA=_lastLandingB=0;_nextImpact=_nextLanding=0;_syncLandingOnMotion=false;
            System.Array.Clear(_indexedLandings,0,_indexedLandings.Length);
            _labPaused=false;
        }
        /// <summary>Replays use recorded collision dispatch, not live launch, spin,
        /// landing or result audio. Clear the preceding match's tails on entry.</summary>
        public void EnterReplay()
        {
            if(_replayMode)return;
            _replayMode=true;_replayPaused=false;
            StopSpin();StopTransientEffects();PlayMusic(false);
        }
        /// <summary>Pause only recorded combat audio; UI and menu music remain available.</summary>
        public void SetReplayPaused(bool paused)
        {
            if(!_replayMode||_replayPaused==paused)return;
            _replayPaused=paused;
            if(paused)
            {
                _contactVoice.Stop();_landingVoice.Stop();_source.Stop();
                _nextImpact=_nextLanding=0;
            }
        }
        public void ExitReplay()
        {
            if(!_replayMode)return;
            _replayMode=false;_replayPaused=false;
            StopSpin();StopTransientEffects();PlayMusic(false);
        }
        public void UiClick()=>PlayVoice(_uiVoice,_click,.45f);
        // Dedicated bounded UI voice: never interrupts the terminal result or collision cue.
        public void CareerCue(bool award)
        {
            if(_replayMode||_labPaused)return;
            PlayVoice(_uiVoice,award?_careerAward:_careerReady,award?.48f:.32f);
        }
        public void PlayMusic(bool battle)
        {
            var clip=battle&&!_replayMode?_battleMusic:_menuMusic;
            if(_music.clip==clip&&_music.isPlaying)return;
            _music.clip=clip;_music.Play();
        }
        public void ApplyVolumes(ProfileSettings settings)
        {
            SetVolume(settings.MasterVolume);
            _effectsVolume=Mathf.Clamp01(settings.EffectsVolume);
            // Active voices must honor a volume change immediately, not only next event.
            _source.volume=_cueGain*_effectsVolume;_contactVoice.volume=_contactGain*_effectsVolume;
            _landingVoice.volume=_landingGain*_effectsVolume;_uiVoice.volume=_uiGain*_effectsVolume;
            _spin.volume=_spinGain*_effectsVolume;
            _musicVolume=Mathf.Clamp01(settings.MusicVolume);_music.volume=_musicVolume;
        }
        public void SetVolume(float value)=>AudioListener.volume=Mathf.Clamp01(value);
        void OnDestroy(){foreach(var c in new[]{_impact,_heavyImpact,_launch,_win,_loss,_draw,_burst,_hum,_menuMusic,_battleMusic,_click,_landing,_careerReady,_careerAward})if(c)Destroy(c);}
    }
}
