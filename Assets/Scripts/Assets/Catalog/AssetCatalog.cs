using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    [CreateAssetMenu(fileName = "AssetCatalog", menuName = "LLM VR/Database/Asset Catalog")]
    public class AssetCatalog : Registry<AssetDefinition>
    {
        //public IReadOnlyList<AssetDefinition> Assets => (IReadOnlyList<AssetDefinition>)entries;

        public IReadOnlyList<AssetDefinition> Assets =>
                                        entries?
                                        .Where(record => record != null && record.definition != null)
                                        .Select(record => record.definition)
                                        .ToList()
                                        ?? new List<AssetDefinition>();

        public bool TryGetById(string assetId, out AssetDefinition definition)
        {
            RegistryEntryDefinition foundDef;
            bool success =  TryGetById(assetId, out foundDef);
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

        protected override bool CleanupRemovedEntry(string id, string parentId, AssetDefinition definition)
        {
            // Nothing to do here for now, but this is where you would handle any cleanup logic when an asset is removed from the catalog.
            return true;
        }

        public bool RemoveCategoryReferences(string categoryId)
        {
            return ModifyAllAssetDefinitions(asset => asset.RemoveCategoryReference(categoryId));
        }

        public bool RemoveTagReferences(string tagId)
        {
            return ModifyAllAssetDefinitions(asset => asset.RemoveTagReference(tagId));
        }

        public bool RemoveOperationReferences(string operationId)
        {
            return ModifyAllAssetDefinitions(asset => asset.RemoveOperationReference(operationId));
        }

        private bool ModifyAllAssetDefinitions(Func<AssetDefinition, bool> modification)
        {
#if UNITY_EDITOR
            bool anyChanged = false;

            string[] guids = AssetDatabase.FindAssets("t:AssetDefinition");
            
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDefinition asset = AssetDatabase.LoadAssetAtPath<AssetDefinition>(path);

                if (asset == null)
                    continue;

                if (!modification(asset))
                    continue;

                EditorUtility.SetDirty(asset);
                anyChanged = true;
            }

            return anyChanged;
#else
            return false;
#endif
        }
    }
}
