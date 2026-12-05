using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Presentation-only finish cues and bounded celebration budgets.</summary>
    [CreateAssetMenu(menuName="Beyblade/VFX/Finish Profile")]
    public sealed class FinishVfxProfile : ScriptableObject
    {
        [SerializeField, Range(4,32)] int _celebrationPieces=24;
        [SerializeField, Range(0,16)] int _burstPieces=12;
        [SerializeField, Range(.2f,1.5f)] float _terminalLifetime=.64f;
        [SerializeField, Range(.3f,2f)] float _celebrationLifetime=1.25f;
        [SerializeField, Range(.1f,1f)] float _reducedLifetime=.45f;
        [SerializeField, Range(.2f,1.5f)] float _terminalRadius=.92f;
        [SerializeField, Range(.2f,1.5f)] float _winnerRadius=.76f;
        [SerializeField, Range(0,4)] float _ringGain=2.5f;
        [SerializeField, Range(0,4)] float _particleGain=2.4f;
        [SerializeField, Range(0,.35f)] float _celebrationDelay=.14f;
        public int CelebrationPieces=>Mathf.Clamp(_celebrationPieces,4,32);
        public int BurstPieces=>Mathf.Clamp(_burstPieces,0,16);
        public float TerminalLifetime=>Mathf.Clamp(_terminalLifetime,.2f,1.5f);
        public float CelebrationLifetime=>Mathf.Clamp(_celebrationLifetime,.3f,2f);
        public float ReducedLifetime=>Mathf.Clamp(_reducedLifetime,.1f,1f);
        public float TerminalRadius=>Mathf.Clamp(_terminalRadius,.2f,1.5f);
        public float WinnerRadius=>Mathf.Clamp(_winnerRadius,.2f,1.5f);
        public float RingGain=>Mathf.Clamp(_ringGain,0,4);
        public float ParticleGain=>Mathf.Clamp(_particleGain,0,4);
        public float CelebrationDelay=>Mathf.Clamp(_celebrationDelay,0,.35f);

        /// <summary>Mirrors the authoritative terminal contract, rejecting inconsistent requests.</summary>
        public static bool ValidOutcome(int winner,FinishReason reason) =>
            reason==FinishReason.Draw ? winner==-1 :
            (winner==0||winner==1) && (reason==FinishReason.Burst||reason==FinishReason.RingOut||
                reason==FinishReason.SpinOut||reason==FinishReason.Timeout);
    }
}
