using UnityEngine;

namespace BeybladeCombat
{
    [CreateAssetMenu(menuName = "Beyblade Combat/Part")]
    public sealed class TopPart : ScriptableObject
    {
        public string Id, DisplayName;
        [TextArea] public string Description;
        public PartKind Kind;
        [Min(0)] public int Price, RequiredLevel = 1;
        [Min(0)] public float Mass = .015f;
        [Min(.001f)] public float Radius = .032f, Height = .012f;
        [Min(.1f)] public float Grip = 1, Attack = 1, Defense = 1, Stamina = 1, Balance = 1, BurstResistance = 1;
        public GameObject Model;
        // Measured mesh radius in imported metres; presentation only, not a simulation stat.
        [Min(0)] public float AuthoredVisualRadius;
        public Color Accent = Color.white;
    }
}
