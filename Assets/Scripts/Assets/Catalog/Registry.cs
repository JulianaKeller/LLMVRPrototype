using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AppUI.UI;
using UnityEngine;
using LLMVRPrototype.EditorTools;

namespace LLMVRPrototype
{
    public abstract class Registry<T> : ScriptableObject where T : RegistryEntryDefinition
    {
        [SerializeField] protected List<T> entries = new();
        public IReadOnlyList<T> Entries => entries;

        protected Dictionary<string, RegistryEntryDefinition> entriesById;

        public void RebuildIndex()
        {
            entries ??= new List<T>();
            entriesById = new Dictionary<string, RegistryEntryDefinition>(StringComparer.OrdinalIgnoreCase);

            foreach (T entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
                    continue;

                string id = entry.Id.Trim();

                if (!entriesById.TryAdd(id, entry))
                    Debug.LogWarning($"Duplicate entry ID '{id}'.", this);
            }
        }

        protected bool TryGetById(
            string getId,
            out RegistryEntryDefinition definition)
        {
            if (entriesById == null)
                RebuildIndex();

            if (entriesById.TryGetValue(
                getId?.Trim() ?? string.Empty,
                out RegistryEntryDefinition entryDef))
            {
                definition = entryDef;
                return definition != null;
            }

            definition = null;
            return false;
        }

        public IReadOnlyList<T> GetEnabledEntries()
        {
            return entries.Where(entry => entry.IsEnabled).ToList();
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

            List<TaxonomySearchUtility.SearchResult<T>> results =
                TaxonomySearchUtility.Search(
                    entries,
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
            // TODO use fuzzy matching
            id = string.Empty;
            foreach(var entry in entries)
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

        private void AddEntry(T entryToAdd)
        {
            entries.Add(entryToAdd);
            RebuildIndex();
        }

        protected bool RegisterEntry(T entryToRegister)
        {
            if (entryToRegister == null || string.IsNullOrWhiteSpace(entryToRegister.Id))
                return false;

            if (entries == null)
                entries = new List<T>();

            foreach (RegistryEntryDefinition existing in entries)
            {
                if (existing == entryToRegister)
                    return true;

                if (existing != null &&
                    string.Equals(
                        existing.Id,
                        entryToRegister.Id,
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            AddEntry(entryToRegister);
            return true;
        }

        protected bool UnregisterEntry(T entryToUnregister)
        {
            if (entryToUnregister == null || entries == null)
                return false;

            bool removed = entries.Remove(entryToUnregister);

            if (removed)
                RebuildIndex();

            return removed;
        }

        public void RemoveMissingDefinitions()
        {
            if (entries == null)
                entries = new List<T>();

            int removedCount = entries.RemoveAll(entry => entry == null);

            if (removedCount > 0)
            {
                RebuildIndex();
                MarkDirty();
                Debug.LogWarning($"Removed {removedCount} missing definitions from registry '{name}'.", this);
            }
            else
            {
                RebuildIndex();
            }
        }

        private void MarkDirty()
        {
            #if UNITY_EDITOR
                        UnityEditor.EditorUtility.SetDirty(this);
            #endif
        }
    }
}
