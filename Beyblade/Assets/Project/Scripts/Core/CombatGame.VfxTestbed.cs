using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        internal const string VfxTestbedFlag = "-vfxTestbed";
        internal static bool IsVfxTestbedAvailable => VfxTestbedAllowed(
            Application.isEditor, Debug.isDebugBuild, Environment.GetCommandLineArgs());
        internal static bool VfxTestbedAvailable => IsVfxTestbedAvailable;

        // Exact command-line opt-in; an ordinary release never exposes the entry.
        internal static bool VfxTestbedAllowed(bool editor, bool development, string[] args)
            => editor || development || (args != null && Array.Exists(args,
                arg => string.Equals(arg, VfxTestbedFlag, StringComparison.OrdinalIgnoreCase)));

        static readonly string[] VfxTestbedActions =
        {
            "Return to VFX quality",
            "Light impact", "Medium impact", "Heavy impact", "Wall hit", "Sparks",
            "Special Move: Astral Wings", "Special Move: Fire Phoenix", "Special Move: Storm Dragon",
            "Burst", "KO", "Victory", "Toggle quality tier", "Toggle post FX", "Toggle camera mode"
        };

        bool _vfxTestbedActive, _vfxTestbedCameraBefore, _vfxTestbedPostBefore;
        VfxQualityTier _vfxTestbedTierBefore;
        StadiumDefinition _vfxTestbedStadium;
        TopSpec _vfxTestbedSpecA, _vfxTestbedSpecB;
        TopState _vfxTestbedA, _vfxTestbedB;
        float _vfxTestbedScrapeRemaining, _vfxTestbedScrapeTime, _vfxTestbedScrapeAngle;
        string _vfxTestbedStatus;

        void OpenVfxTestbed()
        {
            if (!IsVfxTestbedAvailable || _vfxTestbedActive || _screen != ScreenMode.Settings || !_catalog || !_arena)
                return;

            // A separate visual loadout, taken from the real content catalog. No
            // equipment, selected parts, stadium selection or inventory is changed.
            var blades = _catalog.PartsOf(PartKind.Blade);
            var ratchets = _catalog.PartsOf(PartKind.Ratchet);
            var tips = _catalog.PartsOf(PartKind.Tip);
            var stadium = _catalog.Stadiums.FirstOrDefault(s => s && s.Model)
                ?? _catalog.Stadiums.FirstOrDefault(s => s);
            if (!stadium || blades.Length == 0 || ratchets.Length == 0 || tips.Length == 0)
            {
                Show(ScreenMode.Settings, "VFX testbed unavailable", "The visual catalog is incomplete.", "VFX quality", "Main menu");
                return;
            }

            var a = new[] { blades[0], ratchets[0], tips[0] };
            var b = new[] { blades[Mathf.Min(1, blades.Length - 1)], ratchets[0], tips[Mathf.Min(1, tips.Length - 1)] };
            _vfxTestbedSpecA = _catalog.Assemble(a[0], a[1], a[2], SpinDirection.Right);
            _vfxTestbedSpecB = _catalog.Assemble(b[0], b[1], b[2], SpinDirection.Left);
            _vfxTestbedStadium = stadium;
            _vfxTestbedTierBefore = VfxQualitySettings.Tier;
            _vfxTestbedPostBefore = VfxQualitySettings.PostFxEnabled;
            _vfxTestbedCameraBefore = _arena.DynamicCamera;
            _vfxTestbedActive = true;
            _vfxTestbedScrapeTime = 0f;
            _vfxTestbedStatus = "Ready — select an effect.";

            _arena.Build(stadium, a, b);
            _arena.SetSpinDirections(SpinDirection.Right, SpinDirection.Left);
            _arena.SetLocalSlot(0);
            _arena.SetVisible(true);
            _arena.SetCameraPhase(ArenaCameraPhase.Battle);
            ResetVfxTestbedPose();
            _arena.SetTestbedViewport(true);

            Show(ScreenMode.VfxTestbed, "VFX testbed", VfxTestbedBody(), VfxTestbedActions.Concat(AiVfxPreviewActions).ToArray());
            _hud.SetVfxTestbedLayout(true);
            _hud.PinPrimaryActions(1);
            _hud.RestoreMenuActionFocus("Light impact");
        }

        string VfxTestbedBody()
        {
            return "DEVELOPER PREVIEW — NO MATCH OR REWARDS\n" +
                $"{_vfxTestbedStadium.DisplayName} • {VfxQualitySettings.Tier} • Post FX {(VfxQualitySettings.PostFxEnabled ? "On" : "Off")}\n" +
                $"Camera {(_arena.DynamicCamera ? "Dynamic" : "Classic")} • {(_arena.ReducedMotion ? "Reduced motion" : "Full motion")}\n" +
                _vfxTestbedStatus + "\nPreview settings restore on exit.";
        }

        void VfxTestbedNotice(string status)
        {
            _vfxTestbedStatus = status;
            _hud.SetVfxTestbedBody(VfxTestbedBody());
        }

        void ResetVfxTestbedPose()
        {
            ResetAiVfxPreview();
            _arena.CancelPowerSurge();
            _vfxTestbedScrapeRemaining = 0f;
            float radius = _vfxTestbedStadium.Spec.Radius;
            float separation = Mathf.Min(radius * .32f,
                Mathf.Max(.04f, (_vfxTestbedSpecA.Radius + _vfxTestbedSpecB.Radius) * .65f));
            _vfxTestbedA = new TopState
            {
                Position = new Vector2(-separation, 0f), Rpm = 4500f, Stability = .9f,
                Grounded = true, ScrapingTime = _vfxTestbedScrapeTime
            };
            _vfxTestbedB = new TopState
            {
                Position = new Vector2(separation, 0f), Rpm = 4100f, Stability = .85f, Grounded = true
            };
            _arena.Render(_vfxTestbedA, _vfxTestbedB);
        }

        void VfxTestbedImpact(float impulse, bool wall)
        {
            ResetVfxTestbedPose();
            Vector2 point;
            if (wall)
            {
                float radius = _vfxTestbedStadium.Spec.Radius;
                _vfxTestbedA.Position = Vector2.right * Mathf.Max(0f, radius - _vfxTestbedSpecA.Radius);
                _vfxTestbedB.Position = Vector2.left * radius * .28f;
                point = Vector2.right * radius;
            }
            else
            {
                // The preview contact lies between the two visible blade edges.
                _vfxTestbedA.Position = Vector2.left * _vfxTestbedSpecA.Radius;
                _vfxTestbedB.Position = Vector2.right * _vfxTestbedSpecB.Radius;
                point = Vector2.zero;
            }
            _arena.Render(_vfxTestbedA, _vfxTestbedB);
            _arena.PreviewImpact(point, impulse, wall);
            VfxTestbedNotice($"{(wall ? "Wall" : "Top")} impact sample: {impulse:F3} N·s");
        }

        void VfxTestbedSpirit(int index, string name)
        {
            ResetVfxTestbedPose();
            bool started = _arena.TryPowerSurge(0, index, VfxQualitySettings.Tier == VfxQualityTier.Low);
            VfxTestbedNotice(started ? name + " preview — any input skips."
                : name + " preview unavailable under current presentation settings.");
        }

        void VfxTestbedFinish(FinishReason reason, string label)
        {
            ResetVfxTestbedPose();
            if (reason == FinishReason.Burst)
            {
                _vfxTestbedB.Burst = true;
                _vfxTestbedB.Rpm = 0f;
            }
            else if (reason == FinishReason.RingOut)
            {
                _vfxTestbedB.Out = true;
                _vfxTestbedB.Rpm = 0f;
                _vfxTestbedB.Position = Vector2.right * _vfxTestbedStadium.Spec.Radius * 1.015f;
            }
            else
            {
                _vfxTestbedB.Rpm = 0f;
            }
            _arena.Render(_vfxTestbedA, _vfxTestbedB);
            _arena.PreviewFinish(0, reason);
            VfxTestbedNotice(label + " — presentation sample only.");
        }

        bool HandleVfxTestbedAction(string action)
        {
            if (!_vfxTestbedActive)
            {
                if (action != "VFX testbed") return false;
                OpenVfxTestbed();
                return true;
            }

            // Consume every action in this isolated screen. None can reach the
            // regular coordinator dispatcher, gameplay, rewards or save actions.
            if(HandleAiVfxPreviewAction(action))return true;
            switch (action)
            {
                case "Return to VFX quality":
                case "Main menu":
                    CloseVfxTestbed(); VfxQualityMenu(); _hud.RestoreMenuActionFocus("VFX testbed"); break;
                case "Light impact": VfxTestbedImpact(.012f, false); break;
                case "Medium impact": VfxTestbedImpact(.050f, false); break;
                case "Heavy impact": VfxTestbedImpact(.140f, false); break;
                case "Wall hit": VfxTestbedImpact(.100f, true); break;
                case "Sparks":
                    ResetVfxTestbedPose();
                    _vfxTestbedScrapeAngle = Mathf.PI;
                    _vfxTestbedScrapeRemaining = _arena.ReducedMotion ? 0f : 1.5f;
                    VfxTestbedNotice(_arena.ReducedMotion ? "Scrape sample — moving sparks suppressed by reduced motion."
                        : "Grounded scrape sample — 1.5 seconds.");
                    break;
                case "Special Move: Astral Wings": VfxTestbedSpirit(0, "Astral Wings"); break;
                case "Special Move: Fire Phoenix": VfxTestbedSpirit(1, "Fire Phoenix"); break;
                case "Special Move: Storm Dragon": VfxTestbedSpirit(2, "Storm Dragon"); break;
                case "Burst": VfxTestbedFinish(FinishReason.Burst, "Burst"); break;
                case "KO": VfxTestbedFinish(FinishReason.RingOut, "Ring-out KO"); break;
                case "Victory": VfxTestbedFinish(FinishReason.SpinOut, "Victory"); break;
                case "Toggle quality tier":
                    _arena.CancelPowerSurge();
                    VfxQualitySettings.SetTier((VfxQualityTier)(((int)VfxQualitySettings.Tier + 1) % 4));
                    VfxTestbedNotice("Preview quality changed."); break;
                case "Toggle post FX":
                    _arena.CancelPowerSurge();
                    VfxQualitySettings.SetPostFx(!VfxQualitySettings.PostFxEnabled);
                    VfxTestbedNotice("Preview post FX changed."); break;
                case "Toggle camera mode":
                    _arena.SetDynamicCamera(!_arena.DynamicCamera);
                    VfxTestbedNotice("Preview camera changed."); break;
            }
            return true;
        }

        void UpdateVfxTestbed()
        {
            if (!_vfxTestbedActive) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseVfxTestbed(); VfxQualityMenu(); _hud.RestoreMenuActionFocus("VFX testbed");
                return;
            }
            _hud.RefreshVfxTestbedLayout();
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            if (!_arena.ReducedMotion)
            {
                if (!_vfxTestbedA.Burst && !_vfxTestbedA.Out)
                    _vfxTestbedA.Rotation = Mathf.Repeat(_vfxTestbedA.Rotation + 720f * dt, 360f);
                if (!_vfxTestbedB.Burst && !_vfxTestbedB.Out && _vfxTestbedB.Rpm > 0f)
                    _vfxTestbedB.Rotation = Mathf.Repeat(_vfxTestbedB.Rotation - 660f * dt, 360f);
            }
            if (_vfxTestbedScrapeRemaining > 0f)
            {
                float elapsed = Mathf.Min(dt, _vfxTestbedScrapeRemaining);
                _vfxTestbedScrapeRemaining -= elapsed;
                _vfxTestbedScrapeTime += elapsed;
                float orbit = Mathf.Max(.03f, _vfxTestbedStadium.Spec.Radius * .24f);
                const float angularSpeed = 2.1f;
                _vfxTestbedScrapeAngle += angularSpeed * elapsed;
                float c = Mathf.Cos(_vfxTestbedScrapeAngle), s = Mathf.Sin(_vfxTestbedScrapeAngle);
                _vfxTestbedA.Position = new Vector2(c, s) * orbit;
                _vfxTestbedA.Velocity = new Vector2(-s, c) * (orbit * angularSpeed);
                _vfxTestbedA.Stability = .32f;
                _vfxTestbedA.Wobble = 13f;
                _vfxTestbedA.ScrapingTime = _vfxTestbedScrapeTime;
                _vfxTestbedB.Position = Vector2.right * _vfxTestbedStadium.Spec.Radius * .52f;
            }
            else
            {
                _vfxTestbedA.Velocity = Vector2.zero;
                _vfxTestbedA.Stability = .9f;
                _vfxTestbedA.Wobble = 0f;
            }
            // Explicitly synthetic visual samples, never BattleSimulation snapshots.
            UpdateAiVfxPreview(dt);
            _arena.Render(_vfxTestbedA, _vfxTestbedB);
        }

        void CloseVfxTestbed()
        {
            if (!_vfxTestbedActive) return;
            ResetAiVfxPreview();
            _vfxTestbedActive = false;
            _vfxTestbedScrapeRemaining = 0f;
            if (_arena)
            {
                _arena.CancelPowerSurge();
                _arena.SetTestbedViewport(false);
                _arena.SetVisible(false);
                _arena.SetDynamicCamera(_vfxTestbedCameraBefore);
            }
            VfxQualitySettings.SetTier(_vfxTestbedTierBefore);
            VfxQualitySettings.SetPostFx(_vfxTestbedPostBefore);
            if (_hud) _hud.SetVfxTestbedLayout(false);
            _vfxTestbedStadium = null;
        }
    }
}
