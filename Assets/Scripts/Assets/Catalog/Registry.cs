using LLMVRPrototype.EditorTools;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using LLMVRPrototype.Assets;

namespace LLMVRPrototype
{
    [Serializable]
    public class RegistryEntry<T> where T : RegistryEntryDefinition
    {
        public string id;
        public T definition;
        public string parentId;
    }

    public abstract class Registry<T> : ScriptableObject where T : RegistryEntryDefinition
    {
        [SerializeField] protected List<RegistryEntry<T>> entries = new();

        public IReadOnlyList<RegistryEntry<T>> Entries => entries;

        protected Dictionary<string, RegistryEntry<T>> entriesById;

        public event Action<T> EntryUnregistered;

        private bool isRebuilding;

        protected virtual void OnIndexRebuilt() { }

        protected bool TryGetById(string id, out RegistryEntryDefinition definition)
        {
            definition = null;

            if (entriesById == null)
                RebuildIndex();

            if (entriesById.TryGetValue(id?.Trim() ?? string.Empty, out RegistryEntry<T> record))
            {
                definition = record?.definition;
                return definition != null;
            }

            return false;
        }

        public bool ContainsId(string id)
        {
            return TryGetById(id, out _);
        }

        public bool ContainsNameFuzzy(string displayName, out string id)
        {
            id = string.Empty;

            if (string.IsNullOrWhiteSpace(displayName) || entries == null)
                return false;

            List<T> definitions = GetValidDefinitions();

            List<TaxonomySearchUtility.SearchResult<T>> results =
                TaxonomySearchUtility.Search(
                    definitions,
                    displayName,
                    entry => entry.DisplayName,
                    entry => entry.Id,
                    entry => entry.Synonyms,
                    maxResults: 1);

            if (results.Count == 0)
                return false;

            id = results[0].Definition.Id;
            return true;
        }

