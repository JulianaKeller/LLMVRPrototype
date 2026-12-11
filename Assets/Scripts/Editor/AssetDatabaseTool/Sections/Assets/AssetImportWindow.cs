using LLMVRPrototype.Assets;
using LLMVRPrototype.EditorTools;
using LLMVRPrototype.LLM.Providers;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEditor.Rendering.ShadowCascadeGUI;

namespace LLMVRPrototype
{
    /// <summary>
    /// Owns the import lifecycle, including preparation, details and persistence. It creates the appropriate views and controllers for each stage of the workflow, and manages the transition between them.
    /// </summary>
    public class AssetImportWindow : EditorWindow
    {
        private AssetImportSession session;
        private VisualElement contentContainer;

        private AssetImportPreparationView preparationView;
        private AssetImportDetailsView detailsView;
        private AssetImportPersistence persistence;

        // For metadata generation during the import process:
        private AssetImportTaxonomyResolver taxonomyResolver;
        private AssetImportTaxonomySession taxonomySession;
        private AssetImportTaxonomyMetadataGenerator taxonomyMetadataGenerator;

        private bool isSaving;

        #region UI

        public static void Open(List<AssetImportCandidate> candidates)
        {
            AssetImportWindow window = CreateInstance<AssetImportWindow>();

            window.session = new AssetImportSession(candidates);
            window.titleContent = new GUIContent("Asset Import");
            window.minSize = new Vector2(850, 500);

            window.Show();
        }

        public void CreateGUI()
        {
            contentContainer = rootVisualElement;
            contentContainer.Clear();

            ShowPreparationView();
        }

        private void ShowPreparationView()
        {
            preparationView = new AssetImportPreparationView(
                contentContainer,
                session,
                ShowDetailsView);
        }

        private void ShowDetailsView()
        {
            // Obtain the provider configuration selected by the user.
            ProviderConfig providerConfig = preparationView.GetSelectedConfig();

            persistence = new AssetImportPersistence();
            AssetImportPreparationController controller = new AssetImportPreparationController(session);

            if (!controller.Prepare(out string errorMessage))
            {
                Debug.LogError(errorMessage);
                EditorUtility.DisplayDialog("Asset Preparation Failed", errorMessage, "OK");
                return;
            }

            preparationView?.StopPreviewRefresh();
            preparationView = null;
            contentContainer.Clear();

            // Create the taxonomy session for this import.
            taxonomySession = new AssetImportTaxonomySession();
            taxonomyResolver = new AssetImportTaxonomyResolver(
                AssetDatabaseAccessor.CategoryRegistry,
                AssetDatabaseAccessor.TagRegistry,
                AssetDatabaseAccessor.OperationCatalog,
                taxonomySession);

            if (providerConfig != null)
            {

                // Subscribe to DefinitionStaged and create the runner.
                // This must happen before any taxonomy definitions are staged.
                taxonomyMetadataGenerator = new AssetImportTaxonomyMetadataGenerator(
                    taxonomySession,
                    providerConfig);
            }

            // TODO start metadata generation for all imported assets
            // TODO add a checkmark whether metadata generation should start autmatically for all imported assets

            detailsView = new AssetImportDetailsView(contentContainer, session, taxonomySession);
            detailsView.CancelRequested += HandleCancel;
            detailsView.SaveRequested += HandleSave;
            detailsView.SaveAllRequested += HandleSaveAll;
            detailsView.DiscardRequested += HandleDiscard;
            detailsView.ProviderConfigChanged += HandleProviderConfigChanged;
            detailsView.AssetMetadataGenerated += HandleGeneratedAssetMetadata;
        }

        #region Metadata Generation

        private void HandleProviderConfigChanged(ProviderConfig providerConfig)
        {
            taxonomyMetadataGenerator?.Dispose();
            taxonomyMetadataGenerator = null;

            if (providerConfig == null || taxonomySession == null)
                return;

            taxonomyMetadataGenerator = new AssetImportTaxonomyMetadataGenerator(
                taxonomySession,
                providerConfig);
        }

