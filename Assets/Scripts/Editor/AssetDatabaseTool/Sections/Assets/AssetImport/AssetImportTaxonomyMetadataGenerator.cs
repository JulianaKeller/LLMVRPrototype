using LLMVRPrototype.Assets;
using LLMVRPrototype.LLM.Providers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace LLMVRPrototype.EditorTools
{
    /// <summary>
    /// Automatically generates metadata for newly registered taxonomy definitions
    /// (categories, tags, and operations) during asset import.
    ///
    /// Definitions are persisted before generation begins. Generated metadata is
    /// applied to those persistent definitions when generation succeeds.
    /// </summary>
    public sealed class AssetImportTaxonomyMetadataGenerator : IDisposable
    {
        private readonly AssetImportTaxonomySession session;
        private readonly MetadataGenerationRunner runner;

        private readonly Dictionary<ScriptableObject, Task> generationTasks = new();

        private bool disposed;

        public AssetImportTaxonomyMetadataGenerator(
            AssetImportTaxonomySession session,
            ProviderConfig providerConfig)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));

            if (providerConfig == null)
                throw new ArgumentNullException(nameof(providerConfig));

            runner = new MetadataGenerationRunner(providerConfig);

            session.DefinitionRegistered += HandleDefinitionRegistered;

            ProcessPendingDefinitions();
        }

        private void ProcessPendingDefinitions()
        {
            foreach (ScriptableObject definition in session.GetPendingDefinitions().ToArray())
            {
                HandleDefinitionRegistered(definition);
            }
        }

        private void HandleDefinitionRegistered(ScriptableObject definition)
        {
            if (disposed || definition == null)
                return;

            if (generationTasks.ContainsKey(definition))
                return;

            // Add the entry before starting the async method. This prevents
            // duplicate generation if the same definition is registered twice.
            generationTasks.Add(definition, Task.CompletedTask);
            Debug.Log("Generating Taxonomy Metadata for " + definition.name);
            generationTasks[definition] = GenerateMetadataAsync(definition);
        }

        private async Task GenerateMetadataAsync(ScriptableObject definition)
        {
            if (!session.TryStartGeneration(definition, out CancellationToken cancellationToken))
            {
                Debug.LogWarning("Failed to start generation for " + definition.name);
                return;
            }

            try
            {
                MetadataGenerationInput input = CreateInput(definition);

                if (input == null)
                {
                    session.MarkGenerationFailed(
                        definition,
                        $"No metadata generation input is supported for {definition.GetType().Name}.");

                    return;
                }

                MetadataGenerationResult<GeneratedMetadata> result = await runner.GenerateAsync(input, cancellationToken);

                // Do not check the generator's disposed state here. Disposing
                // the import window must not discard a valid response.
                if (cancellationToken.IsCancellationRequested)
                    return;

                if (result == null || !result.Success || result.Data == null)
                {
                    session.MarkGenerationFailed(
                        definition,
                        result?.ErrorMessage ?? "Metadata generation failed.");

                    Debug.LogWarning($"Metadata generation failed for '{definition.name}': {result?.ErrorMessage ?? "Unknown error"}");
                    return;
                }

                bool applied = session.TryApplyGeneratedMetadata(
                    definition,
                    () => ApplyMetadata(definition, result.Data));

                if (!applied)
                {
                    Debug.LogWarning($"Generated metadata could not be applied to '{definition.name}'.");
                }
            }
            catch (OperationCanceledException)
            {
                // Generation was explicitly cancelled.
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                session.MarkGenerationFailed(definition, exception.Message);
            }
            finally
            {
                session.FinishGeneration(definition);
            }
        }

        private MetadataGenerationInput CreateInput(ScriptableObject definition)
        {
            if (definition == null)
                return null;

            if (definition is RegistryEntryDefinition registryEntry)
                return registryEntry.CreateMetadataGenerationInput();

            if (definition is OperationDefinition operationDefinition)
                return operationDefinition.CreateMetadataGenerationInput();

            return null;
        }

        private void ApplyMetadata(
            ScriptableObject definition,
            GeneratedMetadata metadata)
        {
            Debug.Log($"Applying generated metadata to '{definition.name}'.");
            Debug.Log("Generated Metadata: " + metadata.ToString());
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));

            if (metadata == null)
                throw new ArgumentNullException(nameof(metadata));

            if (!MetadataApplier.CanApply(definition, metadata))
            {
                throw new InvalidOperationException($"Generated metadata type '{metadata.GetType().Name}' is incompatible with definition type '{definition.GetType().Name}'.");
            }

            MetadataApplier.Apply(definition, metadata);
        }

        public async Task WaitForGenerationAsync()
        {
            while (generationTasks.Count > 0)
            {
                Task[] tasks = generationTasks.Values.ToArray();

                await Task.WhenAll(tasks);

                foreach (ScriptableObject definition in generationTasks.Keys.ToArray())
                {
                    if (generationTasks[definition].IsCompleted)
                        generationTasks.Remove(definition);
                }
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            session.DefinitionRegistered -= HandleDefinitionRegistered;

            // Do not cancel active generation tasks.
            // They may still complete and apply metadata to persistent definitions.
            //
            // The session and definitions are not owned by this generator.
            // Existing tasks retain their references and can finish independently.
        }
    }
}