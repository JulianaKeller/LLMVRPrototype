using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using LLMVRPrototype.Assets;

namespace LLMVRPrototype.EditorTools
{
    public static class AssetMetadataSchemaBuilder
    {
        public static JObject Build(AssetDefinition definition)
        {
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));

            var serializedObject = new SerializedObject(definition);
            serializedObject.Update();

            var result = new JObject();
            var iterator = serializedObject.GetIterator();

            if (!iterator.NextVisible(true))
                return result;

            do
            {
                if (iterator.depth != 0)
                    continue;

                FieldInfo field = GetFieldInfo(iterator);

                if (!IsEligibleField(field))
                    continue;

                JToken token = BuildPropertyToken(iterator, field);

                if (token != null)
                    result[iterator.name] = token;
            }
            while (iterator.NextVisible(false));

            return result;
        }

        public static string BuildJsonExample(AssetDefinition definition)
        {
            return Build(definition).ToString(Formatting.Indented);
        }

        private static JToken BuildPropertyToken(SerializedProperty property, FieldInfo field)
        {
            return property == null || field == null ? null : BuildPropertyToken(property, field.FieldType);
        }

        private static JToken BuildPropertyToken(SerializedProperty property, Type propertyType)
        {
            if (property == null || propertyType == null)
                return null;

            if (property.isArray && property.propertyType != SerializedPropertyType.String)
                return BuildArrayToken(property, propertyType);

            switch (property.propertyType)
            {
                case SerializedPropertyType.String:
                    return new JValue(property.stringValue);

                case SerializedPropertyType.Boolean:
                    return new JValue(property.boolValue);

                case SerializedPropertyType.Integer:
                    return new JValue(property.longValue);

                case SerializedPropertyType.Float:
                    return new JValue(property.doubleValue);

                case SerializedPropertyType.Enum:
                    return BuildEnumToken(property);

                case SerializedPropertyType.Vector2:
                    return BuildVector2Token(property.vector2Value);

                case SerializedPropertyType.Vector3:
                    return BuildVector3Token(property.vector3Value);

                case SerializedPropertyType.Vector4:
                    return BuildVector4Token(property.vector4Value);

                case SerializedPropertyType.Color:
                    return BuildColorToken(property.colorValue);

                case SerializedPropertyType.Generic:
                    return BuildNestedObjectToken(property);

                default:
                    return null;
            }
        }

        private static JToken BuildArrayToken(SerializedProperty property, Type collectionType)
        {
            Type elementType = GetCollectionElementType(collectionType);

            if (elementType == null)
                return null;

            var result = new JArray();

            if (property.arraySize == 0)
            {
                JToken elementTemplate = BuildTypeTemplate(elementType);

                if (elementTemplate != null)
                    result.Add(elementTemplate);

                return result;
            }

            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                JToken token = BuildPropertyToken(element, elementType);

                if (token != null)
                    result.Add(token);
            }

            return result;
        }

        private static JToken BuildTypeTemplate(Type type)
        {
            Type nullableUnderlyingType = Nullable.GetUnderlyingType(type);

            if (nullableUnderlyingType != null)
                type = nullableUnderlyingType;

            if (type == typeof(string))
                return new JValue(string.Empty);

            if (type == typeof(bool))
                return new JValue(false);

            if (type == typeof(int) || type == typeof(long) || type == typeof(short) ||
                type == typeof(byte) || type == typeof(uint) || type == typeof(ulong) ||
                type == typeof(ushort) || type == typeof(sbyte))
                return new JValue(0);

            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                return new JValue(0f);

            if (type.IsEnum)
                return new JValue(Enum.GetNames(type).Length > 0 ? Enum.GetNames(type)[0] : string.Empty);

            if (type == typeof(Vector2))
                return new JObject { ["x"] = 0f, ["y"] = 0f };

            if (type == typeof(Vector3))
                return new JObject { ["x"] = 0f, ["y"] = 0f, ["z"] = 0f };

            if (type == typeof(Vector4))
                return new JObject { ["x"] = 0f, ["y"] = 0f, ["z"] = 0f, ["w"] = 0f };

            if (type == typeof(Color))
                return new JObject { ["r"] = 0f, ["g"] = 0f, ["b"] = 0f, ["a"] = 1f };

            if (IsCollectionType(type))
            {
                Type elementType = GetCollectionElementType(type);
                var array = new JArray();

                if (elementType != null)
                {
                    JToken elementTemplate = BuildTypeTemplate(elementType);

                    if (elementTemplate != null)
                        array.Add(elementTemplate);
                }

                return array;
            }

            if (IsSerializableObjectType(type))
                return BuildObjectTypeTemplate(type);

            return null;
        }

        private static JObject BuildObjectTypeTemplate(Type type)
        {
            var result = new JObject();

            foreach (FieldInfo field in GetSerializableFields(type))
            {
                if (!IsEligibleField(field))
                    continue;

                JToken token = BuildTypeTemplate(field.FieldType);

                if (token != null)
                    result[field.Name] = token;
            }

            return result.Count > 0 ? result : null;
        }

        private static JObject BuildNestedObjectToken(SerializedProperty property)
        {
            var result = new JObject();
            var iterator = property.Copy();
            var endProperty = iterator.GetEndProperty();
            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren) &&
                   !SerializedProperty.EqualContents(iterator, endProperty))
            {
                enterChildren = false;

                if (iterator.depth != property.depth + 1)
                    continue;

                FieldInfo field = GetFieldInfo(iterator);

                if (!IsEligibleField(field))
                    continue;

                JToken token = BuildPropertyToken(iterator, field);

                if (token != null)
                    result[iterator.name] = token;
            }

            return result.Count > 0 ? result : null;
        }

        private static JToken BuildEnumToken(SerializedProperty property)
        {
            string[] enumNames = property.enumNames;

            if (enumNames == null ||
                property.enumValueIndex < 0 ||
                property.enumValueIndex >= enumNames.Length)
            {
                return new JValue(string.Empty);
            }

            return new JValue(enumNames[property.enumValueIndex]);
        }

        private static JObject BuildVector2Token(Vector2 value)
        {
            return new JObject { ["x"] = value.x, ["y"] = value.y };
        }

        private static JObject BuildVector3Token(Vector3 value)
        {
            return new JObject { ["x"] = value.x, ["y"] = value.y, ["z"] = value.z };
        }

        private static JObject BuildVector4Token(Vector4 value)
        {
            return new JObject { ["x"] = value.x, ["y"] = value.y, ["z"] = value.z, ["w"] = value.w };
        }

        private static JObject BuildColorToken(Color value)
        {
            return new JObject { ["r"] = value.r, ["g"] = value.g, ["b"] = value.b, ["a"] = value.a };
        }

        private static bool IsEligibleField(FieldInfo field)
        {
            if (field == null || field.IsStatic || field.IsInitOnly)
                return false;

            if (Attribute.IsDefined(field, typeof(NonSerializedAttribute)))
                return false;

            if (!Attribute.IsDefined(field, typeof(LLMMetadataFieldAttribute)))
                return false;

            if (!IsUnitySerializableField(field))
                return false;

            return IsSupportedType(field.FieldType);
        }

        private static bool IsUnitySerializableField(FieldInfo field)
        {
            bool serialized =
                field.IsPublic ||
                Attribute.IsDefined(field, typeof(SerializeField)) ||
                Attribute.IsDefined(field, typeof(SerializeReference));

            if (!serialized)
                return false;

            if (Attribute.IsDefined(field, typeof(HideInInspector)))
                return false;

            return true;
        }

        private static bool IsSupportedType(Type type)
        {
            if (type == null)
                return false;

            Type nullableType = Nullable.GetUnderlyingType(type);

            if (nullableType != null)
                type = nullableType;

            if (type == typeof(string) || type == typeof(bool) ||
                type == typeof(int) || type == typeof(long) ||
                type == typeof(short) || type == typeof(byte) ||
                type == typeof(uint) || type == typeof(ulong) ||
                type == typeof(ushort) || type == typeof(sbyte) ||
                type == typeof(float) || type == typeof(double) ||
                type == typeof(decimal) || type.IsEnum ||
                type == typeof(Vector2) || type == typeof(Vector3) ||
                type == typeof(Vector4) || type == typeof(Color))
            {
                return true;
            }

            if (IsCollectionType(type))
                return GetCollectionElementType(type) != null &&
                       IsSupportedType(GetCollectionElementType(type));

            return IsSerializableObjectType(type);
        }

        private static bool IsCollectionType(Type type)
        {
            return type.IsArray ||
                   (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>));
        }

        private static Type GetCollectionElementType(Type type)
        {
            if (type.IsArray)
                return type.GetElementType();

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                return type.GetGenericArguments()[0];

            return null;
        }

        private static bool IsSerializableObjectType(Type type)
        {
            if (type == null || type.IsPrimitive || type.IsEnum || type == typeof(string))
                return false;

            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                return false;

            return type.IsSerializable;
        }

        private static IEnumerable<FieldInfo> GetSerializableFields(Type type)
        {
            var fields = new List<FieldInfo>();

            while (type != null && type != typeof(object))
            {
                fields.AddRange(type.GetFields(
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly));

                type = type.BaseType;
            }

            return fields;
        }

        private static FieldInfo GetFieldInfo(SerializedProperty property)
        {
            Type currentType = property.serializedObject.targetObject.GetType();
            string[] pathParts = property.propertyPath.Split('.');
            FieldInfo lastField = null;

            foreach (string part in pathParts)
            {
                if (part == "Array")
                    continue;

                if (part.StartsWith("data[", StringComparison.Ordinal))
                {
                    if (currentType.IsArray)
                        currentType = currentType.GetElementType();
                    else if (currentType.IsGenericType)
                        currentType = currentType.GetGenericArguments()[0];

                    continue;
                }

                lastField = FindFieldInHierarchy(currentType, part);

                if (lastField == null)
                    return null;

                currentType = lastField.FieldType;
            }

            return lastField;
        }

        private static FieldInfo FindFieldInHierarchy(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);

                if (field != null)
                    return field;

                type = type.BaseType;
            }

            return null;
        }
    }
}