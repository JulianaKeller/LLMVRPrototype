using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "ParticleSystemAsset", menuName = "LLM VR/Assets/Particle System Definition")]
    public class ParticleSystemAssetDefinition : AssetDefinition
    {
        [Header("Particle System")]
        [SerializeField] private GameObject prefab;

        public GameObject Prefab => prefab;

        protected override string GetAssetPath()
        {
            return prefab != null ? AssetDatabase.GetAssetPath(prefab) : string.Empty;
        }

        public override string DefinitionType()
        {
            return "ParticleSystemAssetDefinition";
        }
    }
}