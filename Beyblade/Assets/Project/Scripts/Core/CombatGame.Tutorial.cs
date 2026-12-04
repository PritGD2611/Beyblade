using System;
using UnityEngine.InputSystem;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        const string TutorialEntry = "How to play";
        const string TutorialIndexAction = "Tutorial sections";
        const string TutorialExitAction = "Return from tutorial";
        const string TutorialPreviousAction = "Previous section";
        const string TutorialNextAction = "Next section";
        static readonly string[] TutorialSections =
        {
            "01 / Quick start and controls", "02 / Launch and tilt",
            "03 / Stats and live values", "04 / Parts",
            "05 / Movement and momentum", "06 / Hits and recoil",
            "07 / Wins, losses and placement", "08 / Types, strategy and online"
        };

        bool _tutorialFromSettings;
        int _tutorialSection = -1;

        bool HandleTutorialAction(string action)
        {
            if (_screen != ScreenMode.Tutorial)
            {
                if (action != TutorialEntry || (_screen != ScreenMode.Menu && _screen != ScreenMode.Settings))
                    return false;
                _tutorialFromSettings = _screen == ScreenMode.Settings;
                ShowTutorialSection(-1);
                return true;
            }

            // This screen is read-only; no ordinary game actions may pass through.
            if (action == TutorialExitAction) CloseTutorial();
            else if (action == TutorialIndexAction) ShowTutorialSection(-1);
            else if (action == TutorialPreviousAction && _tutorialSection > 0)
                ShowTutorialSection(_tutorialSection - 1);
            else if (action == TutorialNextAction && _tutorialSection >= 0 && _tutorialSection < TutorialSections.Length - 1)
                ShowTutorialSection(_tutorialSection + 1);
            else
            {
                int index = Array.IndexOf(TutorialSections, action);
                if (index >= 0) ShowTutorialSection(index);
            }
            return true;
        }

        void UpdateTutorialNavigation(Keyboard keyboard)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (_tutorialSection >= 0) ShowTutorialSection(-1);
                else CloseTutorial();
            }
        }

        void CloseTutorial()
        {
            _tutorialSection = -1;
            if (_tutorialFromSettings) Settings();
            else Menu();
            _hud.RestoreMenuActionFocus(TutorialEntry);
        }

        void ShowTutorialSection(int index)
        {
            int previous = _tutorialSection;
            _tutorialSection = index;
            if (index < 0)
            {
                var actions = new string[TutorialSections.Length + 1];
                actions[0] = TutorialExitAction;
                Array.Copy(TutorialSections, 0, actions, 1, TutorialSections.Length);
                Show(ScreenMode.Tutorial, TutorialEntry,
                    "FIELD GUIDE • READ ONLY\nChoose a section. Mouse wheel / PgUp / PgDn scroll; arrows or gamepad select. Escape returns.", actions);
                _hud.PinPrimaryActions(1);
                _hud.RestoreMenuActionFocus(previous >= 0 ? TutorialSections[previous] : TutorialSections[0]);
                return;
            }

            // Only the section-index button is docked, leaving maximum reading
            // space at compact resolutions and 125% HUD scale.
            var navigation = new System.Collections.Generic.List<string> { TutorialIndexAction };
            if (index > 0) navigation.Add(TutorialPreviousAction);
            if (index < TutorialSections.Length - 1) navigation.Add(TutorialNextAction);
            navigation.Add(TutorialExitAction);
            Show(ScreenMode.Tutorial, TutorialSections[index], TutorialText(index), navigation.ToArray());
            _hud.PinPrimaryActions(1);
        }

        string TutorialText(int index)
        {
            var tuning = BattleTuning.Current;
            switch (index)
            {
                case 0:
                    return "QUICK START\nChoose Play or Practice, assemble a blade / ratchet / tip, choose an arena, then launch. Practice lets you refine timing and movement.\n\n" +
                        "LAUNCH\n" + LaunchControls() + "\n\nBATTLE\n" + BattleControls() +
                        "\nF3 toggles telemetry. Escape leaves the battle for the main menu.\n\nREPLAY\n" + ReplayControls() +
                        "\nPause is available in replay and simulation lab; it does not freeze a live match.\n\n" +
                        "MENU\nArrows / gamepad select; Enter / click activate; PgUp / PgDn scroll. In live action panels, Tab / Shift+Tab cycle actions and Ctrl+Tab activates the selected action. Rebind gameplay keys in Settings > Keyboard controls.";
                case 1:
                    var feedback = LaunchFeedbackConfig.Current;
                    float exampleCharge = LaunchFeedbackConfig.Target - .04f;
                    float exampleQuality = OnlineLaunchRules.QualityFromCharge(exampleCharge);
                    return $"TIMING\nThe marker travels back and forth from 0% to 100%. Press launch near the {LaunchFeedbackConfig.Target:P0} target. " +
                        "The game commits the displayed marker, aim and tilt. Timing quality is 1 − |marker − target| / target, clamped to 0–100%. " +
                        $"For example, a {exampleCharge:P0} marker gives {exampleQuality:P0} timing quality and a {feedback.Rate(exampleCharge)} rating. Higher quality raises starting RPM and stability.\n\n" +
                        "RATING (absolute marker error, percentage points)\n" +
                        $"Perfect ≤ {feedback.PerfectError * 100f:0.##} pp • Great ≤ {feedback.GreatError * 100f:0.##} pp\n" +
                        $"Good ≤ {feedback.GoodError * 100f:0.##} pp • Poor ≤ {feedback.PoorError * 100f:0.##} pp • Miss beyond Poor\n" +
                        $"The committed marker and detailed result are shown for {feedback.ReadoutSeconds:0.##} seconds, with a compact result afterward. " +
                        "The signed difference shows below/above target; EARLY/LATE accounts for whether the marker was rising or falling. " +
                        "RPM and stability bonuses compare the same top and tilt at minimum timing quality. A rating describes timing accuracy; it does not add a separate physical bonus. " +
                        "When raw timing is unavailable, only launch quality is shown.\n\n" +
                        "INITIAL RPM RANGE (current tuning)\n" +
                        $"Attack: {tuning.Attack.MinRpm:N0}–{tuning.Attack.MaxRpm:N0}\nDefense: {tuning.Defense.MinRpm:N0}–{tuning.Defense.MaxRpm:N0}\n" +
                        $"Stamina: {tuning.Stamina.MinRpm:N0}–{tuning.Stamina.MaxRpm:N0}\nBalance: {tuning.Balance.MinRpm:N0}–{tuning.Balance.MaxRpm:N0}\n\n" +
                        "AIM AND TILT\nAim (−45° to +45°) rotates your initial inward travel direction. Tilt (0° to 25°) increases initial travel speed, wobble and launch drop height; it reduces starting stability by 0.8 percentage points per degree. " +
                        $"Initial stability = 76% + 24% × timing quality − 0.8 percentage points × tilt in degrees, clamped to 0–100%, before landing. At 8° tilt, the example launch begins at {LaunchResult.InitialStability(exampleQuality, 8f):P0} stability. The launch tilt also influences curved drift through wobble and spin direction. " +
                        "Start with low tilt for endurance; use a controlled tilt and aim to approach an opponent.";
                case 2:
                    return "ASSEMBLED STATS\nAttack — offensive drive and hit potential.\nDefense — resistance to damage and knockback.\n" +
                        "Stamina — reduces continuous spin loss.\nBalance — helps stability recovery and resists instability.\n" +
                        "Mass (g) — total part mass; affects inertia, collision momentum and steering work.\n" +
                        "Spin direction — right/left rotation; reverses tilted drift and affects contact behavior.\n" +
                        "Grip — tip traction; influences initial travel, steering and surface loss.\nBurst resistance — helps the lock withstand shock.\n\n" +
                        "LIVE VALUES\nRPM — remaining spin speed; air drag, floor friction, steering, scraping and hits reduce it.\n" +
                        "Stability — upright support, 0–100%; wobble and low spin reduce it, gyro support permits recovery.\n" +
                        "Burst stress — accumulated lock shock, 0–100%; it recovers over time. Full stress causes a burst.\n" +
                        "Steering energy spent — cumulative rotational energy used by steering (joules), not a separate regenerating meter.";
                case 3:
                    return "BLADE\nSets collision radius and contributes mass, Attack, Defense, Stamina and Balance. Example: Ember Talon emphasizes attack; Aegis Ring emphasizes defense.\n\n" +
                        "RATCHET\nContributes mass, height, combat multipliers and lock resistance. Anchor 55 lowers the centre of mass and reinforces the lock; Feather 70 is a lighter endurance choice.\n\n" +
                        "TIP\nSets grip and contributes mass, height, Stamina, Balance and burst resistance. Rush Flat has high grip for movement; Glide Needle has low grip for endurance.\n\n" +
                        "Assembly adds part masses and combines the applicable multipliers. The weighted heights set the centre of mass. Check the assembled stats before choosing a strategy.";
                case 4:
                    return "STEERING\nHold the directional controls to move. Steering applies when grounded; it transfers positive linear work and tip slip losses from the top's spin energy. Low RPM or poor stability reduces steering effectiveness. " +
                        "Use short, deliberate inputs and release them when your travel path already leads toward your target.\n\n" +
                        TutorialMovementDetails();
                case 5:
                    return "CONTACT\nA direct closing hit transfers momentum; glancing or parallel movement does less. Relative approach, mass, contact angle, spin and part stats affect the outcome. " +
                        "Both tops can lose RPM and stability, and strong shocks can increase burst stress.\n\n" +
                        TutorialHitDetails() + "\n\nAvoid chasing a rival into the wall. Approach with useful speed, then create space for another strike.";
                case 6:
                    return $"SPIN-OUT\nA top is eliminated at {BattleTuning.StopRpm:F0} RPM or below; it then stops.\n\n" +
                        "BURST\nThe top's lock fails when burst stress reaches 100%.\n\nRING-OUT\nThe top escapes the arena boundary. A wall contact by itself is not an elimination.\n\n" +
                        $"PLACEMENT\nLast surviving top wins. Simultaneous eliminations share placement; if all remaining tops are eliminated together, the match draws. At the {tuning.MatchTimeoutSeconds:F0}s timeout, remaining tops rank by RPM, with a {BattleMatch.TimeoutTieRpm:F0} RPM tie margin.\n\n" +
                        $"KO CREDIT\nA burst or ring-out credits the most recent opponent contact within {tuning.KnockoutCreditSeconds:0.##} seconds. Spin-out does not award KO credit.";
                default:
                    return "ATTACK\nUse controlled movement, direct approaches and repeatable strikes.\n\nDEFENSE\nAbsorb hits, stay clear of the edge and counter when an opponent overextends.\n\n" +
                        "STAMINA\nPreserve spin, avoid unnecessary contact, and move when threatened.\n\nBALANCE\nAdapt between pressure, evasion and endurance.\n\n" +
                        "No type guarantees victory; launch timing, arena, opponents and part combinations matter.\n\n" +
                        "ONLINE\nJoin or host a room with 2–8 slots. Published parts have equal access; online battles do not grant SUPI rewards. The host resolves match physics. Use the same launch timing and loadout principles as offline.";
            }
        }

        string TutorialMovementDetails()
        {
            var config = CombatBalanceConfig.Current;
            return "MOVEMENT COST\nThe dissipative steering cost is weighted continuously by assembled stats and speed; " +
                "positive linear work must always be paid from spin energy. Typical archetype multipliers from current tuning:\n" +
                $"Attack {config.AttackMoveMultiplier:0.##}× • Balance 1×\nDefense {config.DefenseMoveMultiplier:0.##}× • Stamina {config.StaminaMoveMultiplier:0.##}×\n\n" +
                "MOMENTUM / CHARGE\nTravel in a smooth curved path while grounded. " +
                $"The base charge scale is {config.MomentumTurnDegrees:0}° of heading change at {config.MomentumMinSpeed:0.##} m/s or faster. " +
                $"Attack builds charge faster; Defense builds it more slowly. Turn at least {config.MomentumMinTurnRate:0.##}°/s to build charge. Charge falls when moving slowly, airborne or taking a hit; partial charge also leaks when traveling straight. A full charge can be held during a straight approach at sufficient speed. " +
                "At full charge, your next qualifying offensive hit consumes it for a critical. Stationary tops receive no momentum bonus.";
        }

        string TutorialHitDetails()
        {
            var config = CombatBalanceConfig.Current;
            return "RECOIL AND CRITICALS\nThe collision can push both tops apart. Defense resists damage and displacement, while Attack favors offensive pressure. " +
                "Both participants can lose spin in a clash; a clear aggressor deals damage and pays recoil, while a contested head-on hit distributes losses more evenly. " +
                $"A charged critical uses {config.CriticalDamageMultiplier:0.##}× damage, {config.CriticalKnockbackMultiplier:0.##}× knockback and {config.CriticalRecoilMultiplier:0.##}× attacker recoil modifiers. " +
                "Wall impacts and contested hits do not consume charge as offensive criticals.";
        }
    }
}
