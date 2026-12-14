using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    /// <summary>
    /// Represents scene assets instantiated from a prefab.
    /// </summary>
    public abstract class PrefabAssetDefinition : SceneAssetDefinition
    {
        [Header("Prefab")]
        [SerializeField] private GameObject prefab;
        public GameObject Prefab => prefab;

        protected override string GetAssetPath()
        {
            return prefab != null ? AssetDatabase.GetAssetPath(prefab) : string.Empty;
        }
    }
}
