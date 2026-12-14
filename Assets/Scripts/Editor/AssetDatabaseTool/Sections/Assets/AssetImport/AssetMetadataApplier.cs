using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using LLMVRPrototype.Assets;

namespace LLMVRPrototype.EditorTools
{
    public static class AssetMetadataApplier
    {
        public static bool TryApply(AssetDefinition definition, JObject generatedProperties, out List<string> errors)
        {
            errors = new List<string>();

            if (definition == null)
            {
                errors.Add("Asset definition is null.");
                return false;
            }

            if (generatedProperties == null)
            {
                errors.Add("Generated type-specific properties are null.");
                return false;
            }

            JObject schema;

            try
            {
                schema = AssetMetadataSchemaBuilder.Build(definition);
            }
            catch (Exception exception)
            {
                errors.Add($"Failed to build asset metadata schema: {exception.Message}");
                return false;
            }

            if (!ValidateObject(generatedProperties, schema, string.Empty, errors))
                return false;

            try
            {
                var serializedObject = new SerializedObject(definition);
                serializedObject.Update();

                if (!ApplyObject(serializedObject, generatedProperties, string.Empty, errors))
                    return false;

                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(definition);

                return true;
            }
            catch (Exception exception)
            {
                errors.Add($"Failed to apply generated asset metadata: {exception.Message}");
                return false;
            }
        }

        private static bool ValidateObject(JObject generated, JObject schema, string path, List<string> errors)
        {
            bool valid = true;

            foreach (JProperty generatedProperty in generated.Properties())
            {
                string propertyPath = string.IsNullOrEmpty(path)
                    ? generatedProperty.Name
                    : $"{path}.{generatedProperty.Name}";

                if (!schema.TryGetValue(generatedProperty.Name, StringComparison.Ordinal, out JToken schemaToken))
                {
                    errors.Add($"Property '{propertyPath}' is not permitted by the asset metadata schema.");
                    valid = false;
                    continue;
                }

                if (!ValidateToken(generatedProperty.Value, schemaToken, propertyPath, errors))
                    valid = false;
            }

            return valid;
        }

        private static bool ValidateToken(JToken generated, JToken schema, string path, List<string> errors)
        {
            if (generated == null || generated.Type == JTokenType.Null)
            {
                errors.Add($"Property '{path}' cannot be null.");
                return false;
            }

            if (schema is JObject schemaObject)
            {
                if (!(generated is JObject generatedObject))
                {
                    errors.Add($"Property '{path}' must be a JSON object.");
                    return false;
                }

                return ValidateObject(generatedObject, schemaObject, path, errors);
            }

            if (schema is JArray schemaArray)
            {
                if (!(generated is JArray generatedArray))
                {
                    errors.Add($"Property '{path}' must be a JSON array.");
                    return false;
                }

                if (generatedArray.Count == 0)
                    return true;

                if (schemaArray.Count == 0)
                {
                    errors.Add($"Property '{path}' is an empty array in the schema, so its element type cannot be determined.");
                    return false;
                }

                JToken elementSchema = schemaArray[0];
                bool valid = true;

                for (int i = 0; i < generatedArray.Count; i++)
                {
                    if (!ValidateToken(generatedArray[i], elementSchema, $"{path}[{i}]", errors))
                        valid = false;
                }

                return valid;
            }

            if (schema.Type == JTokenType.String)
            {
                if (generated.Type == JTokenType.String)
                    return true;

                errors.Add($"Property '{path}' must be a string.");
                return false;
            }

            if (schema.Type == JTokenType.Boolean)
            {
                if (generated.Type == JTokenType.Boolean)
                    return true;

                errors.Add($"Property '{path}' must be a boolean.");
                return false;
            }

            if (schema.Type == JTokenType.Integer)
            {
                if (generated.Type == JTokenType.Integer)
                    return true;

                errors.Add($"Property '{path}' must be an integer.");
                return false;
            }

            if (schema.Type == JTokenType.Float)
            {
                if (generated.Type == JTokenType.Integer || generated.Type == JTokenType.Float)
                    return true;

                errors.Add($"Property '{path}' must be a number.");
                return false;
            }

            errors.Add($"Property '{path}' has an unsupported schema type.");
            return false;
        }

        private static bool ApplyObject(SerializedObject serializedObject, JObject generated, string parentPath, List<string> errors)
        {
            foreach (JProperty generatedProperty in generated.Properties())
            {
                string propertyPath = string.IsNullOrEmpty(parentPath)
                    ? generatedProperty.Name
                    : $"{parentPath}.{generatedProperty.Name}";

                SerializedProperty property = serializedObject.FindProperty(propertyPath);

                if (property == null)
                {
                    errors.Add($"Could not find serialized property '{propertyPath}'.");
                    return false;
                }

                if (!ApplyProperty(property, generatedProperty.Value, propertyPath, errors))
                    return false;
            }

            return true;
        }

