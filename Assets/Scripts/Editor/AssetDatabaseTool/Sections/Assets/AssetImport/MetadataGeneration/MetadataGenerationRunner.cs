using System;
using System.Threading;
using System.Threading.Tasks;
using LLMVRPrototype.LLM.Providers;
using Project.LLM.Core;

namespace LLMVRPrototype
{
    /// <summary>
    /// Resolves provider configuration, creates the provider/service, and executes generation. Does not depend on Unit UI or EditorWindow.
    /// </summary>
    public sealed class MetadataGenerationRunner
    {
        private readonly ProviderConfig providerConfig;

        public MetadataGenerationRunner(ProviderConfig providerConfig)
        {
            this.providerConfig = providerConfig != null
                ? providerConfig
                : throw new ArgumentNullException(nameof(providerConfig));
        }

        public async Task<MetadataGenerationResult<GeneratedMetadata>> GenerateAsync(
            MetadataGenerationInput input,
            CancellationToken cancellationToken = default)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.Name))
                return MetadataGenerationResult<GeneratedMetadata>.Failed("A valid metadata generation input is required.");

            cancellationToken.ThrowIfCancellationRequested();

            string apiKey = LocalLLMSecrets.LoadApiKey(providerConfig.ApiKeySecretName);

            if (string.IsNullOrWhiteSpace(apiKey))
                return MetadataGenerationResult<GeneratedMetadata>.Failed("API key is unavailable. Check LocalLLMSecrets.");

            try
            {
                ILLMProvider provider = LLMProviderFactory.Create(providerConfig, apiKey);
                var service = new LLMMetadataGenerationService(provider);

                cancellationToken.ThrowIfCancellationRequested();

                MetadataGenerationResult<GeneratedMetadata> result = await service.GenerateMetadataAsync(input);

                cancellationToken.ThrowIfCancellationRequested();

                return result ?? MetadataGenerationResult<GeneratedMetadata>.Failed("The metadata provider returned no result.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception);

                return MetadataGenerationResult<GeneratedMetadata>.Failed("Metadata generation failed. See the Console.");
            }
        }
    }
}
