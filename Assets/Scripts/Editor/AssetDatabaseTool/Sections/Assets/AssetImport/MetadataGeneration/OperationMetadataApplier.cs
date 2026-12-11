using LLMVRPrototype.Assets;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    /// <summary>
    /// Applies operation descriptions, target settings, and nested parameter configurations. Designed to support future nested operation objects.
    /// </summary>
    public static class OperationMetadataApplier
    {
        /// <summary>
        /// Validate the target and metadata, update the SerializedObject once, apply operation settings and parameters, then commit once if anything changed.
        /// </summary>
        public static bool Apply(SerializedObject serializedObject, GeneratedOperationMetadata metadata)
        {
            if (serializedObject == null || serializedObject.targetObject == null || metadata == null)
                return false;

            if (!(serializedObject.targetObject is OperationDefinition))
                return false;

            serializedObject.Update();

            ApplyGeneratedOperationSettings(serializedObject, metadata);
            ApplyGeneratedParameters(serializedObject, metadata.Parameters);

            bool changed = serializedObject.ApplyModifiedProperties();

            if (changed)
                EditorUtility.SetDirty(serializedObject.targetObject);

            return changed;
        }

        #region private applier methods

        private static void ApplyGeneratedOperationSettings(SerializedObject serializedDefinition, GeneratedOperationMetadata metadata)
        {
            if (serializedDefinition == null)
                return;

            //serializedDefinition.Update();

            SerializedProperty targetTypeProperty = serializedDefinition.FindProperty("targetType");

            if (targetTypeProperty != null && targetTypeProperty.propertyType == SerializedPropertyType.Enum)
            {
                int enumIndex = Array.IndexOf(
                    targetTypeProperty.enumNames,
                    metadata.TargetType.ToString());

                if (enumIndex >= 0)
                    targetTypeProperty.enumValueIndex = enumIndex;
            }

            SerializedProperty requiresTargetProperty = serializedDefinition.FindProperty("requiresTarget");

            if (requiresTargetProperty != null)
                requiresTargetProperty.boolValue = metadata.RequiresTarget;

            //serializedDefinition.ApplyModifiedProperties();
        }

        private static void ApplyGeneratedParameters(SerializedObject serializedDefinition, List<GeneratedOperationParameterMetadata> generatedParameters)
        {
            if (serializedDefinition == null || generatedParameters == null || generatedParameters.Count == 0)
                return;

            //serializedDefinition.Update();

            SerializedProperty parametersProperty = serializedDefinition.FindProperty("parameters");

            if (parametersProperty == null || !parametersProperty.isArray)
            {
                Debug.LogError("Could not find the serialized operation parameters list.");
                return;
            }

            // Store indices rather than SerializedProperty references.
            var existingParameters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < parametersProperty.arraySize; i++)
            {
                SerializedProperty element = parametersProperty.GetArrayElementAtIndex(i);
                SerializedProperty idProperty = element.FindPropertyRelative("parameterId");

                if (idProperty != null && !string.IsNullOrWhiteSpace(idProperty.stringValue))
                    existingParameters[idProperty.stringValue] = i;
            }

            bool changed = false;

            foreach (GeneratedOperationParameterMetadata generatedParameter in generatedParameters)
            {
                if (!ValidateGeneratedParameter(generatedParameter))
                    continue;

                if (existingParameters.TryGetValue(generatedParameter.ParameterId, out int existingIndex))
                {
                    SerializedProperty existingProperty = parametersProperty.GetArrayElementAtIndex(existingIndex);

                    SerializedProperty typeProperty = existingProperty.FindPropertyRelative("parameterType");

                    if (typeProperty == null)
                        continue;

                    string existingTypeName = typeProperty.enumNames[typeProperty.enumValueIndex];
                    string generatedTypeName = generatedParameter.ParameterType.ToString();

                    if (!string.Equals(existingTypeName, generatedTypeName, StringComparison.Ordinal))
                    {
                        Debug.LogWarning(
                            $"Generated parameter '{generatedParameter.ParameterId}' has type '{generatedTypeName}', " +
                            $"but the existing parameter has type '{existingTypeName}'. The existing parameter was not modified.");

                        continue;
                    }

                    changed |= EnrichParameterProperties(existingProperty, generatedParameter);
                    continue;
                }

                int newIndex = parametersProperty.arraySize;
                parametersProperty.InsertArrayElementAtIndex(newIndex);

                SerializedProperty newProperty = parametersProperty.GetArrayElementAtIndex(newIndex);

                ResetParameterProperties(newProperty);

                if (!PopulateParameterProperties(newProperty, generatedParameter))
                {
                    parametersProperty.DeleteArrayElementAtIndex(newIndex);
                    continue;
                }

                existingParameters[generatedParameter.ParameterId] = newIndex;
                changed = true;
            }

            /*if (changed)
            {
                serializedDefinition.ApplyModifiedProperties();
                serializedDefinition.Update();
            }*/
        }

        public static void ResetParameterProperties(SerializedProperty parameterProperty)
        {
            foreach (string configurationName in OperationParameterDefinition.ListConfigurationNames())
            {
                SerializedProperty configuration = parameterProperty.FindPropertyRelative(configurationName);

                if (configuration == null)
                    continue;

                SetBooleanProperty(configuration, "HasMinimum", false);
                SetBooleanProperty(configuration, "HasMaximum", false);
                SetBooleanProperty(configuration, "HasDefaultValue", false);

                ResetValueProperty(configuration.FindPropertyRelative("Minimum"));
                ResetValueProperty(configuration.FindPropertyRelative("Maximum"));
                ResetValueProperty(configuration.FindPropertyRelative("DefaultValue"));

                SerializedProperty allowedValues = configuration.FindPropertyRelative("AllowedValues");

                if (allowedValues != null && allowedValues.isArray)
                    allowedValues.arraySize = 0;
            }
        }

        private static void SetBooleanProperty(SerializedProperty parent, string propertyName, bool value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);

            if (property != null && property.propertyType == SerializedPropertyType.Boolean)
                property.boolValue = value;
        }

        private static void ResetValueProperty(SerializedProperty property)
        {
            if (property == null)
                return;

            switch (property.propertyType)
            {
                case SerializedPropertyType.String:
                    property.stringValue = string.Empty;
                    break;

                case SerializedPropertyType.Integer:
                    property.intValue = 0;
                    break;

                case SerializedPropertyType.Float:
                    property.floatValue = 0f;
                    break;

                case SerializedPropertyType.Boolean:
                    property.boolValue = false;
                    break;

                case SerializedPropertyType.Vector3:
                    property.vector3Value = Vector3.zero;
                    break;

                case SerializedPropertyType.Color:
                    property.colorValue = Color.clear;
                    break;
            }
        }

        private static bool EnrichParameterProperties(
    SerializedProperty parameterProperty,
    GeneratedOperationParameterMetadata generatedParameter)
        {
            bool changed = false;

            void SetStringIfEmpty(string propertyName, string generatedValue)
            {
                SerializedProperty property =
                    parameterProperty.FindPropertyRelative(propertyName);

                if (property != null &&
                    string.IsNullOrWhiteSpace(property.stringValue) &&
                    !string.IsNullOrWhiteSpace(generatedValue))
                {
                    property.stringValue = generatedValue;
                    changed = true;
                }
            }

            SetStringIfEmpty("displayName", generatedParameter.DisplayName);
            SetStringIfEmpty("description", generatedParameter.Description);

            SerializedProperty configuration = parameterProperty.FindPropertyRelative(OperationParameterDefinition.GetConfigurationPropertyName(generatedParameter.ParameterType));

            if (configuration == null)
                return changed;

            EnrichConstraint(
                configuration,
                "HasMinimum",
                "Minimum",
                generatedParameter.HasMinimum,
                generatedParameter.Minimum,
                ref changed);

            EnrichConstraint(
                configuration,
                "HasMaximum",
                "Maximum",
                generatedParameter.HasMaximum,
                generatedParameter.Maximum,
                ref changed);

            SerializedProperty hasDefaultProperty =
                configuration.FindPropertyRelative("HasDefaultValue");

            if (hasDefaultProperty != null &&
                !hasDefaultProperty.boolValue &&
                generatedParameter.HasDefaultValue)
            {
                SerializedProperty defaultProperty =
                    configuration.FindPropertyRelative("DefaultValue");

                if (SetTokenValue(defaultProperty, generatedParameter.DefaultValue))
                {
                    hasDefaultProperty.boolValue = true;
                    changed = true;
                }
            }

            SerializedProperty allowedValuesProperty =
                configuration.FindPropertyRelative("AllowedValues");

            if (allowedValuesProperty != null &&
                allowedValuesProperty.isArray &&
                allowedValuesProperty.arraySize == 0 &&
                generatedParameter.AllowedValues != null &&
                generatedParameter.AllowedValues.Count > 0)
            {
                if (SetTokenArrayProperty(
                    configuration,
                    "AllowedValues",
                    generatedParameter.AllowedValues))
                {
                    changed = true;
                }
            }

            return changed;
        }

        private static bool SetTokenValue(SerializedProperty property, JToken token)
        {
            if (property == null || token == null || token.Type == JTokenType.Null)
                return false;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.String:
                        if (token.Type != JTokenType.String)
                            return false;

                        property.stringValue = token.Value<string>();
                        return true;

                    case SerializedPropertyType.Boolean:
                        if (token.Type != JTokenType.Boolean)
                            return false;

                        property.boolValue = token.Value<bool>();
                        return true;

                    case SerializedPropertyType.Integer:
                        if (token.Type != JTokenType.Integer)
                            return false;

                        property.intValue = token.Value<int>();
                        return true;

                    case SerializedPropertyType.Float:
                        if (!IsNumericToken(token))
                            return false;

                        property.floatValue = token.Value<float>();
                        return true;

                    case SerializedPropertyType.Vector3:
                        if (!IsNumericArray(token, 3))
                            return false;

                        property.vector3Value = new Vector3(
                            token[0].Value<float>(),
                            token[1].Value<float>(),
                            token[2].Value<float>());

                        return true;

                    case SerializedPropertyType.Color:
                        if (!IsNumericArray(token, 4))
                            return false;

                        property.colorValue = new Color(
                            token[0].Value<float>(),
                            token[1].Value<float>(),
                            token[2].Value<float>(),
                            token[3].Value<float>());

                        return true;

                    default:
                        return false;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not convert generated value '{token}' to {property.propertyType}: {exception.Message}");
                return false;
            }
        }

        private static bool SetTokenArrayProperty(
            SerializedProperty parent,
            string propertyName,
            IReadOnlyList<JToken> values)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);

            if (property == null || !property.isArray ||
                property.propertyType == SerializedPropertyType.String)
                return false;

            int originalSize = property.arraySize;
            property.arraySize = values?.Count ?? 0;

            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);

                if (!SetTokenValue(element, values[i]))
                {
                    property.arraySize = originalSize;
                    return false;
                }
            }

            return true;
        }

        private static void EnrichConstraint(
            SerializedProperty configuration,
            string flagName,
            string valueName,
            bool generatedFlag,
            JToken generatedValue,
            ref bool changed)
        {
            if (!generatedFlag || generatedValue == null)
                return;

            SerializedProperty flagProperty =
                configuration.FindPropertyRelative(flagName);

            SerializedProperty valueProperty =
                configuration.FindPropertyRelative(valueName);

            if (flagProperty == null || valueProperty == null)
                return;

            if (flagProperty.boolValue)
                return;

            if (SetTokenValue(valueProperty, generatedValue))
            {
                flagProperty.boolValue = true;
                changed = true;
            }
        }

        private static bool ValidateGeneratedParameter(GeneratedOperationParameterMetadata parameter)
        {
            if (parameter == null)
                return false;

            if (string.IsNullOrWhiteSpace(parameter.ParameterId) ||
                string.IsNullOrWhiteSpace(parameter.DisplayName))
                return false;

            if (!Enum.IsDefined(typeof(OperationParameterType), parameter.ParameterType))
                return false;

            bool supportsConstraints =
                parameter.ParameterType == OperationParameterType.Integer ||
                parameter.ParameterType == OperationParameterType.Float ||
                parameter.ParameterType == OperationParameterType.Vector3;

            if (!supportsConstraints && (parameter.HasMinimum || parameter.HasMaximum))
            {
                Debug.LogWarning(
                    $"Parameter '{parameter.ParameterId}' defines minimum or maximum constraints for an unsupported type.");

                return false;
            }

            if (parameter.HasMinimum && !IsValidValue(parameter.Minimum, parameter.ParameterType))
                return false;

            if (parameter.HasMaximum && !IsValidValue(parameter.Maximum, parameter.ParameterType))
                return false;

            if (parameter.HasMinimum && parameter.HasMaximum)
            {
                if (!AreConstraintsValid(parameter.Minimum, parameter.Maximum, parameter.ParameterType))
                {
                    Debug.LogWarning(
                        $"Parameter '{parameter.ParameterId}' has invalid minimum and maximum values.");

                    return false;
                }
            }

            if (parameter.HasDefaultValue &&
                !IsValidValue(parameter.DefaultValue, parameter.ParameterType))
            {
                Debug.LogWarning(
                    $"Parameter '{parameter.ParameterId}' has an invalid default value.");

                return false;
            }

            if (parameter.AllowedValues != null)
            {
                foreach (JToken allowedValue in parameter.AllowedValues)
                {
                    if (!IsValidValue(allowedValue, parameter.ParameterType))
                    {
                        Debug.LogWarning(
                            $"Parameter '{parameter.ParameterId}' contains an invalid allowed value.");

                        return false;
                    }
                }
            }

            if (parameter.ParameterType == OperationParameterType.Enum)
            {
                if (parameter.AllowedValues == null || parameter.AllowedValues.Count == 0)
                {
                    Debug.LogWarning(
                        $"Enum parameter '{parameter.ParameterId}' must define at least one allowed value.");

                    return false;
                }

                if (parameter.HasDefaultValue &&
                    !parameter.AllowedValues.Any(value =>
                        string.Equals(
                            value.Value<string>(),
                            parameter.DefaultValue.Value<string>(),
                            StringComparison.Ordinal)))
                {
                    Debug.LogWarning(
                        $"Default value for enum parameter '{parameter.ParameterId}' must be one of its allowed values.");

                    return false;
                }
            }

            return true;
        }

        private static bool IsValidValue(JToken token, OperationParameterType type)
        {
            if (token == null || token.Type == JTokenType.Null)
                return false;

            switch (type)
            {
                case OperationParameterType.String:
                case OperationParameterType.AssetReference:
                case OperationParameterType.Enum:
                    return token.Type == JTokenType.String;

                case OperationParameterType.Boolean:
                    return token.Type == JTokenType.Boolean;

                case OperationParameterType.Integer:
                    return token.Type == JTokenType.Integer &&
                           token.Value<long>() >= int.MinValue &&
                           token.Value<long>() <= int.MaxValue;

                case OperationParameterType.Float:
                    return IsNumericToken(token);

                case OperationParameterType.Vector3:
                    return IsNumericArray(token, 3);

                case OperationParameterType.Color:
                    return IsNumericArray(token, 4);

                default:
                    return false;
            }
        }

        private static bool PopulateParameterProperties(
            SerializedProperty parameterProperty,
            GeneratedOperationParameterMetadata metadata)
        {
            bool success = true;

            success &= ScriptableObjectUtilities.SetStringProperty(parameterProperty, "parameterId", metadata.ParameterId);
            success &= ScriptableObjectUtilities.SetStringProperty(parameterProperty, "displayName", metadata.DisplayName);
            success &= ScriptableObjectUtilities.SetStringProperty(parameterProperty, "description", metadata.Description);
            success &= ScriptableObjectUtilities.SetEnumProperty(parameterProperty, "parameterType", metadata.ParameterType);
            success &= ScriptableObjectUtilities.SetBoolProperty(parameterProperty, "isRequired", metadata.IsRequired);

            string configurationName = OperationParameterDefinition.GetConfigurationPropertyName(metadata.ParameterType);

            if (configurationName == null)
                return false;

            SerializedProperty configuration =
                parameterProperty.FindPropertyRelative(configurationName);

            if (configuration == null)
            {
                Debug.LogError(
                    $"Could not find configuration '{configurationName}' for parameter '{metadata.ParameterId}'.");

                return false;
            }

            success &= ScriptableObjectUtilities.SetBoolProperty(configuration, "HasMinimum", metadata.HasMinimum);
            success &= ScriptableObjectUtilities.SetBoolProperty(configuration, "HasMaximum", metadata.HasMaximum);
            success &= ScriptableObjectUtilities.SetBoolProperty(configuration, "HasDefaultValue", metadata.HasDefaultValue);

            if (metadata.HasMinimum)
                success &= SetTokenValue(configuration.FindPropertyRelative("Minimum"), metadata.Minimum);

            if (metadata.HasMaximum)
                success &= SetTokenValue(configuration.FindPropertyRelative("Maximum"), metadata.Maximum);

            if (metadata.HasDefaultValue)
                success &= SetTokenValue(configuration.FindPropertyRelative("DefaultValue"), metadata.DefaultValue);

            if (metadata.AllowedValues != null)
                success &= SetTokenArrayProperty(
                    configuration,
                    "AllowedValues",
                    metadata.AllowedValues);

            return success;
        }

        private static bool IsNumericToken(JToken token)
        {
            return token != null &&
                   (token.Type == JTokenType.Integer || token.Type == JTokenType.Float);
        }

        private static bool IsNumericArray(JToken token, int expectedLength)
        {
            if (!(token is JArray array) || array.Count != expectedLength)
                return false;

            return array.All(IsNumericToken);
        }

        private static bool AreConstraintsValid(
            JToken minimum,
            JToken maximum,
            OperationParameterType type)
        {
            switch (type)
            {
                case OperationParameterType.Integer:
                    return minimum.Value<long>() <= maximum.Value<long>();

                case OperationParameterType.Float:
                    return minimum.Value<double>() <= maximum.Value<double>();

                case OperationParameterType.Vector3:
                    for (int i = 0; i < 3; i++)
                    {
                        if (minimum[i].Value<double>() > maximum[i].Value<double>())
                            return false;
                    }

                    return true;

                default:
                    return false;
            }
        }

        #endregion
    }
}
