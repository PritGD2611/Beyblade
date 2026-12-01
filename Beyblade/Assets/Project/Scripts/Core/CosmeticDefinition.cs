using UnityEngine;

namespace BeybladeCombat
{
    public enum CosmeticKind { Trail, Launch, Victory }
    // Default preserves the serialized value of every pre-fifth-pass cosmetic.
    public enum CosmeticVisual { Default=0, SpinHalo=1, CometWake=2, PrismIgnition=3, AuroraCoronation=4 }
    [CreateAssetMenu(menuName="Beyblade Combat/Cosmetic")]
    public sealed class CosmeticDefinition : ScriptableObject
    {
        public string Id, DisplayName;
        [TextArea] public string Description;
        public CosmeticKind Kind;
        [Min(0)] public int Price;
        [Min(1)] public int RequiredLevel=1;
        public Color Tint=Color.cyan;
        public GameObject Model;
        public CosmeticVisual Visual;
        // Existing saves/assets can have the original Ember ID without the new field.
        public CosmeticVisual EffectiveVisual =>
            Visual==CosmeticVisual.Default&&Id=="cosmetic_ember"?CosmeticVisual.SpinHalo:Visual;
    }
}
