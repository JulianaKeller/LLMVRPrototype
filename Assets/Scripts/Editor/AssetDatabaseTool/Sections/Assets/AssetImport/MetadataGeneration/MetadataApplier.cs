using LLMVRPrototype.Assets;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    public static class MetadataApplier
    {
        public static bool CanApply(ScriptableObject definition, GeneratedMetadata metadata)
        {
            if (definition == null || metadata == null)
            {
                Debug.LogWarning("Cannot apply metadata because the definition or metadata is null.");
                return false;
            }

            return (definition, metadata) switch
            {
                (OperationDefinition, GeneratedOperationMetadata) => true,
                (AssetCategoryDefinition, GeneratedTaxonomyMetadata) => true,
                (AssetTagDefinition, GeneratedTaxonomyMetadata) => true,
                _ => false
            };
        }

        public static bool Apply(ScriptableObject definition, GeneratedMetadata metadata)
        {
            if (definition == null || metadata == null)
            {
                Debug.LogWarning("Cannot apply metadata because the definition or metadata is null.");
                return false;
            }

            var serializedObject = new SerializedObject(definition);
            return Apply(serializedObject, metadata);
        }

        public static bool Apply(SerializedObject serializedObject, GeneratedMetadata metadata)
        {
            if (serializedObject == null || metadata == null)
            {
                Debug.LogWarning("Cannot apply metadata because the serialized object or metadata is null.");
                return false;
            }

            if (metadata is GeneratedOperationMetadata operationMetadata)
            {
                if (!(serializedObject.targetObject is OperationDefinition))
                    return false;

                bool changed = TaxonomyMetadataApplier.Apply(serializedObject, metadata);
                changed |= OperationMetadataApplier.Apply(serializedObject, operationMetadata);
                return changed;
            }

            if (metadata is GeneratedTaxonomyMetadata)
            {
                if (!(serializedObject.targetObject is AssetCategoryDefinition) &&
                    !(serializedObject.targetObject is AssetTagDefinition))
                    return false;

                return TaxonomyMetadataApplier.Apply(serializedObject, metadata);
            }

            return false;
        }
    }
}