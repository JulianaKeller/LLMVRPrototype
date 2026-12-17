using LLMVRPrototype.Assets;
using LLMVRPrototype.EditorTools;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LLMVRPrototype
{
    // Displays and edits one asset's fields
    public sealed class AssetImportProfilePage : IDisposable
    {
        private readonly AssetImportItem item;
        private readonly AssetDefinition definition;
        private readonly SerializedObject serializedObject;

        private Image thumbnailPreview; 
        private ObjectAssetThumbnailPreview objectThumbnailPreview;

        private readonly VisualElement root;
        private readonly VisualElement propertyContainer;

        private Label selectedCategoryLabel;
        private Label title;

        private Foldout selectedTagsFoldout;
        private VisualElement selectedTagsContainer;

        private Foldout selectedOperationsFoldout;
        private VisualElement selectedOperationsContainer;

        private readonly AssetImportTaxonomySession taxonomySession;

        private VisualElement categorySelectorContainer;
        private VisualElement tagSelectorContainer;
        private VisualElement operationSelectorContainer;

        private readonly TaxonomySelectionState<AssetCategoryDefinition> categorySelection;
        private readonly TaxonomySelectionState<AssetTagDefinition> tagSelection;
        private readonly TaxonomySelectionState<OperationDefinition> operationSelection;

        private TaxonomySearchField<AssetCategoryDefinition> categorySearch;
        private TaxonomyHierarchyView<AssetCategoryDefinition> categoryHierarchy;

        private TaxonomySearchField<AssetTagDefinition> tagSearch;
        private TaxonomyHierarchyView<AssetTagDefinition> tagHierarchy;

        private TaxonomySearchField<OperationDefinition> operationSearch;

        public AssetImportItem Item => item;
        public AssetDefinition Definition => definition;
        public SerializedObject SerializedObject => serializedObject;
        public VisualElement Root => root;

        private bool isDisposed;

        private Vector3Field importRotationField;

        public AssetImportProfilePage(VisualElement parent, AssetImportItem item, AssetImportTaxonomySession taxonomySession, Action<Sprite, Texture2D, Sprite, Texture2D> replaceGeneratedThumbnail = null)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));

            this.item = item ?? throw new ArgumentNullException(nameof(item));
            this.taxonomySession = taxonomySession ?? throw new ArgumentNullException(nameof(taxonomySession));

            definition = item.Definition;

            if (definition == null)
                throw new InvalidOperationException($"Import item '{item.Candidate.DisplayName}' does not have a temporary definition.");

            serializedObject = new SerializedObject(definition);

            categorySelection = new TaxonomySelectionState<AssetCategoryDefinition>(category => category.CategoryId);
            tagSelection = new TaxonomySelectionState<AssetTagDefinition>(tag => tag.TagId);
            operationSelection = new TaxonomySelectionState<OperationDefinition>(operation => operation.OperationId);

            root = new VisualElement();
            root.style.flexGrow = 1;

            propertyContainer = new VisualElement();
            propertyContainer.style.flexGrow = 1;

            root.Add(propertyContainer);
            parent.Add(root);

            taxonomySession.DefinitionRegistered += HandleTaxonomyDefinitionRegistered;
            taxonomySession.DefinitionChanged += HandleTaxonomyDefinitionChanged;

            Build(replaceGeneratedThumbnail);
        }

        #region UI

        private void Build(Action<Sprite, Texture2D, Sprite, Texture2D> replaceGeneratedThumbnail = null)
        {
            root.Clear();
            root.Add(propertyContainer);

            BuildHeader();
            BuildThumbnailPreview(replaceGeneratedThumbnail);
            BuildProperties();

            serializedObject.Update();
            root.Bind(serializedObject);
        }

        private void AddHeading(string text, VisualElement container)
        {
            var label = new Label(text);

            label.style.fontSize = 16;
            label.style.marginTop = 12;
            label.style.marginBottom = 5;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;

            container.Add(label);
        }

        private void BuildHeader()
        {
            VisualElement header = new VisualElement();
            header.style.marginBottom = 12;

            title = new Label(definition.DisplayName);
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 6;

            Label sourcePath = new Label(item.Candidate.AssetPath);
            sourcePath.style.fontSize = 11;
            sourcePath.style.color = new Color(0.65f, 0.65f, 0.65f);
            sourcePath.style.whiteSpace = WhiteSpace.Normal;

            header.Add(title);
            header.Add(sourcePath);

            root.Add(header);
        }

        #region Thumbnail Preview

        private void BuildThumbnailPreview(Action<Sprite, Texture2D, Sprite, Texture2D> replaceGeneratedThumbnail = null)
        {
            if (definition is ObjectAssetDefinition objectDefinition)
            {
                VisualElement previewContainer = new VisualElement();
                previewContainer.style.flexDirection = FlexDirection.Row;
                previewContainer.style.alignItems = Align.Center;
                previewContainer.style.marginBottom = 12;

                VisualElement directionalControls = new VisualElement();
                directionalControls.style.justifyContent = Justify.Center;
                directionalControls.style.alignItems = Align.Center;
                directionalControls.style.marginRight = 8;

                Button topButton = CreateRotationButton("Up", new Vector3(-90f, 0f, 0f));
                Button leftButton = CreateRotationButton("Left", new Vector3(0f, -90f, 0f));
                Button rightButton = CreateRotationButton("Right", new Vector3(0f, 90f, 0f));
                Button bottomButton = CreateRotationButton("Down", new Vector3(90f, 0f, 0f));

                VisualElement middleRow = new VisualElement();
                middleRow.style.flexDirection = FlexDirection.Row;

                middleRow.Add(leftButton);
                middleRow.Add(rightButton);

                directionalControls.Add(topButton);
                directionalControls.Add(middleRow);
                directionalControls.Add(bottomButton);

                thumbnailPreview = new Image();
                thumbnailPreview.style.width = 160;
                thumbnailPreview.style.height = 120;
                thumbnailPreview.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                thumbnailPreview.scaleMode = ScaleMode.ScaleToFit;

                previewContainer.Add(directionalControls);
                previewContainer.Add(thumbnailPreview);

                root.Add(previewContainer);

                objectThumbnailPreview = new ObjectAssetThumbnailPreview(
                    objectDefinition,
                    serializedObject,
                    thumbnailPreview,
                    replaceGeneratedThumbnail);
            }
            else
            {
                thumbnailPreview = new Image();
                thumbnailPreview.style.width = 160;
                thumbnailPreview.style.height = 120;
                thumbnailPreview.style.marginBottom = 12;
                thumbnailPreview.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                thumbnailPreview.scaleMode = ScaleMode.ScaleToFit;

                root.Add(thumbnailPreview);

                SerializedProperty thumbnailProperty = serializedObject.FindProperty("thumbnail");

                if (thumbnailProperty != null &&
                    thumbnailProperty.objectReferenceValue is Sprite sprite)
                {
                    thumbnailPreview.image = sprite.texture;
                }
            }
        }

        private Button CreateRotationButton(string text, Vector3 rotationDelta)
        {
            Button button = new Button(() => RotateObject(rotationDelta))
            {
                text = text
            };

            button.style.width = 50;
            button.style.height = 30;
            button.style.marginBottom = 2;
            button.style.marginTop = 2;
            button.style.marginLeft = 2;
            button.style.marginRight = 2;

            return button;
        }

        private void RotateObject(Vector3 rotationDelta)
        {
            SerializedProperty rotationProperty = serializedObject.FindProperty("importRotation");

            if (rotationProperty == null)
                return;

            Vector3 newRotation = rotationProperty.vector3Value + rotationDelta;

            newRotation.x = Mathf.Repeat(newRotation.x, 360f);
            newRotation.y = Mathf.Repeat(newRotation.y, 360f);
            newRotation.z = Mathf.Repeat(newRotation.z, 360f);

            SetImportRotation(newRotation);
        }

        #endregion

        private void BuildProperties()
        {
            // TODO update tag and category and operation hierarchy after metadata generation
            propertyContainer.Clear();

            SerializedProperty iterator = serializedObject.GetIterator();
            bool enterChildren = true;

            // Build basic properties first
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                // The Script reference is an internal Unity field and should not be editable
                if (iterator.propertyPath == "m_Script")
                    continue;

                if (iterator.propertyPath == "categoryId")
                {
                    continue;
                }
                if (iterator.propertyPath == "tagIds")
                {
                    continue;
                }
                if (iterator.propertyPath == "supportedOperationIds")
                {
                    continue;
                }
                if (iterator.propertyPath == "importRotation" && definition is ObjectAssetDefinition)
                {
                    continue;
                }

                SerializedProperty property = iterator.Copy();

                PropertyField propertyField = new PropertyField(property);

                if (property.propertyPath == "id")
                    propertyField.SetEnabled(false);

                propertyField.Bind(serializedObject);
                propertyField.style.marginBottom = 16;

                propertyContainer.Add(propertyField);
            }

            iterator.Reset();
            enterChildren = true;

            // Build hierarchical property selectors
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                // The Script reference is an internal Unity field and should not be editable
                if (iterator.propertyPath == "m_Script")
                    continue;

                if (iterator.propertyPath == "categoryId")
                {
                    AddHeading("Categories", propertyContainer);
                    BuildCategorySelector(iterator.Copy());
                    continue;
                }
                if (iterator.propertyPath == "tagIds")
                {
                    AddHeading("Tags", propertyContainer);
                    BuildTagSelector(iterator.Copy());
                    continue;
                }
                if (iterator.propertyPath == "supportedOperationIds")
                {
                    AddHeading("Operations", propertyContainer);
                    BuildOperationSelector(iterator.Copy());
                    continue;
                }

                // Object rotation gets its own control because changing it must regenerate the thumbnail.
                if (iterator.propertyPath == "importRotation" && definition is ObjectAssetDefinition)
                {
                    AddHeading("Rotation", propertyContainer);
                    BuildImportRotationField(iterator.Copy());
                    continue;
                }
            }
        }

        #region Category Selector

        private void BuildCategorySelector(SerializedProperty property)
        {
            categorySelection.SetSelectedIds(
                string.IsNullOrWhiteSpace(property.stringValue)
                    ? Array.Empty<string>()
                    : new[] { property.stringValue });

            var container = new Foldout { text = "Category", value = true };

            categorySelectorContainer = new VisualElement();
            container.Add(categorySelectorContainer);

            propertyContainer.Add(container);

            RefreshCategorySelectorVisuals();
        }

        private void RefreshCategorySelectorVisuals()
        {
            if (categorySelectorContainer == null)
                return;

            categorySelectorContainer.Clear();

            selectedCategoryLabel = new Label();
            selectedCategoryLabel.style.marginBottom = 8;
            selectedCategoryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

            categorySelectorContainer.Add(selectedCategoryLabel);

            IEnumerable<AssetCategoryDefinition> categories =
                AssetDatabaseAccessor.CategoryRegistry.Categories
                    .Where(category => category != null)
                    .ToList();

            categorySearch = new TaxonomySearchField<AssetCategoryDefinition>(
                            "Search Categories",
                            categories,
                            category => category.DisplayName,
                            category => category.CategoryId,
                            category => category.Synonyms,
                            SelectCategory,
                            onEdit: OpenCategoryEditor,
                            onDelete: DeleteCategory,
                            onCreate: CreateCategory);

            categoryHierarchy = new TaxonomyHierarchyView<AssetCategoryDefinition>(
                                categories,
                                category => category.DisplayName,
                                category => category.ParentCategory,
                                category => category.CategoryId,
                                SelectCategory,
                                categorySelection.IsSelected,
                                whatIsBeingSelected: "Category",
                                onEdit: OpenCategoryEditor,
                                onDelete: DeleteCategory,
                                onCreate: CreateCategory);

            categorySelectorContainer.Add(categorySearch.Root);
            categorySelectorContainer.Add(categoryHierarchy.Root);

            RefreshSelectedCategory();
        }

        private void SelectCategory(AssetCategoryDefinition category)
        {
            categorySelection.SetSingle(category);

            SerializedProperty property = serializedObject.FindProperty("categoryId");
            if (property != null)
            {
                property.stringValue = category != null ? category.CategoryId : string.Empty;
                serializedObject.ApplyModifiedProperties();
            }

            RefreshSelectedCategory();
            categoryHierarchy?.Refresh();
        }

        private void RefreshSelectedCategory()
        {
            string selectedCategoryId = categorySelection.SelectedIds.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(selectedCategoryId))
            {
                selectedCategoryLabel.text = "No category selected";
                return;
            }

            AssetCategoryDefinition category = AssetDatabaseAccessor.CategoryRegistry.Categories
                .FirstOrDefault(item => item != null &&
                    string.Equals(item.CategoryId, selectedCategoryId, StringComparison.OrdinalIgnoreCase));

            selectedCategoryLabel.text = category != null
                ? $"Selected category: {category.DisplayName}"
                : $"Selected category: {selectedCategoryId} (unresolved)";
        }

        #endregion

        #region Tag Selector

        private void BuildTagSelector(SerializedProperty property)
        {
            tagSelection.SetSelectedIds(ReadStringArray(property));

            var container = new Foldout { text = "Tags", value = true };
            container.style.marginBottom = 16;

            selectedTagsFoldout = new Foldout
            {
                text = "Selected Tags",
                value = true
            };

            selectedTagsContainer = new VisualElement();
            selectedTagsFoldout.Add(selectedTagsContainer);
            container.Add(selectedTagsFoldout);

            tagSelectorContainer = new VisualElement();
            container.Add(tagSelectorContainer);

            propertyContainer.Add(container);

            RefreshTagSelectorVisuals();
            RefreshSelectedTags();
        }

        private void RefreshTagSelectorVisuals()
        {
            if (tagSelectorContainer == null)
                return;

            tagSelectorContainer.Clear();

            IEnumerable<AssetTagDefinition> tags =
                AssetDatabaseAccessor.TagRegistry.Tags
                    .Where(tag => tag != null)
                    .ToList();

            tagSearch = new TaxonomySearchField<AssetTagDefinition>(
                        "Search Tags",
                        tags,
                        tag => tag.DisplayName,
                        tag => tag.TagId,
                        tag => tag.Synonyms,
                        ToggleTag,
                        onEdit: OpenTagEditor,
                        onDelete: DeleteTag,
                        onCreate: CreateTag);

            tagHierarchy = new TaxonomyHierarchyView<AssetTagDefinition>(
                            tags,
                            tag => tag.DisplayName,
                            tag => tag.ParentTag,
                            tag => tag.TagId,
                            ToggleTag,
                            tagSelection.IsSelected,
                            whatIsBeingSelected: "Tag",
                            onEdit: OpenTagEditor,
                            onDelete: DeleteTag,
                            onCreate: CreateTag);

            tagSelectorContainer.Add(tagSearch.Root);
            tagSelectorContainer.Add(tagHierarchy.Root);
        }

        private void ToggleTag(AssetTagDefinition tag)
        {
            tagSelection.Toggle(tag);

            WriteStringArray("tagIds", tagSelection.ToList());

            RefreshSelectedTags();
            tagHierarchy?.Refresh();
        }

        private void RefreshSelectedTags()
        {
            if (selectedTagsContainer == null)
                return;

            selectedTagsContainer.Clear();

            foreach (string id in tagSelection.SelectedIds.OrderBy(id => id))
            {
                AssetTagDefinition tag =
                    AssetDatabaseAccessor.TagRegistry.Tags
                        .FirstOrDefault(item => item.TagId == id);

                string displayName = tag != null
                    ? tag.DisplayName
                    : $"{id} (unresolved)";

                var label = new Label("• " + displayName);
                label.style.marginBottom = 3;

                selectedTagsContainer.Add(label);
            }

            if (tagSelection.SelectedIds.Count == 0)
                selectedTagsContainer.Add(new Label("No tags selected."));
        }

        #endregion

        #region Operation Selector

        private void BuildOperationSelector(SerializedProperty property)
        {
            operationSelection.SetSelectedIds(ReadStringArray(property));

            var container = new Foldout
            {
                text = "Supported Operations",
                value = true
            };

            container.style.marginBottom = 16;

            selectedOperationsFoldout = new Foldout
            {
                text = "Selected Operations",
                value = true
            };

            selectedOperationsContainer = new VisualElement();
            selectedOperationsFoldout.Add(selectedOperationsContainer);
            container.Add(selectedOperationsFoldout);

            operationSelectorContainer = new VisualElement();
            container.Add(operationSelectorContainer);

            propertyContainer.Add(container);

            RefreshOperationSelectorVisuals();
            RefreshSelectedOperations();
        }

        private void RefreshOperationSelectorVisuals()
        {
            if (operationSelectorContainer == null)
                return;

            operationSelectorContainer.Clear();

            IEnumerable<OperationDefinition> operations =
                AssetDatabaseAccessor.OperationCatalog.Operations
                    .Where(operation => operation != null)
                    .ToList();

            operationSearch = new TaxonomySearchField<OperationDefinition>(
                                "Search Operations",
                                operations,
                                operation => operation.DisplayName,
                                operation => operation.OperationId,
                                null,
                                ToggleOperation,
                                onEdit: OpenOperationEditor,
                                onDelete: DeleteOperation,
                                onCreate: CreateOperation);

            operationSelectorContainer.Add(operationSearch.Root);
        }

        private void ToggleOperation(OperationDefinition operation)
        {
            operationSelection.Toggle(operation);

            WriteStringArray("supportedOperationIds", operationSelection.ToList());

            RefreshSelectedOperations();
        }

        private void RefreshSelectedOperations()
        {
            if (selectedOperationsContainer == null)
                return;

            selectedOperationsContainer.Clear();

            foreach (string id in operationSelection.SelectedIds.OrderBy(id => id))
            {
                OperationDefinition operation =
                    AssetDatabaseAccessor.OperationCatalog.Operations
                        .FirstOrDefault(item => item.OperationId == id);

                string displayName = operation != null
                    ? operation.DisplayName
                    : $"{id} (unresolved)";

                var label = new Label("• " + displayName);
                label.style.marginBottom = 3;

                selectedOperationsContainer.Add(label);
            }

            if (operationSelection.SelectedIds.Count == 0)
                selectedOperationsContainer.Add(new Label("No operations selected."));
        }

        #endregion

        #region Selector Update Handlers

        private void HandleTaxonomyDefinitionRegistered(ScriptableObject definition)
        {
            if (isDisposed || definition == null)
                return;

            if (definition is AssetCategoryDefinition)
                RefreshCategorySelectorVisuals();

            if (definition is AssetTagDefinition)
                RefreshTagSelectorVisuals();

            if (definition is OperationDefinition)
                RefreshOperationSelectorVisuals();
        }

        private void HandleTaxonomyDefinitionChanged()
        {
            if (isDisposed)
                return;

            // Generated metadata can change display names and synonyms,
            // so rebuild the search controls as well as the hierarchy views.
            RefreshCategorySelectorVisuals();
            RefreshTagSelectorVisuals();
            RefreshOperationSelectorVisuals();

            RefreshSelectedCategory();
            RefreshSelectedTags();
            RefreshSelectedOperations();
        }

        #endregion

        #region Serialization Helpers

        private static List<string> ReadStringArray(SerializedProperty property)
        {
            var values = new List<string>();

            if (property == null || !property.isArray)
                return values;

            for (int i = 0; i < property.arraySize; i++)
            {
                string value = property.GetArrayElementAtIndex(i).stringValue;

                if (!string.IsNullOrWhiteSpace(value))
                    values.Add(value);
            }

            return values;
        }

        private void WriteStringArray(string propertyPath, IReadOnlyList<string> values)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyPath);

            if (property == null || !property.isArray)
                return;

            property.arraySize = values.Count;

            for (int i = 0; i < values.Count; i++)
                property.GetArrayElementAtIndex(i).stringValue = values[i];

            serializedObject.ApplyModifiedProperties();
        }

        #endregion

        #region Rotation Field

        private void BuildImportRotationField(SerializedProperty rotationProperty)
        {
            var rotationContainer = new VisualElement();
            rotationContainer.style.marginBottom = 16;

            importRotationField = new Vector3Field("Import Rotation");
            importRotationField.value = rotationProperty.vector3Value;

            importRotationField.RegisterValueChangedCallback(evt =>
            {
                SetImportRotation(evt.newValue);
            });

            rotationContainer.Add(importRotationField);

            var resetButton = new Button(() => SetImportRotation(Vector3.zero))
            {
                text = "Reset Rotation"
            };

            resetButton.style.marginTop = 4;
            rotationContainer.Add(resetButton);

            propertyContainer.Add(rotationContainer);
        }

        private void SetImportRotation(Vector3 rotation)
        {
            SerializedProperty rotationProperty = serializedObject.FindProperty("importRotation");

            if (rotationProperty == null)
                return;

            rotationProperty.vector3Value = rotation;
            serializedObject.ApplyModifiedProperties();

            // Synchronize the numeric fields without triggering their change callback
            importRotationField?.SetValueWithoutNotify(rotation);

            // Regenerate the thumbnail using the updated rotation
            objectThumbnailPreview?.RegenerateThumbnail();
        }

        #endregion

        #endregion

        #region UI Update Methods

        public void ApplyChanges()
        {
            serializedObject.ApplyModifiedProperties();
        }

        public void Refresh()
        {
            //ApplyChanges();
            serializedObject.Update();
        }

        public void RefreshFromDefinition()
        {
            // TODO call this somewhere
            serializedObject.Update();

            SerializedProperty categoryProperty = serializedObject.FindProperty("categoryId");
            SerializedProperty tagsProperty = serializedObject.FindProperty("tagIds");
            SerializedProperty operationsProperty = serializedObject.FindProperty("supportedOperationIds");

            categorySelection.SetSelectedIds(
                categoryProperty == null || string.IsNullOrWhiteSpace(categoryProperty.stringValue)
                    ? Array.Empty<string>()
                    : new[] { categoryProperty.stringValue });

            tagSelection.SetSelectedIds(ReadStringArray(tagsProperty));
            operationSelection.SetSelectedIds(ReadStringArray(operationsProperty));

            RefreshSelectedCategory();
            RefreshSelectedTags();
            RefreshSelectedOperations();

            title.text = definition.DisplayName;
            categoryHierarchy?.Refresh();
            tagHierarchy?.Refresh();
        }

        // When navigating away from the profile page, this applies pending changes
        public void SetVisible(bool visible)
        {
            if (visible)
            {
                Refresh();
                root.style.display = DisplayStyle.Flex;
            }
            else
            {
                ApplyChanges();
                root.style.display = DisplayStyle.None;
            }
        }

        #endregion

        #region Editor Window

        private void OpenCategoryEditor(AssetCategoryDefinition category)
        {
            if (category == null)
                return;

            CategoryEditorWindow.OpenForEdit(
                category,
                AssetDatabaseAccessor.CategoryRegistry,
                _ => RefreshCategorySelectorVisuals());
        }

        private void OpenTagEditor(AssetTagDefinition tag)
        {
            if (tag == null)
                return;

            TagEditorWindow.OpenForEdit(
                tag,
                AssetDatabaseAccessor.TagRegistry,
                _ => RefreshTagSelectorVisuals());
        }

        private void OpenOperationEditor(OperationDefinition operation)
        {
            if (operation == null)
                return;

            OperationEditorWindow.OpenForEdit(
                operation,
                AssetDatabaseAccessor.OperationCatalog,
                _ => RefreshOperationSelectorVisuals());
        }

        #endregion

        #region Deletion

        private void DeleteCategory(AssetCategoryDefinition category)
        {
            if (category == null)
                return;

            if (!EditorUtility.DisplayDialog(
                "Delete Category",
                $"Delete category '{category.DisplayName}'?",
                "Delete",
                "Cancel"))
                return;

            string categoryId = category.CategoryId;
            string assetPath = AssetDatabase.GetAssetPath(category);

            AssetDatabaseAccessor.CategoryRegistry.UnregisterCategory(category);
            AssetDatabaseAccessor.CategoryRegistry.RebuildIndex();

            if (!string.IsNullOrEmpty(assetPath) && !AssetDatabase.DeleteAsset(assetPath))
            {
                AssetDatabaseAccessor.CategoryRegistry.RegisterCategory(category);
                AssetDatabaseAccessor.CategoryRegistry.RebuildIndex();
                Debug.LogError($"Failed to delete category asset: {assetPath}");
                return;
            }

            RemoveCategoryReference(categoryId);
            taxonomySession.RemoveDefinition(category);

            EditorUtility.SetDirty(AssetDatabaseAccessor.CategoryRegistry);
            AssetDatabase.SaveAssets();

            RefreshCategorySelectorVisuals();
        }

        private void DeleteTag(AssetTagDefinition tag)
        {
            if (tag == null) return;

            if (!EditorUtility.DisplayDialog("Delete Tag", $"Delete tag '{tag.DisplayName}'?", "Delete", "Cancel"))
                return;

            string tagId = tag.TagId;
            string assetPath = AssetDatabase.GetAssetPath(tag);

            AssetDatabaseAccessor.TagRegistry.UnregisterTag(tag);
            AssetDatabaseAccessor.TagRegistry.RebuildIndex();

            if (!string.IsNullOrEmpty(assetPath) && !AssetDatabase.DeleteAsset(assetPath))
            {
                AssetDatabaseAccessor.TagRegistry.RegisterTag(tag);
                AssetDatabaseAccessor.TagRegistry.RebuildIndex();
                Debug.LogError($"Failed to delete tag asset: {assetPath}");
                return;
            }

            RemoveTagReference(tagId);
            taxonomySession.RemoveDefinition(tag);

            EditorUtility.SetDirty(AssetDatabaseAccessor.TagRegistry);
            AssetDatabase.SaveAssets();

            RefreshTagSelectorVisuals();
            RefreshSelectedTags();
        }

        private void DeleteOperation(OperationDefinition operation)
        {
            if (operation == null) return;

            if (!EditorUtility.DisplayDialog("Delete Operation", $"Delete operation '{operation.DisplayName}'?", "Delete", "Cancel"))
                return;

            string operationId = operation.OperationId;
            string assetPath = AssetDatabase.GetAssetPath(operation);

            AssetDatabaseAccessor.OperationCatalog.UnregisterOperation(operation);
            AssetDatabaseAccessor.OperationCatalog.RebuildIndex();

            if (!string.IsNullOrEmpty(assetPath) && !AssetDatabase.DeleteAsset(assetPath))
            {
                AssetDatabaseAccessor.OperationCatalog.RegisterOperation(operation);
                AssetDatabaseAccessor.OperationCatalog.RebuildIndex();
                Debug.LogError($"Failed to delete operation asset: {assetPath}");
                return;
            }

            RemoveOperationReference(operationId);
            taxonomySession.RemoveDefinition(operation);

            EditorUtility.SetDirty(AssetDatabaseAccessor.OperationCatalog);
            AssetDatabase.SaveAssets();

            RefreshOperationSelectorVisuals();
            RefreshSelectedOperations();
        }

        private void RemoveCategoryReference(string categoryId)
        {
            if (string.IsNullOrWhiteSpace(categoryId)) return;

            SerializedProperty property = serializedObject.FindProperty("categoryId");

            if (property != null && string.Equals(property.stringValue, categoryId, StringComparison.OrdinalIgnoreCase))
            {
                property.stringValue = string.Empty;
                serializedObject.ApplyModifiedProperties();
            }

            categorySelection.SetSelectedIds(
                categorySelection.SelectedIds
                    .Where(id => !string.Equals(id, categoryId, StringComparison.OrdinalIgnoreCase)));

            RefreshSelectedCategory();
            categoryHierarchy?.Refresh();
        }

        private void RemoveTagReference(string tagId)
        {
            if (string.IsNullOrWhiteSpace(tagId)) return;

            List<string> ids = tagSelection.SelectedIds
                .Where(id => !string.Equals(id, tagId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            tagSelection.SetSelectedIds(ids);
            WriteStringArray("tagIds", ids);
            RefreshSelectedTags();
            tagHierarchy?.Refresh();
        }

        private void RemoveOperationReference(string operationId)
        {
            if (string.IsNullOrWhiteSpace(operationId)) return;

            List<string> ids = operationSelection.SelectedIds
                .Where(id => !string.Equals(id, operationId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            operationSelection.SetSelectedIds(ids);
            WriteStringArray("supportedOperationIds", ids);
            RefreshSelectedOperations();
        }

        #endregion

        #region Creation

        private void CreateCategory()
        {
            CategoryEditorWindow.OpenForCreate(
                AssetDatabaseAccessor.CategoryRegistry, "",
                _ => HandleTaxonomyDefinitionChanged());
        }

        private void CreateTag()
        {
            TagEditorWindow.OpenForCreate(
                AssetDatabaseAccessor.TagRegistry, "",
                _ => HandleTaxonomyDefinitionChanged());
        }

        private void CreateOperation()
        {
            OperationEditorWindow.OpenForCreate(
                AssetDatabaseAccessor.OperationCatalog, "",
                _ => HandleTaxonomyDefinitionChanged());
        }

        #endregion

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            if (taxonomySession != null)
            {
                taxonomySession.DefinitionRegistered -= HandleTaxonomyDefinitionRegistered;
                taxonomySession.DefinitionChanged -= HandleTaxonomyDefinitionChanged;
            }

            objectThumbnailPreview?.Dispose();
            objectThumbnailPreview = null;

            root.RemoveFromHierarchy();

            thumbnailPreview = null;
        }
    }
}
