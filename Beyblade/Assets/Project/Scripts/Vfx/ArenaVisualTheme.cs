using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Presentation-only stadium palette and surface tuning. Does not contain gameplay statistics.</summary>
    [CreateAssetMenu(menuName="Beyblade/VFX/Arena Visual Theme")]
    public sealed class ArenaVisualTheme : ScriptableObject
    {
        [SerializeField] string _stadiumId = "fallback";
        [SerializeField] Color _floor = new Color(.12f,.17f,.23f);
        [SerializeField] Color _alloy = new Color(.19f,.25f,.32f);
        [SerializeField] Color _primary = new Color(.12f,.72f,.95f);
        [SerializeField] Color _secondary = new Color(1f,.46f,.12f);
        [SerializeField, Range(0f,1f)] float _metallic = .62f;
        [SerializeField, Range(0f,1f)] float _smoothness = .64f;
        [SerializeField, Range(0f,1f)] float _wear = .30f;
        [SerializeField, Range(0f,2f)] float _pattern = .45f;
        [SerializeField, Range(0f,3f)] float _ringGain = 1.55f;
        public string StadiumId => _stadiumId;
        public Color Floor => _floor;
        public Color Alloy => _alloy;
        public Color Primary => _primary;
        public Color Secondary => _secondary;
        public float Metallic => _metallic;
        public float Smoothness => _smoothness;
        public float Wear => _wear;
        public float Pattern => _pattern;
        public float RingGain => _ringGain;

        /// <summary>Resolve a catalog ID without requiring a new catalog or changing its fingerprint.</summary>
        public static string ResourceKey(string id)
        {
            switch(id)
            {
                case "standard": return "Circuit";
                case "attack": return "Rift";
                case "bank": return "Vortex";
                default: return "Fallback";
            }
        }

        /// <summary>Returns the shared authored palette, or an owned safe fallback.</summary>
        public static ArenaVisualTheme Resolve(string id, out bool owned)
        {
            var theme = Resources.Load<ArenaVisualTheme>("Vfx/"+ResourceKey(id)+"Theme");
            if (!theme) theme = Resources.Load<ArenaVisualTheme>("Vfx/FallbackTheme");
            owned = !theme;
            return theme ? theme : CreateInstance<ArenaVisualTheme>();
        }
    }
}
