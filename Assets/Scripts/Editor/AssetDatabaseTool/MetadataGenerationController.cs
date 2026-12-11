using LLMVRPrototype.LLM.Providers;
using Project.LLM.Core;
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LLMVRPrototype
{
    /// <summary>
    /// Manages user-triggered metadata generation:
    /// Creates the provider selection UI, handles generation requests, executes the runner and reports generation status.
    /// </summary>
    public class MetadataGenerationController : IDisposable
    {
        protected const string ProviderConfigPreferenceKey = "LLMVRPrototype.TagEditor.SelectedProviderConfigPath";
        
        protected ObjectField apiConfigField;
        protected ProviderConfig selectedConfig;

        private Foldout metadataGenerationSection;
        private Label statusLabel;

        private Button GenerateButton;

        // Read the current editor values through getInput
        private Func<MetadataGenerationInput> getInput;
        private Action<GeneratedMetadata> applyMetadata;
        private Func<MetadataGenerationInput, string> validateInput;

        private bool generationInProgress;
        private bool disposed;

        public event Action<bool> GenerationStateChanged;
        public event Action<ProviderConfig> ProviderConfigChanged;

        public bool IsGenerating => generationInProgress;

        public ProviderConfig SelectedConfig => selectedConfig;


        public void BuildUI(
        VisualElement parent,
        Label statusLabel,
        Func<MetadataGenerationInput> getInput,
        Action<GeneratedMetadata> applyMetadata,
        bool autostartMetadataGeneration = true,
        Func<MetadataGenerationInput, string> validateInput = null)
        {
            this.statusLabel = statusLabel;
            this.getInput = getInput;
            this.applyMetadata = applyMetadata;
            this.validateInput = validateInput;

            BuildProviderSelectionUI(parent, autostartMetadataGeneration);

            GenerateButton = new Button(() =>
            {
                _ = GenerateAsync();
            })
            {
                text = "Generate / Retry Metadata"
            };

            metadataGenerationSection.Add(GenerateButton);

            if (selectedConfig == null)
            {
                statusLabel.text = "Select a provider configuration to generate metadata.";
            }
            else if(autostartMetadataGeneration)
            {
                _ = GenerateAsync();
            }
        }

        public void BuildProviderSelectionUI(VisualElement parent, bool autostartMetadataGeneration = true)
        {
            metadataGenerationSection = new Foldout
            {
                text = "AI Metadata Generation",
                value = true
            };

            metadataGenerationSection.style.marginTop = 12;
            parent.Add(metadataGenerationSection);

            apiConfigField = new ObjectField("LLM API Configuration")
            {
                objectType = typeof(ProviderConfig),
                allowSceneObjects = false
            };

            metadataGenerationSection.Add(apiConfigField);

            // Load the previously selected config first.
            selectedConfig = LoadSavedConfig();

            // If no saved config exists, use the config only when there is exactly one available.
            if (selectedConfig == null)
                selectedConfig = FindSingleConfig();

            // Explicitly restore the selection in the UI.
            apiConfigField.SetValueWithoutNotify(selectedConfig);

            apiConfigField.RegisterValueChangedCallback(evt =>
            {
                var config = evt.newValue as ProviderConfig;

                SaveSelectedConfig(config);
                ProviderConfigChanged?.Invoke(config);

                if (selectedConfig == null)
                {
                    SetStatus("Select a provider configuration.");
                    return;
                }

                if (autostartMetadataGeneration)
                {
                    _ = GenerateAsync();
                }
            });
        }

        private void UpdateFooter()
        {
            // TODO make this work with asset import windows taxonomy metadata generation

            GenerateButton?.SetEnabled(!(IsGenerating == true));
        }

        public void UpdateFooter(bool isGenerating)
        {
            GenerateButton?.SetEnabled(!isGenerating);
        }

        private async Task GenerateAsync()
        {
            if (disposed || generationInProgress)
                return;

            if (selectedConfig == null)
            {
                SetStatus("Select a provider configuration.");
                return;
            }

            MetadataGenerationInput input = getInput?.Invoke();

            if (input == null)
            {
                SetStatus("Could not retrieve metadata generation input.");
                return;
            }

            string validationError = validateInput?.Invoke(input);

            if (!string.IsNullOrEmpty(validationError))
            {
                SetStatus(validationError);
                return;
            }

            generationInProgress = true;
            UpdateFooter();
            GenerationStateChanged?.Invoke(true);
            SetStatus($"Generating {input.EntityType.ToLowerInvariant()} metadata...");

            try
            {
                var runner = new MetadataGenerationRunner(selectedConfig);

                MetadataGenerationResult<GeneratedMetadata> result = await runner.GenerateAsync(input);

                if (disposed)
                    return;

                if (result == null || !result.Success)
                {
                    SetStatus(result?.ErrorMessage ?? "Metadata generation failed.");
                    return;
                }

                if (result.Data == null)
                {
                    SetStatus("The metadata provider returned no metadata.");
                    return;
                }

                applyMetadata?.Invoke(result.Data);

                SetStatus("Metadata generated. Review and edit it before saving.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                SetStatus("Metadata generation failed. See the Console.");
            }
            finally
            {
                generationInProgress = false;
                UpdateFooter();
                GenerationStateChanged?.Invoke(false);
            }
        }


        #region Config Save & Load

        private ProviderConfig FindSingleConfig()
        {
            string[] configGuids = AssetDatabase.FindAssets("t:ProviderConfig");

            if (configGuids.Length != 1)
                return null;

            string path = AssetDatabase.GUIDToAssetPath(configGuids[0]);

            ProviderConfig config = AssetDatabase.LoadAssetAtPath<ProviderConfig>(path);

            if (config != null)
                SaveSelectedConfig(config);

            return config;
        }

        protected void SaveSelectedConfig(ProviderConfig config)
        {
            selectedConfig = config;

            if (config == null)
            {
                EditorPrefs.DeleteKey(ProviderConfigPreferenceKey);
                Debug.Log("[EditorWindow] Cleared saved provider config.");
                return;
            }

            string path = AssetDatabase.GetAssetPath(config);

            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("[EditorWindow] Cannot save config selection: the selected config is not a project asset.");
                return;
            }

            EditorPrefs.SetString(ProviderConfigPreferenceKey, path);

            Debug.Log($"[EditorWindow] Saved provider config: {path}");
        }

        protected ProviderConfig LoadSavedConfig()
        {
            if (!EditorPrefs.HasKey(ProviderConfigPreferenceKey))
            {
                Debug.Log("[EditorWindow] No saved provider config found.");
                return null;
            }

            string path = EditorPrefs.GetString(ProviderConfigPreferenceKey);

            if (string.IsNullOrWhiteSpace(path))
            {
                EditorPrefs.DeleteKey(ProviderConfigPreferenceKey);
                return null;
            }

            ProviderConfig config = AssetDatabase.LoadAssetAtPath<ProviderConfig>(path);

            if (config == null)
            {
                Debug.LogWarning($"[EditorWindow] Saved provider config could not be loaded: {path}");

                EditorPrefs.DeleteKey(ProviderConfigPreferenceKey);
                return null;
            }

            Debug.Log($"[EditorWindow] Restored provider config: {path}");
            return config;
        }

        #endregion

        private void SetStatus(string message)
        {
            if (!disposed && statusLabel != null)
                statusLabel.text = message;
        }

        public void Dispose()
        {
            disposed = true;

            apiConfigField = null;
            statusLabel = null;
            getInput = null;
            applyMetadata = null;
            validateInput = null;
        }
    }
}
