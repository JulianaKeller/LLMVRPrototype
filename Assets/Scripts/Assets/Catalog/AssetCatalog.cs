using LLMVRPrototype.Assets;
using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype
{
    [CreateAssetMenu(fileName = "AssetCatalog", menuName = "LLM VR/Database/Asset Catalog")]
    public class AssetCatalog : Registry<AssetDefinition>
    {
        public IReadOnlyList<AssetDefinition> Assets => (IReadOnlyList<AssetDefinition>)entries;

        public bool TryGetById(string assetId, out AssetDefinition definition)
        {
            RegistryEntryDefinition foundDef;
            bool success =  entriesById.TryGetValue(assetId, out foundDef);
            if( foundDef is AssetDefinition assetDefinition)
            {
                definition = assetDefinition;
                return success;
            }
            definition = null;
            return false;
        }

        public List<AssetDefinition> GetEnabledAssets()
        {
            return (List<AssetDefinition>)base.GetEnabledEntries();
        }

        public void AddAsset(AssetDefinition asset)
        {
           base.RegisterEntry(asset);
        }
    }
}
