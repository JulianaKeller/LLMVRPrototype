using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "AudioAsset", menuName = "LLM VR/Assets/Audio Definition")]
    public class AudioAssetDefinition : ResourceAssetDefinition
    {
        [SerializeField] private AudioClip audioClip;

        public AudioClip AudioClip => audioClip;

        protected override string GetAssetPath()
        {
            return audioClip != null ? AssetDatabase.GetAssetPath(audioClip) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "AudioAssetDefinition";
        }
    }
}
