using System;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype
{
    public static class ScriptableObjectUtilities
    {

        /// <summary>
        /// Sets a serialized string property on a scriptable object.
        /// </summary>
        public static void SetString(
            ScriptableObject definition,
            string propertyName,
            string value)
        {
            var serializedObject = new SerializedObject(definition);
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);

            if (property == null)
                throw new InvalidOperationException(
                    $"Serialized property '{propertyName}' was not found on {definition.GetType().Name}.");

            property.stringValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Sets a serialized string-array property on a scriptable object.
        /// </summary>
        public static void SetStringArray(
            ScriptableObject definition,
            string propertyName,
            string[] values)
        {
            var serializedObject = new SerializedObject(definition);
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);

            if (property == null)
                throw new InvalidOperationException(
                    $"Serialized property '{propertyName}' was not found on {definition.GetType().Name}.");

            property.arraySize = values.Length;

            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).stringValue = values[i];

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Sets a serialized object-reference property on a scriptable object.
        /// </summary>
        public static void SetObjectReference(
            ScriptableObject definition,
            string propertyName,
            UnityEngine.Object value)
        {
            var serializedObject = new SerializedObject(definition);
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);

            if (property == null)
                throw new InvalidOperationException(
                    $"Serialized property '{propertyName}' was not found on {definition.GetType().Name}.");

            property.objectReferenceValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        #region Serialized Property Helpers

        // TODO maybe move to external utility class

        public static bool SetStringProperty(
            SerializedProperty parent,
            string propertyName,
            string value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);

            if (property == null || property.propertyType != SerializedPropertyType.String)
                return false;

            property.stringValue = value ?? string.Empty;
            return true;
        }

        public static bool SetBoolProperty(
            SerializedProperty parent,
            string propertyName,
            bool value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);

            if (property == null || property.propertyType != SerializedPropertyType.Boolean)
                return false;

            property.boolValue = value;
            return true;
        }

        public static bool SetEnumProperty<TEnum>(
            SerializedProperty parent,
            string propertyName,
            TEnum value)
            where TEnum : struct, Enum
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);

            if (property == null || property.propertyType != SerializedPropertyType.Enum)
                return false;

            int enumIndex = Array.IndexOf(property.enumNames, value.ToString());

            if (enumIndex < 0)
                return false;

            property.enumValueIndex = enumIndex;
            return true;
        }

        #endregion
    }
}