        /// <summary>
        /// Resolve and apply generated tags, categories and operations. Called when application of basic asset metadata has finished.
        /// </summary>
        /// <param name="item"></param>
        /// <param name="metadata"></param>
        private void HandleGeneratedAssetMetadata(AssetImportItem item, GeneratedAssetMetadata metadata)
        {
            Debug.Log("[AssetImport] Generated asset metadata callback received.");

            if (item?.Definition == null || metadata == null || taxonomyResolver == null)
            {
                Debug.LogError("[AssetImport] Missing item, definition, metadata, or taxonomy resolver.");
                return;
            }
            
            // Debug

            Debug.Log($"[AssetImport] Generated display name: {metadata.DisplayName}");
            Debug.Log($"[AssetImport] Generated description: {metadata.Description}");
            Debug.Log($"[AssetImport] Generated category: {metadata.Category}");
            Debug.Log($"[AssetImport] Generated tags: {string.Join(", ", metadata.Tags ?? new List<string>())}");
            Debug.Log($"[AssetImport] Generated operations: {string.Join(", ", metadata.Operations ?? new List<string>())}");
            Debug.Log($"[AssetImport] Type-specific properties: {metadata.TypeSpecificProperties}");

            // Debug End

            AssetImportTaxonomyResolution resolution = taxonomyResolver.Resolve(metadata, item);

            if (resolution == null || !resolution.Success)
            {
                Debug.LogWarning($"Taxonomy resolution failed for '{item.Candidate.DisplayName}'.");
                return;
            }

            // Debug

            Debug.Log($"[AssetImport] Resolved category: {resolution.CategoryId}");
            Debug.Log($"[AssetImport] Resolved tags: {string.Join(", ", resolution.TagIds)}");
            Debug.Log($"[AssetImport] Resolved operations: {string.Join(", ", resolution.OperationIds)}");

            // Debug End

            if (!AssetImportTaxonomyApplier.Apply(item.Definition, resolution, out List<string> errors))
            {
                Debug.LogWarning($"Failed to apply taxonomy metadata for '{item.Candidate.DisplayName}':\n{string.Join("\n", errors)}");
                return;
            }

            detailsView.RefreshProfile(item);

            Debug.Log("[AssetImport] Taxonomy IDs applied.");
            Debug.Log("[AssetImport] Asset metadata processing completed.");
        }

        #endregion

        #endregion

        #region Persistence

        private async void HandleSave(AssetImportItem item)
        {
            if (isSaving || item == null || persistence == null || detailsView == null)
                return;

            isSaving = true;
            detailsView.SetSavingState(true);

            try
            {
                if (taxonomyMetadataGenerator != null)
                    await taxonomyMetadataGenerator.WaitForGenerationAsync();

                if (this == null || session == null || persistence == null)
                    return;

                if (!persistence.SaveItem(session, item, out string errorMessage))
                {
                    EditorUtility.DisplayDialog("Asset Save Failed", errorMessage, "OK");
                    return;
                }

                detailsView.RemoveProfilePage(item);
                CloseIfComplete();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Asset Save Failed", exception.Message, "OK");
            }
            finally
            {
                isSaving = false;

                if (this != null && detailsView != null)
                    detailsView.SetSavingState(false);
            }
        }

        private async void HandleSaveAll()
        {
            if (isSaving || persistence == null || detailsView == null)
                return;

            isSaving = true;
            detailsView.SetSavingState(true);

            try
            {
                if (taxonomyMetadataGenerator != null)
                    await taxonomyMetadataGenerator.WaitForGenerationAsync();

                if (this == null || session == null || persistence == null || detailsView == null)
                    return;

                StringBuilder errors = new StringBuilder();

                foreach (AssetImportItem item in session.Items)
                {
                    if (item == null || item.IsSaved || item.IsDiscarded)
                        continue;

                    if (!persistence.SaveItem(session, item, out string errorMessage))
                    {
                        errors.AppendLine($"{item.Candidate.DisplayName}: {errorMessage}");
                        continue;
                    }

                    detailsView.RemoveProfilePage(item);
                }

                if (errors.Length > 0)
                {
                    EditorUtility.DisplayDialog(
                        "Some Assets Could Not Be Saved",
                        errors.ToString(),
                        "OK");
                }

                CloseIfComplete();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Asset Save Failed", exception.Message, "OK");
            }
            finally
            {
                isSaving = false;

                if (this != null && detailsView != null)
                    detailsView.SetSavingState(false);
            }
        }

        private void HandleDiscard(AssetImportItem item)
        {
            if (item == null || item.IsSaved || item.IsDiscarded)
                return;

            item.MarkDiscarded();
            item.DestroyTemporaryObjects();

            detailsView.RemoveProfilePage(item);

            CloseIfComplete();
        }

        private void CloseIfComplete()
        {
            if (session == null || session.RemainingCount > 0)
                return;

            Close();
        }

        #endregion

        private void HandleCancel()
        {
            Close();
        }

        private void OnDisable()
        {
            Cleanup();
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        private void Cleanup()
        {
            preparationView?.StopPreviewRefresh();
            preparationView = null;

            if (detailsView != null)
            {
                detailsView.CancelRequested -= HandleCancel;
                detailsView.SaveRequested -= HandleSave;
                detailsView.SaveAllRequested -= HandleSaveAll;
                detailsView.DiscardRequested -= HandleDiscard;
                detailsView.ProviderConfigChanged -= HandleProviderConfigChanged;
                detailsView.AssetMetadataGenerated -= HandleGeneratedAssetMetadata;

                detailsView.Dispose();
                detailsView = null;
            }

            taxonomyMetadataGenerator?.Dispose();
            taxonomyMetadataGenerator = null;

            taxonomySession?.Dispose();
            taxonomySession = null;

            session?.Dispose();
            session = null;
            persistence = null;
        }
    }
}
