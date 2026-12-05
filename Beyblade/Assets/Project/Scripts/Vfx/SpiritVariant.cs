using UnityEngine;

namespace BeybladeCombat.Vfx
{
    public enum SpiritShape { Wings, Phoenix, Dragon }
    [CreateAssetMenu(menuName="Beyblade/VFX/Spirit Variant")]
    public sealed class SpiritVariant : ScriptableObject
    {
        [SerializeField] string _name="Astral Wings";
        [SerializeField] SpiritShape _shape;
        [SerializeField] Color _primary=new Color(.18f,.68f,1f);
        [SerializeField] Color _secondary=new Color(.85f,.95f,1f);
        [SerializeField] Color _lightning=new Color(.24f,1f,.62f);
        [SerializeField] string[] _bladeIds=System.Array.Empty<string>();
        public string Name=>_name;
        public SpiritShape Shape=>_shape;
        public Color Primary=>_primary;
        public Color Secondary=>_secondary;
        public Color Lightning=>_lightning;
        public bool Matches(string id)
        {
            if(string.IsNullOrEmpty(id)||_bladeIds==null)return false;
            foreach(var blade in _bladeIds)if(blade==id)return true;
            return false;
        }
    }
}
