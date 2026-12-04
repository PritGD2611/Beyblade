using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        LaunchResult? _committedLaunch;
        float _committedLaunchAt;
        string _launchFullReadout, _launchCompactReadout, _launchPreviousBaseStatus, _launchCombinedStatus;
        bool _launchPreviousFull;
        int _onlineLaunchRosterMask=-1;

        void ResetLaunchFeedback()
        {
            _committedLaunch = null;
            _launchFullReadout = _launchCompactReadout = _launchPreviousBaseStatus = _launchCombinedStatus = null;
            _onlineLaunchRosterMask=-1;
            if(_hud){_hud.ClearLaunchRoster();_hud.SetBattleLaunchRating(LaunchRating.Unknown);}
        }

        void CaptureLaunchFeedback(TopSpec spec, LaunchSignature signature)
        {
            int direction = Mathf.Repeat(_launchTime * .85f, 2f) < 1f ? 1 : -1;
            var result = new LaunchResult(spec, signature, _charge, direction);
            _committedLaunch = result;
            _committedLaunchAt = Time.unscaledTime;
            _launchFullReadout = result.Readout + "\n" + result.BonusText;
            _launchCompactReadout = result.Compact;
            _launchPreviousBaseStatus = _launchCombinedStatus = null;
        }

        bool SubmitMeasuredOnlineLaunch(OnlineMatchState match)
        {
            if (!match || !match.CanSubmitLaunch) return false;
            var parts = OnlineParts(match, match.LocalSlot);
            if (parts == null) return false;
            var spec = Spec(parts, match.LocalDirection);
            float quality = OnlineLaunchRules.QualityFromCharge(_charge);
            var signature = new LaunchSignature
            {
                Rpm = BattleTuning.LaunchRpm(spec, quality), Angle = _tilt, Aim = _aim,
                Quality = quality, Direction = match.LocalDirection
            };
            if (!_online.SubmitLaunch(signature, _charge)) return false;
            CaptureLaunchFeedback(spec, signature);
            _audio.UiClick();
            return true;
        }

        void PresentOnlineLaunch(OnlineMatchState match)
        {
            bool submitted = match.LocalSlot >= 0 && match.GetLaunched(match.LocalSlot);
            string status = submitted ? "Launch received • waiting for other players" :
                match.LocalLaunchPending ? "Launch sent • awaiting confirmation" :
                !match.CanSubmitLaunch ? "Launch window closed • waiting for lobby" :
                $"Online launch  •  {match.RemainingLaunchSeconds:F0}s  •  tilt {_tilt:F0}°  •  " + LaunchControls();
            if (_committedLaunch.HasValue && (submitted || match.LocalLaunchPending))
                _hud.ShowCommittedLaunch(_committedLaunch.Value, _aim, status, Time.unscaledTime - _committedLaunchAt);
            else
            {
                _hud.ShowLaunch(_charge, _aim, status);
                _hud.SetLaunchInteractable(match.CanSubmitLaunch);
            }
            int mask=0;
            for(int i=0;i<match.CompetitorCount;i++)if(match.GetLaunched(i))mask|=1<<i;
            if(match.LocalLaunchPending&&_committedLaunch.HasValue)mask|=1<<8;
            if(mask!=_onlineLaunchRosterMask)
            {
                _onlineLaunchRosterMask=mask;
                var lines=new string[match.CompetitorCount];
                for(int i=0;i<lines.Length;i++)
                {
                    bool local=i==match.LocalSlot;
                    string result=local&&!match.GetLaunched(i)&&_committedLaunch.HasValue?
                        _committedLaunch.Value.Compact+" (sent)":OnlineLaunchLine(match,i);
                    lines[i]=$"{i+1:00} {(local?"YOU":"PLAYER")} • {result}";
                }
                _hud.ShowLaunchRoster(lines,match.LocalSlot);
            }
        }

        string LaunchBattleStatus(string status)
        {
            if (!_committedLaunch.HasValue) return status;
            bool full = Time.unscaledTime - _committedLaunchAt < LaunchFeedbackConfig.Current.ReadoutSeconds;
            if(full)_hud.ShowBattleLaunchMarker(_committedLaunch.Value.Charge,_committedLaunch.Value.Rating);
            else _hud.SetBattleLaunchRating(LaunchRating.Unknown);
            if (_launchCombinedStatus == null || _launchPreviousBaseStatus != status || _launchPreviousFull != full)
            {
                _launchPreviousBaseStatus = status;
                _launchPreviousFull = full;
                _launchCombinedStatus = full ? status + "\n" + _launchFullReadout : status + " • " + _launchCompactReadout;
            }
            return _launchCombinedStatus;
        }

        string OfflineLaunchLine(int slot)
        {
            if (_offlineLaunches == null || slot < 0 || slot >= _offlineLaunches.Length) return "";
            if (slot == 0 && _committedLaunch.HasValue)
            {
                var r = _committedLaunch.Value;
                return r.Readout + $" • Launch quality {r.Quality:P0} • {r.Rpm:N0} RPM";
            }
            var signature = _offlineLaunches[slot];
            return $"Launch quality {signature.Quality:P0} • {signature.Rpm:N0} RPM (AI timing unavailable)";
        }

        string OfflineLaunchRoster() => _offlineLaunches == null ? "" :
            string.Join("\n", Enumerable.Range(0, _offlineLaunches.Length)
                .Select(i => $"Slot {i + 1}: {OfflineLaunchLine(i)}"));

        string OnlineLaunchLine(OnlineMatchState match, int slot)
        {
            if (!match.GetLaunched(slot)) return "Awaiting launch";
            float quality = match.GetLaunchQuality(slot);
            if (match.TryGetLaunchTiming(slot, out float charge, out _))
                return $"Launch {charge:P0} • {LaunchFeedbackConfig.Current.Rate(charge).ToString().ToUpperInvariant()} • quality {quality:P0}";
            return $"Launch quality {quality:P0} (timing unavailable)";
        }
    }
}
