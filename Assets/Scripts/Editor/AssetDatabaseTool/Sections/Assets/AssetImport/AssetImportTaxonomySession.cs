using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.EditorTools
{
    public enum TaxonomyMetadataGenerationStatus
    {
        Pending,
        Generating,
        Completed,
        Failed,
        Cancelled
    }

    public sealed class AssetImportTaxonomySession : IDisposable
    {
        private sealed class TaxonomyGenerationEntry
        {
            public ScriptableObject Definition { get; }
            public TaxonomyMetadataGenerationStatus Status { get; set; }
            public string Error { get; set; }
            public CancellationTokenSource Cancellation { get; set; }
            public bool IsRunning { get; set; }

            public TaxonomyGenerationEntry(ScriptableObject definition)
            {
                Definition = definition;
                Status = TaxonomyMetadataGenerationStatus.Pending;
            }
        }

        private readonly Dictionary<ScriptableObject, TaxonomyGenerationEntry> definitions = new();

        private bool isDisposed;

        public event Action<ScriptableObject> DefinitionRegistered;
        public event Action DefinitionChanged;

        public bool IsDisposed => isDisposed;

        public IEnumerable<ScriptableObject> Definitions =>
            definitions.Values
                .Where(entry => entry.Definition != null)
                .Select(entry => entry.Definition);

        public IEnumerable<AssetCategoryDefinition> Categories =>
            Definitions.OfType<AssetCategoryDefinition>();

        public IEnumerable<AssetTagDefinition> Tags =>
            Definitions.OfType<AssetTagDefinition>();

        public IEnumerable<OperationDefinition> Operations =>
            Definitions.OfType<OperationDefinition>();

        public void RegisterDefinition(ScriptableObject definition)
        {
            EnsureNotDisposed();

            if (definition == null)
                throw new ArgumentNullException(nameof(definition));

            if (!EditorUtility.IsPersistent(definition))
                throw new InvalidOperationException(
                    $"Cannot register taxonomy definition '{definition.name}' because it is not a persistent asset.");

            if (definitions.ContainsKey(definition))
                return;

            TaxonomyGenerationEntry entry = new(definition);
            definitions.Add(definition, entry);

            DefinitionRegistered?.Invoke(definition);
            DefinitionChanged?.Invoke();
        }

        public bool RemoveDefinition(ScriptableObject definition)
        {
            if (definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
                return false;

            if (entry.IsRunning)
            {
                entry.Cancellation?.Cancel();
                entry.Status = TaxonomyMetadataGenerationStatus.Cancelled;
            }

            definitions.Remove(definition);

            DefinitionChanged?.Invoke();
            return true;
        }

        public TDefinition FindDefinition<TDefinition>(string displayName)
            where TDefinition : ScriptableObject
        {
            EnsureNotDisposed();

            if (string.IsNullOrWhiteSpace(displayName))
                return null;

            return Definitions
                .OfType<TDefinition>()
                .FirstOrDefault(definition =>
                    NamingUtilities.NamesMatch(GetDisplayName(definition), displayName));
        }

        public AssetCategoryDefinition FindCategory(string displayName)
        {
            return FindDefinition<AssetCategoryDefinition>(displayName);
        }

        public AssetTagDefinition FindTag(string displayName)
        {
            return FindDefinition<AssetTagDefinition>(displayName);
        }

        public OperationDefinition FindOperation(string displayName)
        {
            return FindDefinition<OperationDefinition>(displayName);
        }

        public IEnumerable<ScriptableObject> GetPendingDefinitions()
        {
            EnsureNotDisposed();

            return definitions.Values
                .Where(entry =>
                    entry.Definition != null &&
                    (entry.Status == TaxonomyMetadataGenerationStatus.Pending ||
                     entry.Status == TaxonomyMetadataGenerationStatus.Failed ||
                     entry.Status == TaxonomyMetadataGenerationStatus.Cancelled))
                .Select(entry => entry.Definition)
                .ToList();
        }

        public bool TryGetGenerationStatus(
            ScriptableObject definition,
            out TaxonomyMetadataGenerationStatus status,
            out string error)
        {
            status = TaxonomyMetadataGenerationStatus.Pending;
            error = null;

            if (definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
                return false;

            status = entry.Status;
            error = entry.Error;
            return true;
        }

        public bool CancelGeneration(ScriptableObject definition)
        {
            if (definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry) ||
                !entry.IsRunning ||
                entry.Cancellation == null)
                return false;

            entry.Cancellation.Cancel();
            entry.Status = TaxonomyMetadataGenerationStatus.Cancelled;
            entry.Error = null;

            DefinitionChanged?.Invoke();
            return true;
        }

        public bool TryStartGeneration(
            ScriptableObject definition,
            out CancellationToken cancellationToken)
        {
            cancellationToken = CancellationToken.None;

            if (isDisposed || definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
            {
                Debug.LogWarning($"Cannot start generation for '{definition?.name ?? "null"}' because it is not registered or the session is disposed.");
                return false;
            }

            if (entry.IsRunning ||
                (entry.Status != TaxonomyMetadataGenerationStatus.Pending &&
                 entry.Status != TaxonomyMetadataGenerationStatus.Failed &&
                 entry.Status != TaxonomyMetadataGenerationStatus.Cancelled))
            {
                Debug.LogWarning($"Cannot start generation for '{definition.name}' because it is already running or in an invalid state.");
                return false;
            }

            entry.Cancellation?.Dispose();
            entry.Cancellation = new CancellationTokenSource();
            entry.Status = TaxonomyMetadataGenerationStatus.Generating;
            entry.Error = null;
            entry.IsRunning = true;

            cancellationToken = entry.Cancellation.Token;

            DefinitionChanged?.Invoke();
            Debug.Log($"TaxonomySession:Started metadata generation for '{definition.name}'.");
            return true;
        }

        public bool TryApplyGeneratedMetadata(
            ScriptableObject definition,
            Action applyMetadata)
        {
            if (definition == null || applyMetadata == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
                return false;

            if (!entry.IsRunning ||
                entry.Status != TaxonomyMetadataGenerationStatus.Generating ||
                entry.Cancellation == null ||
                entry.Cancellation.IsCancellationRequested)
                return false;

            try
            {
                applyMetadata();

                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();

                entry.Status = TaxonomyMetadataGenerationStatus.Completed;
                entry.Error = null;

                DefinitionChanged?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                entry.Status = TaxonomyMetadataGenerationStatus.Failed;
                entry.Error = exception.Message;

                DefinitionChanged?.Invoke();
                Debug.LogException(exception);

                return false;
            }
        }

        public void MarkGenerationFailed(ScriptableObject definition, string error)
        {
            if (definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
                return;

            if (!entry.IsRunning)
                return;

            entry.Status = TaxonomyMetadataGenerationStatus.Failed;
            entry.Error = string.IsNullOrWhiteSpace(error)
                ? "Metadata generation failed."
                : error;

            DefinitionChanged?.Invoke();
        }

        public void FinishGeneration(ScriptableObject definition)
        {
            if (definition == null ||
                !definitions.TryGetValue(definition, out TaxonomyGenerationEntry entry))
                return;

            entry.IsRunning = false;

            if (entry.Cancellation != null)
            {
                entry.Cancellation.Dispose();
                entry.Cancellation = null;
            }

            // If cancellation occurred without another status update,
            // preserve that state so generation can be retried.
            if (entry.Status == TaxonomyMetadataGenerationStatus.Generating)
            {
                entry.Status = TaxonomyMetadataGenerationStatus.Cancelled;
                entry.Error = null;
            }

            DefinitionChanged?.Invoke();
        }

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            // Definitions are persistent assets and are not owned by this
            // session. Do not destroy them or cancel their generation here.
            // Active generation tasks can finish independently.
            DefinitionRegistered = null;
            DefinitionChanged = null;
        }

        private static string GetDisplayName(ScriptableObject definition)
        {
            if (definition is RegistryEntryDefinition registryDefinition)
                return registryDefinition.DisplayName;

            if (definition is OperationDefinition operationDefinition)
                return operationDefinition.DisplayName;

            return definition.name;
        }

        private void EnsureNotDisposed()
        {
            if (isDisposed)
                throw new ObjectDisposedException(nameof(AssetImportTaxonomySession));
        }
    }
}