using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "MaterialAsset", menuName = "LLM VR/Assets/Material Definition")]
    public class MaterialAssetDefinition : ResourceAssetDefinition
    {
        [SerializeField] private Material material;
        [LLMMetadataField("List of dominant colors in the material.")]
        [SerializeField] private List<Color> dominantColors = new();

        public Material Material => material;

        public IReadOnlyList<Color> DominantColors => dominantColors;

        protected override string GetAssetPath()
        {
            return material != null ? AssetDatabase.GetAssetPath(material) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "MaterialAssetDefinition";
        }
    }
}
