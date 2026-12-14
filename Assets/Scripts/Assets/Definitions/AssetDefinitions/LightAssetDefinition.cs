using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "LightAsset", menuName = "LLM VR/Assets/Light Definition")]
    public class LightAssetDefinition : PrefabAssetDefinition
    {

        public override string DefinitionType()
        {
            return "LightAssetDefinition";
        }
    }
}