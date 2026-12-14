using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets.Assets
{
    [CreateAssetMenu(fileName = "TextureAsset", menuName = "LLM VR/Assets/Texture Definition")]
    public class TextureAssetDefinition : ResourceAssetDefinition
    {
        [SerializeField] private Texture texture;
        [LLMMetadataField("Representative colors found in the texture.")]
        [SerializeField] private List<Color> dominantColors = new();

        public Texture Texture => texture;

        public IReadOnlyList<Color> DominantColors => dominantColors;

        protected override string GetAssetPath()
        {
            return texture != null ? AssetDatabase.GetAssetPath(texture) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "TextureAssetDefinition";
        }
    }
}
