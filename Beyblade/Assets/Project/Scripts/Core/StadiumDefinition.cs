using UnityEngine;

namespace BeybladeCombat
{
    [CreateAssetMenu(menuName = "Beyblade Combat/Stadium")]
    public sealed class StadiumDefinition : ScriptableObject
    {
        public string Id, DisplayName;
        [TextArea] public string Description;
        public StadiumSpec Spec;
        public GameObject Model;
    }
}
