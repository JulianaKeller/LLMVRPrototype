using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using Unity.ProjectAuditor.Editor;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    public delegate string ParentDefinitionResolver(GeneratedTaxonomyMetadata metadata);

    public static class TaxonomyMetadataApplier
    {
        public static bool Apply(ScriptableObject definition, GeneratedMetadata metadata)
        {
            if (definition == null || metadata == null)
                return false;

            var serializedObject = new SerializedObject(definition);
            return Apply(serializedObject, metadata);
        }

        public static bool Apply(SerializedObject serializedObject, GeneratedMetadata metadata, ParentDefinitionResolver parentResolver = null)
        {
            Debug.Log("Applying generated metadata to definition: " + serializedObject.targetObject.name);
            Debug.Log("Generated metadata: " + metadata.ToString());

            if (serializedObject == null || metadata == null)
                return false;

            serializedObject.Update();

            bool changed = false;

            changed |= ApplyDescription(serializedObject, metadata.Description);

            changed |= ApplySynonyms(serializedObject, metadata);

            if (metadata is GeneratedTaxonomyMetadata taxonomyMetadata &&
                parentResolver != null &&
                !string.IsNullOrWhiteSpace(taxonomyMetadata.Parent.DisplayName))
            {
                changed |= ApplyParent(
                    serializedObject,
                    taxonomyMetadata,
                    parentResolver);
            }

            if (changed)
            {
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(serializedObject.targetObject);
            }

            return changed;
        }

        private static bool ApplyDescription(SerializedObject serializedObject, string generatedDescription)
        {
            if (string.IsNullOrWhiteSpace(generatedDescription))
                return false;

            SerializedProperty description = serializedObject.FindProperty(MetadataJsonFields.Description);

            if (description == null || description.propertyType != SerializedPropertyType.String)
                return false;

            if (string.Equals(description.stringValue, generatedDescription, StringComparison.Ordinal))
                return false;

            description.stringValue = generatedDescription;
            return true;
        }

        private static bool ApplyParent(SerializedObject serializedObject, GeneratedTaxonomyMetadata taxonomyMetadata, ParentDefinitionResolver resolver)
        {
            if (taxonomyMetadata == null || string.IsNullOrWhiteSpace(taxonomyMetadata.Parent.DisplayName) || resolver == null)
                return false;

            string parentDisplayName = taxonomyMetadata.Parent.DisplayName;
            string parentDescription = taxonomyMetadata.Parent.Description;
            List<string> parentSynonyms = taxonomyMetadata.Parent.Synonyms;

            // Find parent property on serialized object (if it does not exist, stop early)
            SerializedProperty parentProperty = serializedObject.FindProperty(MetadataJsonFields.Parent);

            if (parentProperty == null || parentProperty.propertyType != SerializedPropertyType.String)
                return false;

            string parentId = resolver(taxonomyMetadata);

            if (string.IsNullOrWhiteSpace(parentId))
                return false;

            if (parentProperty.stringValue == parentId)
                return false;

            parentProperty.stringValue = parentId;
            return true;
        }

        private static bool ApplySynonyms(
            SerializedObject serializedObject,
            GeneratedMetadata metadata)
        {
            if (metadata.Synonyms == null || metadata.Synonyms.Count == 0)
            {
                return false;
            }

            SerializedProperty synonyms = serializedObject.FindProperty(MetadataJsonFields.Synonyms);

            if (synonyms == null || !synonyms.isArray)
                return false;

            int oldSize = synonyms.arraySize;

            synonyms.arraySize = metadata.Synonyms.Count + oldSize;

            for (int i = oldSize; i < synonyms.arraySize; i++)
                synonyms.GetArrayElementAtIndex(i).stringValue = metadata.Synonyms[i - oldSize];

            return true;
        }
    }
}