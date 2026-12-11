using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AppUI.UI;
using UnityEngine;

namespace LLMVRPrototype
{
    [CreateAssetMenu(fileName = "AssetCategoryRegistry", menuName = "LLM VR/Database/Category Registry")]
    public class AssetCategoryRegistry : Registry<AssetCategoryDefinition>
    {

        //public IReadOnlyList<AssetCategoryDefinition> Categories => entries?.OfType<AssetCategoryDefinition>().ToList() ?? new List<AssetCategoryDefinition>();

        public IReadOnlyList<AssetCategoryDefinition> Categories => entries?
                                                    .Where(record => record != null && record.definition != null)
                                                    .Select(record => record.definition)
                                                    .ToList()
                                                    ?? new List<AssetCategoryDefinition>();

        protected override string GetParentId(AssetCategoryDefinition entry)
        {
            return entry.ParentCategory?.CategoryId;
        }

        public bool TryGetById(string categoryId, out AssetCategoryDefinition definition)
        {
            definition = null;
            if (base.TryGetById(categoryId, out RegistryEntryDefinition baseDefinition) && baseDefinition is AssetCategoryDefinition categoryDef)
            {
                definition = categoryDef;
                return true;
            }
            return false;
        }

        public bool RegisterCategory(AssetCategoryDefinition category)
        {
            return base.RegisterEntry(category);
        }

        public bool UnregisterCategory(AssetCategoryDefinition category)
        {
            return base.UnregisterEntry(category);
        }

        public bool TryGetCategoryPath(string categoryId, out IReadOnlyList<string> categoryPath)
        {
            categoryPath = null;

            if (!TryGetById(categoryId, out AssetCategoryDefinition category))
                return false;

            List<string> path = new();
            HashSet<AssetCategoryDefinition> visited = new();

            AssetCategoryDefinition current = category;

            while (current != null)
            {
                // Prevent infinite loops caused by circular parent references
                if (!visited.Add(current))
                    return false;

                path.Add(current.DisplayName);
                current = current.ParentCategory;
            }

            path.Reverse();
            categoryPath = path;
            return true;
        }

        protected override bool CleanupRemovedEntry(
            string id,
            string parentId,
            AssetCategoryDefinition definition)
        {
            try
            {
                AssetCategoryDefinition newParent = null;

                if (!string.IsNullOrWhiteSpace(parentId))
                    TryGetById(parentId, out newParent);

                // Reparent direct children.
                foreach (RegistryEntry<AssetCategoryDefinition> record in entries)
                {
                    if (record == null ||
                        record.definition == null ||
                        !string.Equals(record.parentId, id, StringComparison.OrdinalIgnoreCase))
                        continue;

                    record.definition.SetParentCategory(newParent);
                    record.parentId = newParent?.CategoryId;

                    UnityEditor.EditorUtility.SetDirty(record.definition);
                }

                // Remove references from all asset definitions.
                AssetDatabaseAccessor.AssetCatalog.RemoveCategoryReferences(id);

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
        }
    }
}