        public bool ContainsName(string displayName, out string id)
        {
            id = string.Empty;

            if (string.IsNullOrWhiteSpace(displayName))
                return false;

            foreach (T entry in GetValidDefinitions())
            {
                if (NamingUtilities.NamesMatch(entry.DisplayName, displayName))
                {
                    id = entry.Id;
                    return true;
                }

                foreach (string synonym in entry.Synonyms)
                {
                    if (NamingUtilities.NamesMatch(synonym, displayName))
                    {
                        id = entry.Id;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the parent ID of a definition.
        /// Override in registries that support hierarchical definitions.
        /// </summary>
        protected virtual string GetParentId(T entry) => null;

        /// <summary>
        /// Performs cleanup when a definition is removed, either explicitly
        /// or because its ScriptableObject asset is missing.
        ///
        /// The definition parameter is null when the asset has already been deleted.
        /// Return false if cleanup fails, so the registry record is retained.
        /// </summary>
        protected virtual bool CleanupRemovedEntry(string id, string parentId, T definition)
        {
            return true;
        }

        /// <summary>
        /// Rebuilds the registry index and removes missing definitions.
        /// Also refreshes parent IDs for existing definitions.
        /// </summary>
        public void RebuildIndex()
        {
            if (isRebuilding)
                return;

            isRebuilding = true;

            try
            {
                entries ??= new List<RegistryEntry<T>>();

                // Refresh metadata for definitions that still exist.
                //RefreshEntryMetadata();

                // Clean up missing definitions before rebuilding the index.
                RemoveMissingDefinitions();

                // Cleanup may have changed parent relationships.
                RefreshEntryMetadata();

                RebuildIdEntryIndex();

                OnIndexRebuilt();
            }
            finally
            {
                isRebuilding = false;
            }
        }

        private void RefreshEntryMetadata()
        {
            bool changed = false;

            foreach (RegistryEntry<T> record in entries)
            {
                if (record == null || record.definition == null)
                    continue;

                string currentId = record.definition.Id?.Trim();

                if (string.IsNullOrWhiteSpace(currentId))
                    continue;

                string currentParentId = GetParentId(record.definition);

                if (!string.Equals(record.id, currentId, StringComparison.Ordinal) ||
                    !string.Equals(record.parentId, currentParentId, StringComparison.Ordinal))
                {
                    record.id = currentId;
                    record.parentId = currentParentId;
                    changed = true;
                }
            }

            if (changed)
                MarkDirty();
        }

        private void RebuildIdEntryIndex()
        {
            entriesById = new Dictionary<string, RegistryEntry<T>>(StringComparer.OrdinalIgnoreCase);

            foreach (RegistryEntry<T> record in entries)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.id))
                    continue;

                string id = record.id.Trim();

                if (!entriesById.TryAdd(id, record))
                    Debug.LogWarning($"Duplicate entry ID '{id}' in registry '{name}'.", this);
            }
        }

        /// <summary>
        /// Removes records whose ScriptableObject references are missing.
        /// The ID and parent ID remain available in the serialized registry record.
        /// </summary>
        private void RemoveMissingDefinitions()
        {
            List<RegistryEntry<T>> missingEntries = entries
                .Where(record => record == null || record.definition == null)
                .ToList();

            if (missingEntries.Count == 0)
                return;

            int removedCount = 0;

            foreach (RegistryEntry<T> record in missingEntries)
            {
                // A completely missing record has no recoverable ID.
                if (record == null)
                {
                    entries.Remove(record);
                    removedCount++;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(record.id))
                {
                    Debug.LogWarning(
                        $"Cannot clean up a missing definition in registry '{name}' because its ID is empty.",
                        this);
                    continue;
                }

                bool cleanupSucceeded;

                try
                {
                    cleanupSucceeded = CleanupRemovedEntry(
                        record.id,
                        record.parentId,
                        null);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                    cleanupSucceeded = false;
                }

                if (!cleanupSucceeded)
                {
                    Debug.LogWarning(
                        $"Cleanup failed for missing definition '{record.id}' in registry '{name}'. The registry record was retained.",
                        this);
                    continue;
                }

                entries.Remove(record);
                removedCount++;
            }

            if (removedCount > 0)
            {
                MarkDirty();

                Debug.LogWarning(
                    $"Removed {removedCount} missing definitions from registry '{name}'.",
                    this);
            }
        }

        public IReadOnlyList<T> GetEnabledEntries()
        {
            return entries
                .Where(record => record != null && record.definition != null && record.definition.IsEnabled)
                .Select(record => record.definition)
                .ToList();
        }

        private List<T> GetValidDefinitions()
        {
            return entries
                .Where(record => record != null && record.definition != null)
                .Select(record => record.definition)
                .ToList();
        }

        private void AddEntry(T entryToAdd)
        {
            entries.Add(new RegistryEntry<T>
            {
                id = entryToAdd.Id.Trim(),
                definition = entryToAdd,
                parentId = GetParentId(entryToAdd)
            });

            MarkDirty();
            RebuildIndex();
        }

        protected bool RegisterEntry(T entryToRegister)
        {
            if (entryToRegister == null || string.IsNullOrWhiteSpace(entryToRegister.Id))
                return false;

            entries ??= new List<RegistryEntry<T>>();

            foreach (RegistryEntry<T> record in entries)
            {
                if (record == null)
                    continue;

                if (record.definition == entryToRegister)
                    return true;

                if (string.Equals(
                    record.id,
                    entryToRegister.Id,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            AddEntry(entryToRegister);
            return true;
        }

        /// <summary>
        /// Explicitly unregisters a definition and performs the same cleanup
        /// used when a missing definition is detected.
        /// </summary>
        protected bool UnregisterEntry(T entryToUnregister)
        {
            if (entryToUnregister == null || entries == null)
                return false;

            RegistryEntry<T> record = entries.FirstOrDefault(
                entry => entry != null && entry.definition == entryToUnregister);

            if (record == null)
                return false;

            bool cleanupSucceeded;

            try
            {
                cleanupSucceeded = CleanupRemovedEntry(
                    record.id,
                    GetParentId(entryToUnregister),
                    entryToUnregister);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                cleanupSucceeded = false;
            }

            if (!cleanupSucceeded)
            {
                Debug.LogWarning(
                    $"Could not unregister definition '{record.id}' from registry '{name}' because cleanup failed.",
                    this);
                return false;
            }

            entries.Remove(record);

            MarkDirty();
            RebuildIndex();

            EntryUnregistered?.Invoke(entryToUnregister);

            return true;
        }

        private void MarkDirty()
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}