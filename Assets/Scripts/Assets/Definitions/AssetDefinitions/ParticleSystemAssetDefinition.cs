using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "ParticleSystemAsset", menuName = "LLM VR/Assets/Particle System Definition")]
    public class ParticleSystemAssetDefinition : PrefabAssetDefinition
    {

        public override string DefinitionType()
        {
            return "ParticleSystemAssetDefinition";
        }
    }
}