        private static bool ApplyProperty(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
                return ApplyArray(property, token, path, errors);

            switch (property.propertyType)
            {
                case SerializedPropertyType.String:
                    property.stringValue = token.Value<string>();
                    return true;

                case SerializedPropertyType.Boolean:
                    property.boolValue = token.Value<bool>();
                    return true;

                case SerializedPropertyType.Integer:
                    if (!TryGetLong(token, out long integerValue) ||
                        integerValue < int.MinValue ||
                        integerValue > int.MaxValue)
                    {
                        errors.Add($"Property '{path}' contains an integer outside the supported range.");
                        return false;
                    }

                    property.longValue = integerValue;
                    return true;

                case SerializedPropertyType.Float:
                    if (!TryGetDouble(token, out double floatValue) ||
                        double.IsNaN(floatValue) ||
                        double.IsInfinity(floatValue) ||
                        floatValue < -float.MaxValue ||
                        floatValue > float.MaxValue)
                    {
                        errors.Add($"Property '{path}' contains an invalid floating-point value.");
                        return false;
                    }

                    property.doubleValue = floatValue;
                    return true;

                case SerializedPropertyType.Enum:
                    return ApplyEnum(property, token, path, errors);

                case SerializedPropertyType.Vector2:
                    return ApplyVector2(property, token, path, errors);

                case SerializedPropertyType.Vector3:
                    return ApplyVector3(property, token, path, errors);

                case SerializedPropertyType.Vector4:
                    return ApplyVector4(property, token, path, errors);

                case SerializedPropertyType.Color:
                    return ApplyColor(property, token, path, errors);

                case SerializedPropertyType.Generic:
                    if (!(token is JObject nestedObject))
                    {
                        errors.Add($"Property '{path}' must be a JSON object.");
                        return false;
                    }

                    return ApplyNestedObject(property, nestedObject, path, errors);

                default:
                    errors.Add($"Property '{path}' uses unsupported serialized type '{property.propertyType}'.");
                    return false;
            }
        }

        private static bool ApplyArray(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (!(token is JArray array))
            {
                errors.Add($"Property '{path}' must be a JSON array.");
                return false;
            }

            SerializedProperty elementTemplate = property.arraySize > 0
                ? property.GetArrayElementAtIndex(0).Copy()
                : null;

            property.arraySize = array.Count;

            for (int i = 0; i < array.Count; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);

                if (elementTemplate != null && element.propertyType != elementTemplate.propertyType)
                {
                    errors.Add($"Array element '{path}[{i}]' has an unexpected serialized type.");
                    return false;
                }

                if (!ApplyProperty(element, array[i], $"{path}[{i}]", errors))
                    return false;
            }

            return true;
        }

        private static bool ApplyNestedObject(SerializedProperty property, JObject generated, string path, List<string> errors)
        {
            foreach (JProperty generatedProperty in generated.Properties())
            {
                SerializedProperty child = property.FindPropertyRelative(generatedProperty.Name);

                if (child == null)
                {
                    errors.Add($"Could not find nested serialized property '{path}.{generatedProperty.Name}'.");
                    return false;
                }

                if (!ApplyProperty(child, generatedProperty.Value, $"{path}.{generatedProperty.Name}", errors))
                    return false;
            }

            return true;
        }

        private static bool ApplyEnum(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (token.Type != JTokenType.String)
            {
                errors.Add($"Enum property '{path}' must be represented by its name as a string.");
                return false;
            }

            string enumName = token.Value<string>();
            string[] enumNames = property.enumNames;

            int index = Array.IndexOf(enumNames, enumName);

            if (index < 0)
            {
                errors.Add($"'{enumName}' is not a valid value for enum property '{path}'.");
                return false;
            }

            property.enumValueIndex = index;
            return true;
        }

        private static bool ApplyVector2(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (!TryGetComponent(token, "x", out float x) ||
                !TryGetComponent(token, "y", out float y))
            {
                errors.Add($"Vector2 property '{path}' must contain numeric x and y values.");
                return false;
            }

            property.vector2Value = new Vector2(x, y);
            return true;
        }

        private static bool ApplyVector3(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (!TryGetComponent(token, "x", out float x) ||
                !TryGetComponent(token, "y", out float y) ||
                !TryGetComponent(token, "z", out float z))
            {
                errors.Add($"Vector3 property '{path}' must contain numeric x, y, and z values.");
                return false;
            }

            property.vector3Value = new Vector3(x, y, z);
            return true;
        }

        private static bool ApplyVector4(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (!TryGetComponent(token, "x", out float x) ||
                !TryGetComponent(token, "y", out float y) ||
                !TryGetComponent(token, "z", out float z) ||
                !TryGetComponent(token, "w", out float w))
            {
                errors.Add($"Vector4 property '{path}' must contain numeric x, y, z, and w values.");
                return false;
            }

            property.vector4Value = new Vector4(x, y, z, w);
            return true;
        }

        private static bool ApplyColor(SerializedProperty property, JToken token, string path, List<string> errors)
        {
            if (!TryGetComponent(token, "r", out float r) ||
                !TryGetComponent(token, "g", out float g) ||
                !TryGetComponent(token, "b", out float b) ||
                !TryGetComponent(token, "a", out float a))
            {
                errors.Add($"Color property '{path}' must contain numeric r, g, b, and a values.");
                return false;
            }

            property.colorValue = new Color(r, g, b, a);
            return true;
        }

        private static bool TryGetComponent(JToken token, string name, out float value)
        {
            value = 0f;

            if (!(token is JObject obj) ||
                !obj.TryGetValue(name, StringComparison.Ordinal, out JToken component) ||
                !TryGetDouble(component, out double number) ||
                double.IsNaN(number) ||
                double.IsInfinity(number) ||
                number < -float.MaxValue ||
                number > float.MaxValue)
            {
                return false;
            }

            value = (float)number;
            return true;
        }

        private static bool TryGetLong(JToken token, out long value)
        {
            value = 0;

            if (token == null || token.Type != JTokenType.Integer)
                return false;

            try
            {
                value = token.Value<long>();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryGetDouble(JToken token, out double value)
        {
            value = 0d;

            if (token == null ||
                (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                return false;
            }

            try
            {
                value = token.Value<double>();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
