using LLMVRPrototype.Assets;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.EditorTools
{
    /// <summary>
    /// should apply the resolved taxonomy IDs to the asset definition.
    /// </summary>
    public static class AssetImportTaxonomyApplier
    {
        public static bool Apply(AssetDefinition definition, AssetImportTaxonomyResolution resolution, out List<string> errors)
        {
            errors = new List<string>();

            if (definition == null)
            {
                errors.Add("Asset definition is null.");
                return false;
            }

            if (resolution == null)
            {
                errors.Add("Taxonomy resolution is null.");
                return false;
            }

            if (!resolution.Success)
            {
                errors.Add("Taxonomy resolution was unsuccessful.");
                return false;
            }

            SerializedObject serializedObject = new SerializedObject(definition);
            SerializedProperty categoryProperty = serializedObject.FindProperty("categoryId");
            SerializedProperty tagsProperty = serializedObject.FindProperty("tagIds");
            SerializedProperty operationsProperty = serializedObject.FindProperty("supportedOperationIds");

            ValidateStringProperty(categoryProperty, "categoryId", errors);
            ValidateStringArrayProperty(tagsProperty, "tagIds", errors);
            ValidateStringArrayProperty(operationsProperty, "supportedOperationIds", errors);

            if (errors.Count > 0)
                return false;

            categoryProperty.stringValue = resolution.CategoryId ?? string.Empty;
            SetStringArray(tagsProperty, resolution.TagIds);
            SetStringArray(operationsProperty, resolution.OperationIds);

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(definition);

            return true;
        }

        private static void ValidateStringProperty(SerializedProperty property, string propertyName, List<string> errors)
        {
            if (property == null)
                errors.Add($"Serialized property '{propertyName}' was not found.");
            else if (property.propertyType != SerializedPropertyType.String)
                errors.Add($"Serialized property '{propertyName}' must be a string.");
        }

        private static void ValidateStringArrayProperty(SerializedProperty property, string propertyName, List<string> errors)
        {
            if (property == null)
            {
                errors.Add($"Serialized property '{propertyName}' was not found.");
                return;
            }

            if (!property.isArray || property.propertyType == SerializedPropertyType.String)
            {
                errors.Add($"Serialized property '{propertyName}' must be an array or list.");
                return;
            }

            if (property.arraySize > 0 && property.GetArrayElementAtIndex(0).propertyType != SerializedPropertyType.String)
                errors.Add($"Serialized property '{propertyName}' must contain strings.");
        }

        private static void SetStringArray(SerializedProperty property, IEnumerable<string> values)
        {
            string[] items = values?.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().ToArray()
                ?? System.Array.Empty<string>();

            property.arraySize = items.Length;

            for (int i = 0; i < items.Length; i++)
                property.GetArrayElementAtIndex(i).stringValue = items[i];
        }
    }
}
