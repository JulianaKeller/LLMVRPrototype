using LLMVRPrototype.Assets;
using LLMVRPrototype.EditorTools;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LLMVRPrototype
{
    public sealed class OperationEditorWindow : MetadataEditorWindow<OperationDefinition>
    {
        private const string OperationFolder = DatabaseFolder + "/OperationDefinitions";

        private OperationCatalog registry;
        private VisualElement parametersContainer;

        protected override string DefinitionTypeName => "Operation";
        protected override string IdPropertyName => "id";
        protected override string DisplayNamePropertyName => "displayName";
        protected override string DescriptionPropertyName => "description";
        protected override string DefaultAssetFolder => OperationFolder;

        protected override void OnDefinitionSaved(OperationDefinition item)
        {
        }

        public static void OpenForCreate(
            OperationCatalog registry,
            string displayName,
            Action<OperationDefinition> onSaved = null)
        {
            if (registry == null)
                throw new ArgumentNullException(nameof(registry));

            var window = CreateInstance<OperationEditorWindow>();
            window.registry = registry;
            window.InitializeCreate(displayName, onSaved);
            window.ShowEditor("Create Operation", true);
        }

        public static void OpenForEdit(
            OperationDefinition operation,
            OperationCatalog registry,
            Action<OperationDefinition> onSaved = null)
        {
            if (operation == null)
                throw new ArgumentNullException(nameof(operation));

            if (registry == null)
                throw new ArgumentNullException(nameof(registry));

            var window = CreateInstance<OperationEditorWindow>();
            window.registry = registry;
            window.InitializeEdit(operation, onSaved);
            window.ShowEditor("Edit Operation");
        }

        protected override string GetDefinitionId(OperationDefinition item)
        {
            return item.OperationId;
        }

        protected override string GetDefinitionDisplayName(OperationDefinition item)
        {
            return item.DisplayName;
        }

        protected override void BuildSpecificFields(VisualElement container)
        {
            AddProperty(container, "targetType", "Target Type");
            AddProperty(container, "requiresTarget", "Requires Target");

            BuildParameterList(container);

            AddProperty(container, "isEnabled", "Enabled");
            AddProperty(container, "promptPolicy", "Prompt Policy");
            AddProperty(container, "executorId", "Executor ID");
        }

        #region Parameter UI

        private void BuildParameterList(VisualElement parent)
        {
            var section = new VisualElement();
            section.style.marginTop = 10;
            section.style.marginBottom = 10;

            var heading = new Label("Parameters");
            heading.style.fontSize = 14;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginBottom = 6;
            section.Add(heading);

            parametersContainer = new VisualElement();
            section.Add(parametersContainer);

            var addButton = new Button(AddParameter)
            {
                text = "Add Parameter"
            };

            addButton.style.marginTop = 6;
            section.Add(addButton);

            parent.Add(section);

            RefreshParameterList();
        }

        private void RefreshParameterList()
        {
            if (parametersContainer == null || serializedDefinition == null)
                return;

            parametersContainer.Clear();

            SerializedProperty parametersProperty =
                serializedDefinition.FindProperty("parameters");

            if (parametersProperty == null || !parametersProperty.isArray)
            {
                parametersContainer.Add(
                    new HelpBox("Could not find the serialized parameters list.", HelpBoxMessageType.Error));
                return;
            }

            if (parametersProperty.arraySize == 0)
            {
                var emptyLabel = new Label("No parameters defined.");
                emptyLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
                emptyLabel.style.marginBottom = 6;
                parametersContainer.Add(emptyLabel);
                return;
            }

            for (int i = 0; i < parametersProperty.arraySize; i++)
            {
                int parameterIndex = i;

                SerializedProperty parameterProperty =
                    parametersProperty.GetArrayElementAtIndex(parameterIndex);

                BuildParameterElement(parametersContainer, parameterProperty, parameterIndex);
            }
        }

        private void BuildParameterElement(VisualElement parent, SerializedProperty parameterProperty, int index)
        {
            SerializedProperty displayNameProperty = parameterProperty.FindPropertyRelative("displayName");
            string displayName = displayNameProperty != null && !string.IsNullOrWhiteSpace(displayNameProperty.stringValue)
                ? displayNameProperty.stringValue
                : $"Parameter {index + 1}";

            var foldout = new Foldout { text = displayName, value = true };
            foldout.style.marginBottom = 5;
            foldout.style.paddingLeft = 4;
            foldout.style.paddingRight = 4;

            AddParameterProperty(foldout, parameterProperty, "parameterId", "Parameter ID");
            AddParameterProperty(foldout, parameterProperty, "displayName", "Display Name");
            AddParameterProperty(foldout, parameterProperty, "description", "Description");
            AddParameterProperty(foldout, parameterProperty, "parameterType", "Parameter Type");
            AddParameterProperty(foldout, parameterProperty, "isRequired", "Required");

            SerializedProperty parameterTypeProperty = parameterProperty.FindPropertyRelative("parameterType");

            var configurationFields = new VisualElement();
            configurationFields.style.marginLeft = 10;
            foldout.Add(configurationFields);

            var removeButton = new Button(() => RemoveParameter(index))
            {
                text = "Remove Parameter"
            };
            removeButton.style.marginTop = 6;
            removeButton.style.marginBottom = 6;
            removeButton.style.color = new Color(0.8f, 0.2f, 0.2f);
            foldout.Add(removeButton);

            parent.Add(foldout);

            void UpdateConfigurationFields()
            {
                configurationFields.Clear();

                if (parameterTypeProperty == null ||
                    parameterTypeProperty.propertyType != SerializedPropertyType.Enum)
                    return;

                string typeName = parameterTypeProperty.enumNames[parameterTypeProperty.enumValueIndex];

                string configurationName = OperationParameterDefinition.GetConfigurationPropertyName((OperationParameterType)Enum.Parse(typeof(OperationParameterType), typeName));

                if (configurationName == null)
                    return;

                SerializedProperty configurationProperty =
                    parameterProperty.FindPropertyRelative(configurationName);

                if (configurationProperty == null)
                {
                    configurationFields.Add(new HelpBox(
                        $"Configuration '{configurationName}' was not found.",
                        HelpBoxMessageType.Error));
                    return;
                }

                bool supportsMinimumMaximum =
                    typeName == nameof(OperationParameterType.Integer) ||
                    typeName == nameof(OperationParameterType.Float) ||
                    typeName == nameof(OperationParameterType.Vector3);

                bool supportsAllowedValues =
                    typeName != nameof(OperationParameterType.Boolean);

                if (supportsMinimumMaximum)
                {
                    AddConfigurationProperty(configurationFields, configurationProperty, "HasMinimum", "Enable Minimum");
                    PropertyField minimumField = AddConfigurationProperty(configurationFields, configurationProperty, "Minimum", "Minimum");

                    AddConfigurationProperty(configurationFields, configurationProperty, "HasMaximum", "Enable Maximum");
                    PropertyField maximumField = AddConfigurationProperty(configurationFields, configurationProperty, "Maximum", "Maximum");

                    SerializedProperty hasMinimumProperty = configurationProperty.FindPropertyRelative("HasMinimum");
                    SerializedProperty hasMaximumProperty = configurationProperty.FindPropertyRelative("HasMaximum");

                    void UpdateConstraintVisibility()
                    {
                        if (minimumField != null)
                            minimumField.style.display = hasMinimumProperty != null && hasMinimumProperty.boolValue
                                ? DisplayStyle.Flex : DisplayStyle.None;

                        if (maximumField != null)
                            maximumField.style.display = hasMaximumProperty != null && hasMaximumProperty.boolValue
                                ? DisplayStyle.Flex : DisplayStyle.None;
                    }

                    if (hasMinimumProperty != null)
                        configurationFields.TrackPropertyValue(hasMinimumProperty, _ => UpdateConstraintVisibility());

                    if (hasMaximumProperty != null)
                        configurationFields.TrackPropertyValue(hasMaximumProperty, _ => UpdateConstraintVisibility());

                    UpdateConstraintVisibility();
                }

                AddConfigurationProperty(configurationFields, configurationProperty, "HasDefaultValue", "Enable Default Value");
                PropertyField defaultValueField = AddConfigurationProperty(configurationFields, configurationProperty, "DefaultValue", "Default Value");

                SerializedProperty hasDefaultValueProperty =
                    configurationProperty.FindPropertyRelative("HasDefaultValue");

                void UpdateDefaultVisibility()
                {
                    if (defaultValueField != null)
                        defaultValueField.style.display =
                            hasDefaultValueProperty != null && hasDefaultValueProperty.boolValue
                                ? DisplayStyle.Flex
                                : DisplayStyle.None;
                }

                if (hasDefaultValueProperty != null)
                    configurationFields.TrackPropertyValue(hasDefaultValueProperty, _ => UpdateDefaultVisibility());

                UpdateDefaultVisibility();

                if (supportsAllowedValues)
                    AddConfigurationProperty(configurationFields, configurationProperty, "AllowedValues", "Allowed Values");
            }

            if (parameterTypeProperty != null)
                foldout.TrackPropertyValue(parameterTypeProperty, _ => UpdateConfigurationFields());

            UpdateConfigurationFields();
        }

        // Adding fields from nested parameterconfiguration fields
        private PropertyField AddConfigurationProperty(
            VisualElement parent,
            SerializedProperty configurationProperty,
            string propertyName,
            string label)
        {
            SerializedProperty property = configurationProperty.FindPropertyRelative(propertyName);

            if (property == null)
            {
                Debug.LogWarning($"Configuration property '{propertyName}' was not found.");
                return null;
            }

            var field = new PropertyField(property, label)
            {
                name = propertyName
            };

            field.style.marginBottom = 4;
            parent.Add(field);
            field.Bind(serializedDefinition);

            return field;
        }

        // Adding fields from the parameter definition itself
        private PropertyField AddParameterProperty(
            VisualElement parent,
            SerializedProperty parameterProperty,
            string propertyName,
            string label)
        {
            SerializedProperty property = parameterProperty.FindPropertyRelative(propertyName);

            if (property == null)
            {
                Debug.LogWarning($"OperationParameterDefinition property '{propertyName}' was not found.");
                return null;
            }

            var field = new PropertyField(property, label)
            {
                name = propertyName
            };

            field.style.marginBottom = 4;
            parent.Add(field);
            field.Bind(serializedDefinition);

            return field;
        }

        private void AddParameter()
        {
            if (serializedDefinition == null)
                return;

            serializedDefinition.Update();

            SerializedProperty parametersProperty =
                serializedDefinition.FindProperty("parameters");

            if (parametersProperty == null || !parametersProperty.isArray)
                return;

            int index = parametersProperty.arraySize;
            parametersProperty.InsertArrayElementAtIndex(index);

            SerializedProperty parameterProperty =
                parametersProperty.GetArrayElementAtIndex(index);

            ScriptableObjectUtilities.SetStringProperty(parameterProperty, "parameterId", GenerateParameterId());
            ScriptableObjectUtilities.SetStringProperty(parameterProperty, "displayName", "New Parameter");
            ScriptableObjectUtilities.SetStringProperty(parameterProperty, "description", string.Empty);
            ScriptableObjectUtilities.SetEnumProperty(parameterProperty, "parameterType", OperationParameterType.String);
            ScriptableObjectUtilities.SetBoolProperty(parameterProperty, "isRequired", true);

            OperationMetadataApplier.ResetParameterProperties(parameterProperty);
            serializedDefinition.ApplyModifiedProperties();

            RefreshParameterList();
        }

        private void RemoveParameter(int index)
        {
            if (serializedDefinition == null)
                return;

            serializedDefinition.Update();

            SerializedProperty parametersProperty =
                serializedDefinition.FindProperty("parameters");

            if (parametersProperty == null ||
                !parametersProperty.isArray ||
                index < 0 ||
                index >= parametersProperty.arraySize)
                return;

            parametersProperty.DeleteArrayElementAtIndex(index);

            serializedDefinition.ApplyModifiedProperties();

            RefreshParameterList();
        }

        private string GenerateParameterId()
        {
            string slug = NamingUtilities.MakeSlug(definition.DisplayName);

            if (string.IsNullOrEmpty(slug))
                slug = "parameter";

            return $"{slug}-{Guid.NewGuid():N}";
        }

        #endregion

        #region Metadata Generation

        protected override MetadataGenerationInput GetMetadataInput()
        {
            if (definition == null)
                return null;

            return definition.CreateMetadataGenerationInput();

            /*
            IEnumerable<string> parameterNames =
                definition.Parameters == null
                    ? Enumerable.Empty<string>()
                    : definition.Parameters
                        .Where(parameter => parameter != null)
                        .Select(parameter => parameter.DisplayName);

            return new OperationMetadataGenerationInput(
                definition.DisplayName,
                definition.Description,
                definition.TargetType.ToString(),
                definition.RequiresTarget,
                parameterNames);
            */
        }

        protected override void OnGeneratedMetadataApplied(GeneratedMetadata metadata)
        {
            if (!(metadata is GeneratedOperationMetadata operationMetadata))
                return;

            RefreshParameterList();
        }

        #endregion

        #region Validation

        protected override bool ValidateDefinition()
        {
            if (!base.ValidateDefinition())
                return false;

            if (definition.Parameters == null)
                return true;

            var parameterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (OperationParameterDefinition parameter in definition.Parameters)
            {
                if (parameter == null)
                {
                    statusLabel.text = "The operation contains an empty parameter entry.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(parameter.ParameterId))
                {
                    statusLabel.text = $"Parameter '{parameter.DisplayName}' must have an ID.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(parameter.DisplayName))
                {
                    statusLabel.text = $"Parameter '{parameter.ParameterId}' must have a display name.";
                    return false;
                }

                if (!parameterIds.Add(parameter.ParameterId))
                {
                    statusLabel.text = $"Duplicate parameter ID: '{parameter.ParameterId}'.";
                    return false;
                }

                //Validate parameter configuration based on its type
                if (!ValidateParameterConfiguration(parameter))
                    return false;
            }

            return true;
        }

        private bool ValidateParameterConfiguration(OperationParameterDefinition parameter)
        {
            ParameterConfiguration configuration = parameter.GetConfiguration();

            if (configuration == null)
            {
                statusLabel.text = $"Parameter '{parameter.DisplayName}' has no configuration for type '{parameter.ParameterType}'.";

                return false;
            }

            switch (parameter.ParameterType)
            {
                case OperationParameterType.Integer:
                    {
                        IntegerParameterConfiguration config = parameter.IntegerConfiguration;

                        if (config.HasMinimum && config.HasMaximum &&
                            config.Minimum > config.Maximum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has an invalid minimum and maximum.";

                            return false;
                        }

                        if (config.HasDefaultValue &&
                            config.HasMinimum && config.DefaultValue < config.Minimum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has a default value below its minimum.";

                            return false;
                        }

                        if (config.HasDefaultValue &&
                            config.HasMaximum && config.DefaultValue > config.Maximum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has a default value above its maximum.";

                            return false;
                        }

                        break;
                    }

                case OperationParameterType.Float:
                    {
                        FloatParameterConfiguration config = parameter.FloatConfiguration;

                        if (config.HasMinimum && config.HasMaximum &&
                            config.Minimum > config.Maximum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has an invalid minimum and maximum.";

                            return false;
                        }

                        if (config.HasDefaultValue &&
                            config.HasMinimum && config.DefaultValue < config.Minimum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has a default value below its minimum.";

                            return false;
                        }

                        if (config.HasDefaultValue && config.HasMaximum && config.DefaultValue > config.Maximum)
                        {
                            statusLabel.text = $"Parameter '{parameter.DisplayName}' has a default value above its maximum.";

                            return false;
                        }

                        break;
                    }

                case OperationParameterType.Vector3:
                    {
                        Vector3ParameterConfiguration config = parameter.Vector3Configuration;

                        if (config.HasMinimum && config.HasMaximum &&
                            (config.Minimum.x > config.Maximum.x ||
                             config.Minimum.y > config.Maximum.y ||
                             config.Minimum.z > config.Maximum.z))
                        {
                            statusLabel.text =
                                $"Parameter '{parameter.DisplayName}' has invalid Vector3 constraints.";

                            return false;
                        }

                        if (config.HasDefaultValue)
                        {
                            Vector3 value = config.DefaultValue;

                            if ((config.HasMinimum &&
                                 (value.x < config.Minimum.x ||
                                  value.y < config.Minimum.y ||
                                  value.z < config.Minimum.z)) ||
                                (config.HasMaximum &&
                                 (value.x > config.Maximum.x ||
                                  value.y > config.Maximum.y ||
                                  value.z > config.Maximum.z)))
                            {
                                statusLabel.text =
                                    $"Parameter '{parameter.DisplayName}' has a default Vector3 outside its constraints.";

                                return false;
                            }
                        }

                        break;
                    }

                case OperationParameterType.Enum:
                    {
                        EnumParameterConfiguration config = parameter.EnumConfiguration;

                        if (config.AllowedValues == null || config.AllowedValues.Count == 0)
                        {
                            statusLabel.text =
                                $"Enum parameter '{parameter.DisplayName}' must define at least one allowed value.";

                            return false;
                        }

                        if (config.HasDefaultValue &&
                            !config.AllowedValues.Contains(config.DefaultValue))
                        {
                            statusLabel.text =
                                $"Enum parameter '{parameter.DisplayName}' has a default value that is not in its allowed values.";

                            return false;
                        }

                        break;
                    }
            }

            return true;
        }

        #endregion

        #region Registry

        protected override bool HasId(string id)
        {
            return registry?.Operations != null &&
                   registry.Operations.Any(operation =>
                       operation != null &&
                       string.Equals(
                           operation.OperationId,
                           id,
                           StringComparison.OrdinalIgnoreCase));
        }

        protected override bool HasDuplicateId(OperationDefinition candidate)
        {
            return registry?.Operations != null &&
                   registry.Operations.Any(operation =>
                       operation != null &&
                       operation != candidate &&
                       string.Equals(
                           operation.OperationId,
                           candidate.OperationId,
                           StringComparison.OrdinalIgnoreCase));
        }

        protected override bool RegisterDefinition(OperationDefinition item)
        {
            return registry != null &&
                   item != null &&
                   registry.RegisterOperation(item);
        }

        protected override void UnregisterDefinition(OperationDefinition item)
        {
            if (registry != null && item != null)
                registry.UnregisterOperation(item);
        }

        protected override void RebuildRegistryIndex()
        {
            registry?.RebuildIndex();
        }

        protected override void MarkRegistryDirty()
        {
            if (registry != null)
                EditorUtility.SetDirty(registry);
        }

        #endregion
    }
}