using UnityEngine;
using UnityEditor;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "AudioSourceAsset", menuName = "LLM VR/Assets/Audio Source Definition")]
    public class AudioSourceAssetDefinition : PrefabAssetDefinition
    {
        //[Header("Audio Source")]
        

        public override string DefinitionType()
        {
            return "AudioSourceAssetDefinition";
        }
    }
}
