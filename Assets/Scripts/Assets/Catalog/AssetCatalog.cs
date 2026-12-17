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

        private Dictionary<string, AssetDefinition> assetsByGuid;

        protected override void OnIndexRebuilt()
        {
            RebuildAssetGuidIndex();
        }

        private void OnEnable()
        {
            RebuildIndex();
        }

        private void OnValidate()
        {
            RebuildIndex();
        }

        private void RebuildAssetGuidIndex()
        {
            assetsByGuid = new Dictionary<string, AssetDefinition>(StringComparer.OrdinalIgnoreCase);

#if UNITY_EDITOR
            foreach (AssetDefinition definition in GetValidAssetDefinitions())
            {
                if (definition == null)
                    continue;

                string assetPath = definition.GetAssetPath();

                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    Debug.LogWarning($"Asset definition '{definition.Id}' has no valid asset path.", definition);
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(assetPath);

                if (string.IsNullOrWhiteSpace(guid))
                {
                    Debug.LogWarning($"Could not resolve a Unity Asset GUID for definition '{definition.Id}' at '{assetPath}'.", definition);
                    continue;
                }

                if (assetsByGuid.TryGetValue(guid, out AssetDefinition existingDefinition))
                {
                    Debug.LogError(
                        $"Multiple asset definitions reference the same Unity asset GUID '{guid}'. " +
                        $"Definitions: '{existingDefinition.Id}' and '{definition.Id}'. " +
                        $"Only one AssetDefinition is allowed per Unity asset.",
                        this);

                    // Exclude the ambiguous GUID from the index.
                    assetsByGuid.Remove(guid);
                    continue;
                }

                assetsByGuid.Add(guid, definition);
            }
#endif
        }

        private List<AssetDefinition> GetValidAssetDefinitions()
        {
            return entries?
                .Where(record => record != null && record.definition != null)
                .Select(record => record.definition)
                .ToList()
                ?? new List<AssetDefinition>();
        }

        public bool TryGetByAssetGuid(string assetGuid, out AssetDefinition definition)
        {
            definition = null;

            if (string.IsNullOrWhiteSpace(assetGuid))
                return false;

            if (assetsByGuid == null)
                RebuildIndex();

            return assetsByGuid.TryGetValue(assetGuid.Trim(), out definition);
        }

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
            if (asset == null)
                return;

            string assetPath = asset.GetAssetPath();

            if (string.IsNullOrWhiteSpace(assetPath))
            {
                Debug.LogWarning($"Cannot register asset definition '{asset.Id}': its asset path is empty.", asset);
                return;
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);

            if (string.IsNullOrWhiteSpace(guid))
            {
                Debug.LogWarning($"Cannot register asset definition '{asset.Id}': its Unity Asset GUID could not be resolved.", asset);
                return;
            }

            if (assetsByGuid == null)
                RebuildIndex();

            if (assetsByGuid.TryGetValue(guid, out AssetDefinition existingDefinition))
            {
                if (existingDefinition == asset)
                    return;

                Debug.LogError(
                    $"Cannot register '{asset.Id}'. Unity asset '{assetPath}' already has definition '{existingDefinition.Id}'.",
                    asset);

                return;
            }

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
