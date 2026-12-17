using System.Collections.Generic;
using UnityEngine;

namespace ReDesign.Furniture
{
    [CreateAssetMenu(menuName = "ReDesign/Interior Style")]
    public sealed class StyleData : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private Color previewColor = Color.white;
        [SerializeField] private FurnitureData[] models;

        public string DisplayName => displayName;
        public Color PreviewColor => previewColor;
        public IReadOnlyList<FurnitureData> Models => models;
    }
}
