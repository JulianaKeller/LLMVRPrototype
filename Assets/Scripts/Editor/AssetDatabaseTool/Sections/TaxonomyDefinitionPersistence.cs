using LLMVRPrototype.Assets;
using LLMVRPrototype.EditorTools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    /// <summary>
    /// Check whether the tag or category parent already exists.
    /// Create a ScriptableObject if it doesn't.
    /// Generate a unique ID.
    /// Apply the generated display name, description and synonyms.
    /// Save it using AssetDatabase.CreateAsset.
    /// Register it in the appropriate registry.
    /// Rebuild the registry index.
    /// Return its ID.
    /// </summary>
    public static class TaxonomyDefinitionPersistence
    {
        private static string ResolveTagParent(GeneratedTagMetadata metadata)
        {
            if (AssetDatabaseAccessor.TagRegistry.ContainsNameFuzzy(
                metadata.Parent.DisplayName, out string existingId))
            {
                return existingId;
            }

            return Create<AssetTagDefinition>(
                metadata,
                id => AssetDatabaseAccessor.TagRegistry.ContainsId(id),
                definition => AssetDatabaseAccessor.TagRegistry.RegisterTag(definition));
        }

        private static string ResolveCategoryParent(GeneratedCategoryMetadata metadata)
        {
            if (AssetDatabaseAccessor.CategoryRegistry.ContainsNameFuzzy(
                metadata.Parent.DisplayName, out string existingId))
            {
                return existingId;
            }

            return Create<AssetCategoryDefinition>(
                metadata,
                id => AssetDatabaseAccessor.CategoryRegistry.ContainsId(id),
                definition => AssetDatabaseAccessor.CategoryRegistry.RegisterCategory(definition));
        }

        public static string Create<TDefinition>(
                GeneratedTaxonomyMetadata metadata,
                Func<string, bool> idExists,
                Func<TDefinition, bool> registerDefinition)
                where TDefinition : RegistryEntryDefinition
        {
            if (metadata == null ||
                string.IsNullOrWhiteSpace(metadata.Parent.DisplayName) ||
                string.IsNullOrWhiteSpace(DatabasePaths.DefinitionsFolder))
                return null;

            TDefinition definition = ScriptableObject.CreateInstance<TDefinition>();

            if (!EnsureFolderExists(DatabasePaths.DefinitionsFolder))
                return null;

            try
            {
                string parentName = NamingUtilities.NormalizeName(metadata.Parent.DisplayName);

                string id = NamingUtilities.GenerateId(parentName);

                definition.name = parentName;

                var serializedObject = new SerializedObject(definition);

                SerializedProperty parentIdProperty = serializedObject.FindProperty(MetadataJsonFields.Parent);

                SerializedProperty nameProperty = serializedObject.FindProperty(MetadataJsonFields.DisplayName);

                SerializedProperty descriptionProperty = serializedObject.FindProperty(MetadataJsonFields.Description);

                SerializedProperty synonymsProperty = serializedObject.FindProperty(MetadataJsonFields.Synonyms);

                if (parentIdProperty == null ||
                    nameProperty == null ||
                    descriptionProperty == null ||
                    synonymsProperty == null ||
                    parentIdProperty.propertyType != SerializedPropertyType.String ||
                    nameProperty.propertyType != SerializedPropertyType.String ||
                    descriptionProperty.propertyType != SerializedPropertyType.String ||
                    !synonymsProperty.isArray)
                {
                    Debug.LogError($"Could not initialize generated {typeof(TDefinition).Name}. One or more serialized properties are missing or have incorrect types.");

                    return null;
                }

                parentIdProperty.stringValue = id;
                nameProperty.stringValue = parentName;
                descriptionProperty.stringValue = metadata.Description ?? string.Empty;

                var synonyms = metadata.Synonyms?
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => NamingUtilities.NormalizeName(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                synonymsProperty.arraySize = synonyms?.Count ?? 0;

                for (int i = 0; i < synonymsProperty.arraySize; i++)
                    synonymsProperty.GetArrayElementAtIndex(i).stringValue = synonyms[i];

                serializedObject.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(definition);

                string fileName = NamingUtilities.SanitizeFileName(metadata.Parent.DisplayName);
                string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{DatabasePaths.DefinitionsFolder}/{definition.DefinitionType()}s/{fileName}.asset");

                AssetDatabase.CreateAsset(definition, assetPath);

                if (!registerDefinition(definition))
                {
                    AssetDatabase.DeleteAsset(assetPath);
                    return null;
                }

                EditorUtility.SetDirty(definition);
                ValidateDefinition(definition);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                return id;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return null;
            }
            finally
            {
                if (definition != null && !EditorUtility.IsPersistent(definition))
                    UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        public static bool SaveDefinitionToRegistry(RegistryEntryDefinition definition)
        {
            if (definition == null)
                return false;

            string folder = GetDefinitionFolder(definition);

            if (string.IsNullOrEmpty(folder) || !EnsureFolderExists(folder))
                return false;

            string displayName = GetDisplayName(definition);

            if (string.IsNullOrWhiteSpace(displayName))
                return false;

            string fileName = NamingUtilities.SanitizeFileName(displayName);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}.asset");

            AssetDatabase.CreateAsset(definition, assetPath);

            if (!AssetDatabaseAccessor.RegisterDefinition(definition))
            {
                AssetDatabase.DeleteAsset(assetPath);

                return false;
            }
            else
            {
                return true;
            }
        }

        private static string GetDefinitionFolder(ScriptableObject definition)
        {
            string folderName = definition switch
            {
                AssetCategoryDefinition => "AssetCategoryDefinitions",
                AssetTagDefinition => "AssetTagDefinitions",
                OperationDefinition => "OperationDefinitions",
                _ => null
            };

            return string.IsNullOrEmpty(folderName)
                ? null
                : $"{DatabasePaths.DefinitionsFolder}/{folderName}";
        }

        private static string GetDisplayName(ScriptableObject definition)
        {
            return definition switch
            {
                RegistryEntryDefinition entry => entry.DisplayName,
                _ => null
            };
        }

        public static bool PersistAndRegister(ScriptableObject definition)
        {
            // TODO do we still need SaveDefinitionToRegistry?
            if (definition == null)
                return false;

            string folder = GetDefinitionFolder(definition);

            if (string.IsNullOrEmpty(folder) || !EnsureFolderExists(folder))
                return false;

            string displayName = GetDisplayName(definition);

            if (string.IsNullOrWhiteSpace(displayName))
                return false;

            string fileName = NamingUtilities.SanitizeFileName(displayName);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}.asset");

            try
            {
                AssetDatabase.CreateAsset(definition, assetPath);

                if (!AssetDatabaseAccessor.RegisterDefinition(definition))
                {
                    AssetDatabase.DeleteAsset(assetPath);
                    return false;
                }

                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);

                if (AssetDatabase.Contains(definition))
                    AssetDatabase.DeleteAsset(assetPath);

                return false;
            }
        }

        public static bool EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return true;

            string[] parts = folderPath.Split('/');

            if (parts.Length == 0 || parts[0] != "Assets")
                return false;

            string currentPath = "Assets";

            for (int i = 1; i < parts.Length; i++)
            {
                string nextPath = $"{currentPath}/{parts[i]}";

                if (!AssetDatabase.IsValidFolder(nextPath))
                    AssetDatabase.CreateFolder(currentPath, parts[i]);

                if (!AssetDatabase.IsValidFolder(nextPath))
                    return false;

                currentPath = nextPath;
            }

            return true;
        }

        public static bool ValidateDefinition(RegistryEntryDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(definition.Id) ||
                string.IsNullOrWhiteSpace(definition.DisplayName))
            {
                return false;
            }

            return true;
        }
    }
}
