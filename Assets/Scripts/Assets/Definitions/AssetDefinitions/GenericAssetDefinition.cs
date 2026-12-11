using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "GenericAsset", menuName = "LLM VR/Assets/Generic Definition")]
    public class GenericAssetDefinition : AssetDefinition
    {
        [Header("Source")]
        [SerializeField] private Object sourceAsset;

        public Object SourceAsset => sourceAsset;

        protected override string GetAssetPath()
        {
            return sourceAsset != null ? AssetDatabase.GetAssetPath(sourceAsset) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "GenericAssetDefinition";
        }
    }
}