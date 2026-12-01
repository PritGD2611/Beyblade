using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Shared bounded tactical input wire format; no client-supplied force or elapsed time.</summary>
    public static class OnlineControlRules
    {
        public const int Quantization = 127;
        public const float SendIntervalSeconds = .1f;
        public const float StaleSeconds = .35f;

        public static bool TryQuantize(Vector2 direction, out int x, out int y)
        {
            x = y = 0;
            if (!OnlineLaunchRules.Finite(direction.x) || !OnlineLaunchRules.Finite(direction.y)) return false;
            // Scale first to avoid overflowing sqrMagnitude on extremely large finite inputs.
            float largest = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            if (largest > 1f) direction /= largest;
            direction = Vector2.ClampMagnitude(direction, 1f);
            x = Mathf.RoundToInt(direction.x * Quantization);
            y = Mathf.RoundToInt(direction.y * Quantization);
            return true;
        }

        public static bool TryDecode(int x, int y, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (x < -Quantization || x > Quantization || y < -Quantization || y > Quantization) return false;
            // Rounding a unit vector may exceed the quantization radius by at most sqrt(.5).
            if (x * x + y * y > (Quantization + 1) * (Quantization + 1)) return false;
            direction = Vector2.ClampMagnitude(new Vector2(x, y) / Quantization, 1f);
            return true;
        }

        public static bool IsFresh(int sentTick, int currentTick, int maxAgeTicks)
        {
            int age = unchecked(currentTick - sentTick);
            return maxAgeTicks >= 0 && age >= 0 && age <= maxAgeTicks;
        }
    }

    /// <summary>One bounded mailbox per player. Only the newest valid intent is retained.
    /// The forward host tick samples the mailbox; expired input is neutral even if packets stop.</summary>
    internal sealed class OnlineControlInbox
    {
        private Vector2 _direction;
        private int _sentTick;
        public int Sequence { get; private set; }

        public bool TryQueue(int sequence, int x, int y, int sentTick, int currentTick, int maxAgeTicks)
        {
            if (sequence <= Sequence || !OnlineControlRules.IsFresh(sentTick, currentTick, maxAgeTicks) ||
                !OnlineControlRules.TryDecode(x, y, out var direction)) return false;
            // A newer sequence cannot move the source timestamp backwards.
            if (Sequence != 0 && unchecked(sentTick - _sentTick) < 0) return false;
            Sequence = sequence;
            _direction = direction;
            _sentTick = sentTick;
            return true;
        }

        public Vector2 Sample(int currentTick, int maxAgeTicks) =>
            Sequence != 0 && OnlineControlRules.IsFresh(_sentTick, currentTick, maxAgeTicks)
                ? _direction : Vector2.zero;

        public void Reset()
        {
            Sequence = 0;
            _sentTick = 0;
            _direction = Vector2.zero;
        }
    }
}
