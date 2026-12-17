using UnityEngine;

namespace ReDesign.Furniture
{
    [CreateAssetMenu(menuName = "ReDesign/Furniture Model")]
    public sealed class FurnitureData : ScriptableObject
    {
        public enum SupportSurface
        {
            Floor,
            Wall,
            Tabletop
        }

        [SerializeField] private string displayName;
        [SerializeField] private SupportSurface placement;
        [SerializeField] private GameObject prefab;
        [SerializeField] private Sprite preview;

        public string DisplayName => displayName;
        public SupportSurface Placement => placement;
        public GameObject Prefab => prefab;
        public Sprite Preview => preview;
    }
}
