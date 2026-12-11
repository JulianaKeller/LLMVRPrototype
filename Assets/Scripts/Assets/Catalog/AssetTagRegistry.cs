using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "AssetTagRegistry", menuName = "LLM VR/Database/Tag Registry")]
    public class AssetTagRegistry : Registry<AssetTagDefinition>
    {
        //public IReadOnlyList<AssetTagDefinition> Tags => (IReadOnlyList<AssetTagDefinition>)entries;

        public IReadOnlyList<AssetTagDefinition> Tags => entries?
                                            .Where(record => record != null && record.definition != null)
                                            .Select(record => record.definition)
                                            .ToList()
                                            ?? new List<AssetTagDefinition>();

        protected override string GetParentId(AssetTagDefinition entry)
        {
            return entry.ParentTag?.TagId;
        }

        public bool TryGetById(string tagId, out AssetTagDefinition definition)
        {
            definition = null;
            if (base.TryGetById(tagId, out RegistryEntryDefinition baseDefinition) && baseDefinition is AssetTagDefinition tagDef)
            {
                definition = tagDef;
                return true;
            }
            return false;
        }

        public bool RegisterTag(AssetTagDefinition tag)
        {
            return base.RegisterEntry(tag);
        }

        public bool UnregisterTag(AssetTagDefinition tag)
        {
            return base.UnregisterEntry(tag);
        }

        protected override bool CleanupRemovedEntry(
            string id,
            string parentId,
            AssetTagDefinition definition)
        {
            try
            {
                AssetTagDefinition newParent = null;

                if (!string.IsNullOrWhiteSpace(parentId))
                    TryGetById(parentId, out newParent);

                // Reparent direct children.
                foreach (RegistryEntry<AssetTagDefinition> record in entries)
                {
                    if (record == null ||
                        record.definition == null ||
                        !string.Equals(record.parentId, id, StringComparison.OrdinalIgnoreCase))
                        continue;

                    record.definition.SetParentTag(newParent);
                    record.parentId = newParent?.TagId;

                    UnityEditor.EditorUtility.SetDirty(record.definition);
                }

                // Remove references from all asset definitions.
                AssetDatabaseAccessor.AssetCatalog.RemoveTagReferences(id);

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
