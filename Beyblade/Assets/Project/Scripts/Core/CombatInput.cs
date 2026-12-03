using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeybladeCombat
{
    public enum CombatAction
    {
        Launch, AimLeft, AimRight, TiltUp, TiltDown,
        Pause, SpeedUp, SpeedDown, Restart, Return,
        BattleLeft, BattleRight, BattleUp, BattleDown
    }

    public enum CombatCaptureResult
    {
        Idle, Waiting, Rejected, Accepted, Cancelled, Releasing
    }

    /// <summary>
    /// Local keyboard settings. Launch, replay and battle are mutually exclusive contexts;
    /// each context must have unique keys. Escape, telemetry and room editing remain fixed.
    /// </summary>
    public sealed class CombatInput
    {
        public const string PreferenceKey = "BeybladeCombat.Keyboard.v1";
        private static readonly CombatAction[] Actions = (CombatAction[])Enum.GetValues(typeof(CombatAction));
        private static readonly Key[] Defaults =
        {
            Key.Space, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow,
            Key.Space, Key.UpArrow, Key.DownArrow, Key.R, Key.Enter,
            Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow
        };

        private readonly string preferenceKey;
        private Key[] bindings;
        private CombatAction captureAction;
        private bool waitingForRelease, releasing;
        public bool IsCapturing { get; private set; }
        public bool IsInputSuppressed => IsCapturing || releasing;
        public string CaptureMessage { get; private set; } = string.Empty;
        /// <summary>Explains any legacy F11 binding remapped for the fullscreen shortcut.</summary>
        public string BindingMigrationNotice { get; private set; } = string.Empty;

        public CombatInput() : this(PreferenceKey) { }

        /// <summary>Optional isolated preference key, useful for testing and separate profiles.</summary>
        public CombatInput(string preferenceKey)
        {
            if (string.IsNullOrWhiteSpace(preferenceKey))
                throw new ArgumentException("A preference key is required.", nameof(preferenceKey));
            this.preferenceKey = preferenceKey;
            bindings = (Key[])Defaults.Clone();
            Load();
        }

        public Key GetKey(CombatAction action) => bindings[Index(action)];
        public static Key GetDefaultKey(CombatAction action) => Defaults[Index(action)];

        public string GetBindingLabel(CombatAction action) => KeyLabel(GetKey(action));

        public bool Held(CombatAction action)
        {
            if (IsInputSuppressed) return false;
            var keyboard = Keyboard.current;
            var key = GetKey(action);
            return keyboard != null && !(key == Key.Enter && keyboard.altKey.isPressed) && keyboard[key].isPressed;
        }

        public bool Pressed(CombatAction action)
        {
            if (IsInputSuppressed) return false;
            var keyboard = Keyboard.current;
            var key = GetKey(action);
            return keyboard != null && !(key == Key.Enter && keyboard.altKey.isPressed) && keyboard[key].wasPressedThisFrame;
        }

        public float AimAxis => (Held(CombatAction.AimRight) ? 1f : 0f) -
                                (Held(CombatAction.AimLeft) ? 1f : 0f);
        public float TiltAxis => (Held(CombatAction.TiltUp) ? 1f : 0f) -
                                 (Held(CombatAction.TiltDown) ? 1f : 0f);
        /// <summary>Local directional intent; diagonal input has the same magnitude as cardinal input.</summary>
        public Vector2 BattleDirection => Vector2.ClampMagnitude(new Vector2(
            (Held(CombatAction.BattleRight) ? 1f : 0f) - (Held(CombatAction.BattleLeft) ? 1f : 0f),
            (Held(CombatAction.BattleUp) ? 1f : 0f) - (Held(CombatAction.BattleDown) ? 1f : 0f)), 1f);

        /// <summary>Rebinds and persists one action; failure leaves the prior map unchanged.</summary>
        public bool TryRebind(CombatAction action, Key key, out string error)
        {
            if (!Validate(bindings, action, key, out error)) return false;
            bindings[(int)action] = key;
            Save();
            return true;
        }

        public void ResetDefaults()
        {
            if (IsCapturing) CancelRebind();
            bindings = (Key[])Defaults.Clone();
            PlayerPrefs.DeleteKey(preferenceKey);
            PlayerPrefs.Save();
        }

        /// <summary>Starts capture; waits for held keys to be released before accepting a new press.</summary>
        public bool BeginRebind(CombatAction action)
        {
            if (IsInputSuppressed || !ValidAction(action)) return false;
            captureAction = action;
            waitingForRelease = true;
            IsCapturing = true;
            CaptureMessage = "Press a key for " + ActionLabel(action) + " (Esc cancels).";
            return true;
        }

        public void CancelRebind()
        {
            if (!IsCapturing) return;
            CompleteCapture("Binding unchanged.");
        }

        /// <summary>
        /// Poll once at the beginning of the coordinator Update, before all keyboard shortcuts.
        /// Consume the frame for every non-Idle result. Releasing also consumes the release frame.
        /// A rejected candidate leaves capture active for another attempt.
        /// </summary>
        public CombatCaptureResult PollCapture()
        {
            var keyboard = Keyboard.current;
            if (releasing)
            {
                if (keyboard == null || !AnyHeld(keyboard)) releasing = false;
                return CombatCaptureResult.Releasing;
            }
            if (!IsCapturing) return CombatCaptureResult.Idle;
            if (keyboard == null) return CombatCaptureResult.Waiting;

            if (waitingForRelease)
            {
                if (!AnyHeld(keyboard)) waitingForRelease = false;
                return CombatCaptureResult.Waiting;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CompleteCapture("Binding unchanged.");
                return CombatCaptureResult.Cancelled;
            }

            Key candidate = Key.None;
            int pressed = 0, held = 0;
            foreach (var control in keyboard.allKeys)
            {
                if (control.synthetic) continue;
                if (control.isPressed) held++;
                if (!control.wasPressedThisFrame) continue;
                pressed++;
                candidate = control.keyCode;
            }
            if (pressed == 0) return CombatCaptureResult.Waiting;

            if (pressed != 1 || held > 1)
            {
                CaptureMessage = "Press one key at a time.";
                waitingForRelease = true;
                return CombatCaptureResult.Rejected;
            }

            if (!TryRebind(captureAction, candidate, out string error))
            {
                CaptureMessage = error;
                waitingForRelease = true;
                return CombatCaptureResult.Rejected;
            }

            CompleteCapture(ActionLabel(captureAction) + " bound to " + KeyLabel(candidate) + ".");
            return CombatCaptureResult.Accepted;
        }

        public static string ActionLabel(CombatAction action)
        {
            switch (action)
            {
                case CombatAction.AimLeft: return "Aim left";
                case CombatAction.AimRight: return "Aim right";
                case CombatAction.TiltUp: return "Tilt up";
                case CombatAction.TiltDown: return "Tilt down";
                case CombatAction.SpeedUp: return "Replay speed up";
                case CombatAction.SpeedDown: return "Replay speed down";
                case CombatAction.Pause: return "Replay pause";
                case CombatAction.Restart: return "Replay restart";
                case CombatAction.Return: return "Return to results";
                case CombatAction.BattleLeft: return "Battle left";
                case CombatAction.BattleRight: return "Battle right";
                case CombatAction.BattleUp: return "Battle up";
                case CombatAction.BattleDown: return "Battle down";
                default: return action.ToString();
            }
        }

        // Only ordinary physical keys; excludes modifiers, Escape, Backspace, Tab,
        // F3 telemetry, F11 fullscreen, lock/system/media/IME keys and invalid enum values.
        public static bool IsBindableKey(Key key)
        {
            return key == Key.Space || key == Key.Enter ||
                   (key >= Key.Backquote && key <= Key.Digit0) ||
                   (key >= Key.LeftArrow && key <= Key.DownArrow) ||
                   (key >= Key.PageDown && key <= Key.Delete) ||
                   (key >= Key.NumpadEnter && key <= Key.Numpad9) ||
                   (key >= Key.F1 && key <= Key.F12 && key != Key.F3 && key != Key.F11);
        }

        private static bool Validate(Key[] map, CombatAction action, Key key, out string error)
        {
            if (!ValidAction(action))
            {
                error = "Unknown action.";
                return false;
            }
            if (!IsBindableKey(key))
            {
                error = KeyLabel(key) + " is reserved or unsupported. Choose another key.";
                return false;
            }
            int index = (int)action;
            int first = index < (int)CombatAction.Pause ? 0 :
                index < (int)CombatAction.BattleLeft ? (int)CombatAction.Pause : (int)CombatAction.BattleLeft;
            int end = first == 0 ? (int)CombatAction.Pause :
                first == (int)CombatAction.Pause ? (int)CombatAction.BattleLeft : Actions.Length;
            for (int i = first; i < end; i++)
            {
                if (i == index || map[i] != key) continue;
                error = KeyLabel(key) + " is already bound to " + ActionLabel(Actions[i]) + ".";
                return false;
            }
            error = string.Empty;
            return true;
        }

        private void Load()
        {
            string encoded = PlayerPrefs.GetString(preferenceKey, string.Empty);
            if (string.IsNullOrEmpty(encoded)) return;
            string[] parts = encoded.Split(';');
            // The existing key is deliberately retained: valid ten-action saves
            // keep every launch/replay binding, with four new defaults appended.
            int legacyCount = (int)CombatAction.BattleLeft;
            bool legacy = parts.Length == legacyCount;
            if (!legacy && parts.Length != Actions.Length) return;
            var candidate = (Key[])Defaults.Clone();
            var seen = new HashSet<CombatAction>();
            foreach (string entry in parts)
            {
                string[] pair = entry.Split('=');
                if (pair.Length != 2 || !Enum.TryParse(pair[0], out CombatAction action) ||
                    !ValidAction(action) || (legacy && (int)action >= legacyCount) || !seen.Add(action) ||
                    !Enum.TryParse(pair[1], out Key key) || (!IsBindableKey(key) && key != Key.F11))
                    return;
                candidate[(int)action] = key;
            }
            // Older versions allowed F11. Preserve every other binding and remap
            // only that key, preferring the action's original default when free.
            var remapped = new List<string>();
            foreach (var action in Actions)
            {
                int index = (int)action;
                if (candidate[index] != Key.F11) continue;
                Key replacement = Defaults[index];
                if (!Validate(candidate, action, replacement, out _))
                {
                    replacement = Key.None;
                    foreach (Key alternative in Enum.GetValues(typeof(Key)))
                    {
                        if (!Validate(candidate, action, alternative, out _)) continue;
                        replacement = alternative;
                        break;
                    }
                    if (replacement == Key.None) return;
                }
                candidate[index] = replacement;
                remapped.Add(ActionLabel(action) + ": F11 → " + KeyLabel(replacement));
            }
            foreach (var action in Actions)
                if (!Validate(candidate, action, candidate[(int)action], out _)) return;
            // Apply only the complete validated map, never a partially corrupt one.
            bindings = candidate;
            if (remapped.Count > 0)
            {
                BindingMigrationNotice = "F11 is now fullscreen. Updated keyboard bindings: " + string.Join("; ", remapped) + ".";
                Debug.Log(BindingMigrationNotice);
            }
            if (legacy || remapped.Count > 0) Save();
        }

        private void Save()
        {
            var entries = new string[Actions.Length];
            foreach (var action in Actions)
                entries[(int)action] = action + "=" + bindings[(int)action];
            PlayerPrefs.SetString(preferenceKey, string.Join(";", entries));
            PlayerPrefs.Save();
        }

        private void CompleteCapture(string message)
        {
            IsCapturing = false;
            waitingForRelease = false;
            releasing = true;
            CaptureMessage = message;
        }

        private static bool AnyHeld(Keyboard keyboard)
        {
            foreach (var control in keyboard.allKeys)
                if (!control.synthetic && control.isPressed) return true;
            return false;
        }

        private static string KeyLabel(Key key)
        {
            if (IsBindableKey(key) && Keyboard.current != null)
            {
                string label = Keyboard.current[key].displayName;
                if (!string.IsNullOrEmpty(label)) return label;
            }
            switch (key)
            {
                case Key.LeftArrow: return "Left Arrow";
                case Key.RightArrow: return "Right Arrow";
                case Key.UpArrow: return "Up Arrow";
                case Key.DownArrow: return "Down Arrow";
                default: return key.ToString();
            }
        }

        private static bool ValidAction(CombatAction action) => (int)action >= 0 && (int)action < Actions.Length;

        private static int Index(CombatAction action)
        {
            if (!ValidAction(action)) throw new ArgumentOutOfRangeException(nameof(action));
            return (int)action;
        }
    }
}
