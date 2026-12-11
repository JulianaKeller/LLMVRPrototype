using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "LightAsset", menuName = "LLM VR/Assets/Light Definition")]
    public class LightAssetDefinition : AssetDefinition
    {
        [Header("Light")]
        [SerializeField] private GameObject prefab;

        public GameObject Prefab => prefab;

        protected override string GetAssetPath()
        {
            return prefab != null ? AssetDatabase.GetAssetPath(prefab) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "LightAssetDefinition";
        }
    }
}